import { ROUTES } from "@shared/constants/routeConstants";
import { writeEnrollmentDraft } from "@features/enrollment/utils/enrollmentDraft";

const INSTITUTE_SITE = /^\/institute\/([^/]+)\/?$/;

// Pages that are not an institute's own: Kini EduHub's pages for institutes, and the application pages
// (which may be for any institute's course).
const NO_PUBLIC_ASSISTANT = ["/platform", "/subscription-", "/website-templates", "/enrollment", "/checkout"];

/** The institute website address when the page is /institute/{slug}; otherwise null. */
export function instituteSlugOf(pathname) {
  const match = INSTITUTE_SITE.exec(pathname || "");
  if (!match) return null;
  try { return decodeURIComponent(match[1]).toLowerCase(); } catch { return null; }
}

/** Whether a visitor who is not signed in gets the main site's assistant on this page. */
export const showsMainSiteAssistant = (pathname) => !NO_PUBLIC_ASSISTANT.some((prefix) => (pathname || "").startsWith(prefix));

/**
 * Where a course card's buttons go: the institute's existing pages. Apply is the same guest enrollment the
 * institute website's own "Enroll" button uses; View details is the institute's course list.
 */
export function courseLinks(config, navigate) {
  const apply = (course) => `${ROUTES.PUBLIC.ENROLLMENT}?courseId=${encodeURIComponent(course.id)}`;
  const details = () => (config.slug ? `/institute/${encodeURIComponent(config.slug)}#courses` : ROUTES.PUBLIC.COURSES);
  return {
    apply,
    details,
    onApply: (event, course) => {
      event.preventDefault();
      writeEnrollmentDraft({
        course: { id: course.id, courseId: course.id, title: course.title, price: Number(course.fee) || undefined, duration: course.duration || "",
          level: course.level || "", organizationId: config.organizationId, organizationName: config.instituteName },
        organizationId: config.organizationId,
        step: "institute-site",
      });
      navigate(apply(course));
    },
    onDetails: (event) => {
      // On the institute's own page the course list is further up the same page.
      const target = config.slug && window.location.pathname.replace(/\/$/, "") === `/institute/${config.slug}` ? document.getElementById("courses") : null;
      if (!target) return;
      event.preventDefault();
      target.scrollIntoView({ behavior: window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth" });
    },
  };
}
