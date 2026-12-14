import apiClient from "./apiClient";
import { API_ENDPOINTS } from "@/api/endpoints";
import { getApiErrorMessage, getListPayload, getPayload } from "./apiServices";
import { filenameFromDisposition } from "@shared/utils/download";

const getCourseId = (course = {}) => course.courseId ?? course.id;
const getMaterialId = (course = {}) => course.materialId ?? course.documentId ?? course.courseMaterialId ?? course.id ?? course.courseId;
const getPdfUrl = (course = {}) => [course.pdfUrl, course.coursePdfUrl, course.pdfFileUrl,
  course.documentUrl, course.fileUrl, course.materialUrl, course.resourceUrl, course.pdfPath, course.filePath]
  .find(value => typeof value === 'string' && value.trim()) ?? null;

// Uploads are stored as "<guid>--<original name>.pdf" (CourseService.StoredPdfName); older ones as "<guid>.pdf".
const originalPdfName = (url) => {
  const stored = String(url ?? "").replace(/\\/g, "/").split("/").pop()?.split("?")[0] ?? "";
  const separator = stored.indexOf("--");
  if (separator < 0) return "";
  try { return decodeURIComponent(stored.slice(separator + 2)); } catch { return stored.slice(separator + 2); }
};

const toMaterial = (course = {}) => ({
  ...course,
  id: getMaterialId(course),
  materialId: getMaterialId(course),
  courseId: getCourseId(course),
  title: course.pdfFileName ?? course.fileName ?? (originalPdfName(getPdfUrl(course))
    || `${course.courseName ?? course.name ?? "Course"} material`),
  courseName: course.courseName ?? course.name ?? course.title ?? "Untitled course",
  materialType: "PDF",
  resourceUrl: getPdfUrl(course),
  coursePdf: true,
  uploadedBy: course.uploadedBy ?? course.updatedBy ?? "—",
});

const loadCourses = (params = {}) => apiClient.get(API_ENDPOINTS.courses.base, {
  params: { page: 1, pageSize: 1000, ...params },
}).then(getListPayload);

const readPdf = async (response) => {
  const blob = response.data;
  if (!(blob instanceof Blob) || await blob.slice(0, 5).text() !== "%PDF-") {
    const error = new Error("The server did not return a valid course PDF.");
    error.code = "INVALID_COURSE_PDF";
    throw error;
  }
  return blob.type === "application/pdf" ? blob : new Blob([blob], { type: "application/pdf" });
};

/**
 * PDF requests use responseType "blob", so an error body (the server's JSON message, e.g.
 * "This course's PDF file is missing on the server") arrives as a Blob. Turn it back into JSON
 * so getApiErrorMessage() shows the real reason instead of a generic "record not found".
 */
export const readBlobError = async (error) => {
  const data = error?.response?.data;
  if (typeof Blob === "undefined" || !(data instanceof Blob)) return error;
  try {
    const text = await data.text();
    error.response.data = text ? JSON.parse(text) : {};
  } catch {
    error.response.data = {};
  }
  return error;
};

// The course has no usable PDF: a fallback URL for the same course can't help.
const DEFINITIVE_PDF_CODES = new Set(["COURSE_NOT_FOUND", "NO_COURSE_PDF", "COURSE_PDF_FILE_MISSING"]);
const getPdfBlob = (url, config) => apiClient.get(url, { ...config, responseType: "blob" })
  .then(readPdf, async (error) => { throw await readBlobError(error); });

/** "React.js material" -> "React.js material.pdf"; a name that already ends in .pdf is kept. */
export const pdfFileName = (name, fallback = "course-material") => {
  const base = String(name ?? "").trim() || fallback;
  return /\.pdf$/i.test(base) ? base : `${base}.pdf`;
};

/** The server's reason (missing file, no PDF uploaded, no permission) instead of a generic failure. */
export const coursePdfErrorMessage = (error, fallback) => {
  const code = error?.response?.data?.code;
  if (code === "COURSE_PDF_FILE_MISSING") return "This PDF is missing from file storage. Ask the institute to upload it again.";
  if (code === "NO_COURSE_PDF") return "No PDF has been uploaded for this course yet.";
  if (code === "COURSE_NOT_FOUND") return "This course is not available in your organization.";
  if (error?.code === "INVALID_COURSE_PDF") return "The server did not return a valid PDF for this material.";
  if (error?.response?.status === 403) return "Your account does not have permission to open this course PDF.";
  return getApiErrorMessage(error, fallback);
};

export const courseMaterialService = {
  // Course PDFs belong to the Courses API. The old /organization/course-materials
  // URL was interpreted by the backend as /organization/{id}.
  list: async (params = {}) => {
    const courses = await loadCourses({ search: params.search });
    return courses.filter((course) => getPdfUrl(course)).map(toMaterial);
  },
  create: async (body, onUploadProgress) => {
    const courseId = body.get("courseId");
    const file = body.get("file");
    const upload = new FormData();
    upload.append("file", file);
    return apiClient.post(API_ENDPOINTS.courses.uploadPdf(courseId), upload, {
      // Let the browser add the multipart boundary automatically.
      headers: { Accept: "application/json" },
      timeout: 120000,
      onUploadProgress,
    }).then(getPayload);
  },
  file: async (material = {}) => {
    if (typeof material === "string") material = { resourceUrl: material };
    const courseId = material.courseId ?? material.courseID;
    const resourceUrl = material.resourceUrl ?? material.pdfUrl ?? material.fileUrl;
    if (!courseId && !resourceUrl) throw new Error("This material does not have an uploaded file.");

    if (material.coursePdf && courseId) {
      try {
        return await getPdfBlob(API_ENDPOINTS.courses.pdf(courseId), { headers: { Accept: 'application/pdf' } });
      } catch (error) {
        if (DEFINITIVE_PDF_CODES.has(error?.response?.data?.code)) throw error;
        // Some deployments return metadata instead of PDF bytes here. The
        // uploaded URL belongs to this same material, so it is a safe fallback.
        // Authentication/permission errors must still be reported directly.
        if ((![404, 405].includes(error?.response?.status) && error.code !== "INVALID_COURSE_PDF") || !resourceUrl) throw error;
      }
    }

    // The selected record's document takes precedence over a course-level PDF.
    // Never substitute another document after a failed request.
    if (resourceUrl) {
      const normalizedUrl = String(resourceUrl).replace(/\\/g, '/');
      const base = apiClient.defaults?.baseURL;
      const fileUrl = base
        ? new URL(normalizedUrl, `${new URL(base, window.location.origin).origin}/`).href
        : normalizedUrl;
      return getPdfBlob(fileUrl);
    }
    return getPdfBlob(API_ENDPOINTS.courses.pdf(courseId), { headers: { Accept: "application/pdf" } });
  },
  /**
   * The PDF and the name to save it as. The course endpoint is organization-scoped, so a course
   * from another organization answers "not found" and its file is never returned.
   */
  download: async (material = {}) => {
    const courseId = material.courseId ?? material.courseID;
    if (!courseId) {
      const blob = await courseMaterialService.file(material);
      return { blob, fileName: pdfFileName(material.title) };
    }
    const response = await apiClient.get(API_ENDPOINTS.courses.pdf(courseId), {
      params: { download: true },
      headers: { Accept: "application/pdf" },
      responseType: "blob",
    }).catch(async (error) => { throw await readBlobError(error); });
    const blob = await readPdf(response);
    return { blob, fileName: pdfFileName(filenameFromDisposition(response) || material.title) };
  },
  courses: () => loadCourses({ status: true }),
};
