import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AuthContext } from "../../src/shared/context/AuthContextValue";
import { moduleProgressApi, ModuleProgressError } from "../../src/features/module-progress/services/moduleProgressApi";
import ClassReportDialog from "../../src/features/module-progress/components/ClassReportDialog";
import MentorTeachingProgress from "../../src/features/module-progress/components/MentorTeachingProgress";
import BatchCurriculumProgress from "../../src/features/module-progress/components/BatchCurriculumProgress";
import SyllabusVersionsPanel from "../../src/features/module-progress/components/SyllabusVersionsPanel";
import StudentProgress from "../../src/features/student/pages/StudentProgress";
import { mentorService } from "../../src/shared/services/mentorService";

vi.mock("react-hot-toast", () => ({ default: { success: vi.fn(), error: vi.fn() } }));
vi.mock("../../src/features/module-progress/services/moduleProgressApi", async (importOriginal) => {
  const actual = await importOriginal();
  const api = Object.fromEntries(Object.keys(actual.moduleProgressApi).map((key) => [key, vi.fn()]));
  return { ...actual, moduleProgressApi: api, default: api };
});
vi.mock("../../src/shared/services/mentorService", () => ({ mentorService: { getMentors: vi.fn() } }));
vi.mock("../../src/features/student/components/StudentPageBanner", () => ({ default: () => null }));
vi.mock("../../src/features/student/components/CourseLogo", () => ({ default: () => null }));

const value = (completed, total) => ({ completed, total, percentage: total ? Math.round((completed * 1000) / total) / 10 : 0, hasModules: total > 0 });
const withRole = (role, node) => <AuthContext.Provider value={{ user: { role } }}>{node}</AuthContext.Provider>;

beforeEach(() => vi.clearAllMocks());
afterEach(cleanup);

describe("Student progress page", () => {
  const renderPage = () => render(<MemoryRouter><StudentProgress /></MemoryRouter>);

  it("shows the server's student progress, separately from the batch's curriculum progress", async () => {
    moduleProgressApi.mine.mockResolvedValue({
      studentId: 501, batchId: 100, batchName: "React Morning", courseId: 10, courseName: "React", syllabusVersionNumber: 2,
      studentProgress: value(1, 3), curriculumProgress: value(2, 3), isEnrollmentComplete: false,
      modules: [
        { moduleId: 1, sequenceNumber: 1, moduleName: "Basics", deliveryStatus: "Completed", myStatus: "Completed", requiredTopics: 2, coveredTopics: 2, missingTopics: [] },
        { moduleId: 2, sequenceNumber: 2, moduleName: "State", deliveryStatus: "Completed", myStatus: "InProgress", requiredTopics: 2, coveredTopics: 1, missingTopics: ["Reducers"] },
        { moduleId: 3, sequenceNumber: 3, moduleName: "Routing", deliveryStatus: "Pending", myStatus: "Pending", requiredTopics: 1, coveredTopics: 0, missingTopics: ["Routes"] },
      ],
      upcomingClasses: [{ liveClassId: 9, classTitle: "Routing intro", moduleName: "Routing", classType: "Regular", scheduledDate: "2026-12-08T00:00:00", startTime: "10:00:00", endTime: "11:00:00" }],
    });
    renderPage();
    expect(await screen.findByRole("progressbar", { name: "My course progress" })).toHaveAttribute("aria-valuenow", "33.3");
    expect(screen.getByText("1/3")).toBeTruthy();
    // The batch has delivered 2 modules but the student completed only 1.
    expect(screen.getByText(/taught 2 of 3 modules \(66\.7%\)/)).toBeTruthy();
    expect(screen.getByText("Missed: Reducers")).toBeTruthy();
    // A module not yet delivered does not list "missed" topics.
    expect(screen.queryByText("Missed: Routes")).toBeNull();
    expect(screen.getByText("Routing intro")).toBeTruthy();
    expect(screen.getByText("React Morning • Syllabus v2")).toBeTruthy();
  });

  it("shows '—' instead of 0% when the syllabus has no modules", async () => {
    moduleProgressApi.mine.mockResolvedValue({ courseName: "React", batchName: "B", studentProgress: value(0, 0), curriculumProgress: value(0, 0), modules: [], upcomingClasses: [] });
    renderPage();
    expect(await screen.findByText("No modules yet")).toBeTruthy();
    expect(screen.queryByText("0%")).toBeNull();
  });

  it("shows the empty state for a student without a batch and an error with retry otherwise", async () => {
    moduleProgressApi.mine.mockRejectedValueOnce(new ModuleProgressError("You are not enrolled in a batch yet.", { status: 404, code: "NO_BATCH" }));
    renderPage();
    expect(await screen.findByText("You are not enrolled in a batch yet.")).toBeTruthy();
    cleanup();

    moduleProgressApi.mine.mockRejectedValueOnce(new ModuleProgressError("Something went wrong. Please try again.", { status: 500 }));
    moduleProgressApi.mine.mockResolvedValueOnce({ courseName: "React", studentProgress: value(0, 1), curriculumProgress: value(0, 1), modules: [], upcomingClasses: [] });
    renderPage();
    expect(await screen.findByRole("alert")).toHaveTextContent("Something went wrong");
    fireEvent.click(screen.getByRole("button", { name: /Try again/ }));
    expect(await screen.findByRole("progressbar", { name: "My course progress" })).toBeTruthy();
    expect(moduleProgressApi.mine).toHaveBeenCalledTimes(3);
  });
});

describe("Mentor teaching progress", () => {
  const mentorData = {
    mentorProgress: value(1, 2), assignedModules: 2, completedModules: 1, inProgressModules: 1, pendingModules: 0,
    batches: [{ batchId: 100, batchName: "React Morning", courseName: "React", myModules: value(1, 2), curriculumProgress: value(1, 3) }],
    upcomingClasses: [],
    pendingReports: [{ liveClassId: 77, classTitle: "Props", batchName: "React Morning", moduleName: "Components", classType: "Regular", scheduledDate: "2026-12-05T00:00:00" }],
  };

  it("lists assigned-module progress and opens the report dialog for a pending class", async () => {
    moduleProgressApi.mine.mockResolvedValue(mentorData);
    moduleProgressApi.reportContext.mockResolvedValue({ liveClassId: 77, classTitle: "Props", moduleName: "Components", classType: "Regular", moduleStatus: "InProgress", canSubmit: true, topics: [], attendance: null, report: null });
    render(<MentorTeachingProgress />);
    expect(await screen.findByText("1/2")).toBeTruthy();
    expect(screen.getByRole("progressbar", { name: "React Morning: my modules" })).toHaveAttribute("aria-valuenow", "50");
    expect(screen.getByText("Pending class reports (1)")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Report" }));
    expect(await screen.findByText("Class completion report")).toBeTruthy();
    expect(moduleProgressApi.reportContext).toHaveBeenCalledWith(77);
  });

  it("explains when no module is assigned", async () => {
    moduleProgressApi.mine.mockResolvedValue({ ...mentorData, assignedModules: 0, batches: [], pendingReports: [] });
    render(<MentorTeachingProgress />);
    expect(await screen.findByText(/No syllabus modules are assigned to you yet/)).toBeTruthy();
  });

  it("shows the server error with a retry", async () => {
    moduleProgressApi.mine.mockRejectedValueOnce(new ModuleProgressError("You don't have access to this.", { status: 403 })).mockResolvedValueOnce(mentorData);
    render(<MentorTeachingProgress />);
    expect(await screen.findByRole("alert")).toHaveTextContent("You don't have access to this.");
    fireEvent.click(screen.getByRole("button", { name: /Retry/ }));
    expect(await screen.findByText("Pending class reports (1)")).toBeTruthy();
  });
});

describe("Class report dialog", () => {
  const context = {
    liveClassId: 5, classTitle: "Hooks", moduleName: "Hooks", classType: "Regular", moduleStatus: "InProgress", canSubmit: true, report: null,
    topics: [
      { topicId: 1, topicNumber: 1, topicName: "useState", isMandatory: true, isCovered: true },
      { topicId: 2, topicNumber: 2, topicName: "useEffect", isMandatory: true, isCovered: false },
    ],
    attendance: { total: 3, present: 2, late: 0, absent: 1, excused: 0, leftEarly: 0, pending: 0 },
  };

  it("sends only status, topics and remarks, and shows the server's rejection", async () => {
    moduleProgressApi.reportContext.mockResolvedValue(context);
    moduleProgressApi.submitReport.mockRejectedValue(new ModuleProgressError("useEffect has not been covered yet.", { status: 400, code: "MANDATORY_TOPICS_MISSING" }));
    render(<ClassReportDialog open liveClassId={5} onClose={vi.fn()} />);
    const dialog = await screen.findByRole("dialog");
    await within(dialog).findByText(/useState/);
    fireEvent.click(within(dialog).getByRole("button", { name: /Submit report/ }));
    expect(within(dialog).getByText("Choose what happened in this class.")).toBeTruthy();

    fireEvent.click(within(dialog).getByLabelText(/Fully completed/));
    expect(within(dialog).getByText(/Still not covered: useEffect/)).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: /Submit report/ }));
    expect(within(dialog).getByText("Select the topics that were covered.")).toBeTruthy();

    fireEvent.click(within(dialog).getByRole("checkbox", { name: /useState/ }));
    fireEvent.click(within(dialog).getByRole("button", { name: /Submit report/ }));
    await waitFor(() => expect(moduleProgressApi.submitReport).toHaveBeenCalledWith(5, { status: "FullyCompleted", topicIds: [1], remarks: null }));
    expect(await within(dialog).findByText("useEffect has not been covered yet.")).toBeTruthy();
  });

  it("is read-only when the class cannot be reported", async () => {
    moduleProgressApi.reportContext.mockResolvedValue({ ...context, canSubmit: false, cannotSubmitReason: "This class has not started yet." });
    render(<ClassReportDialog open liveClassId={5} onClose={vi.fn()} />);
    expect(await screen.findByText("This class has not started yet.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Submit report/ })).toBeNull();
  });
});

describe("Batch curriculum progress (organization)", () => {
  const batch = {
    batchId: 100, batchName: "React Morning", courseId: 10, courseName: "React", batchStatus: "Active", syllabusVersionId: 301, syllabusVersionNumber: 1,
    curriculumProgress: value(1, 2), isCurriculumComplete: false, averageStudentProgress: 25, averageMentorProgress: 50,
    modules: [
      { moduleId: 1001, sequenceNumber: 1, moduleName: "Basics", status: "Completed", assignedMentorId: 1, assignedMentorName: "Asha", requiredTopics: 2, coveredTopics: 2, classesHeld: 3 },
      { moduleId: 1002, sequenceNumber: 2, moduleName: "State", status: "InProgress", assignedMentorId: 1, assignedMentorName: "Asha", requiredTopics: 1, coveredTopics: 0, classesHeld: 1 },
    ],
    students: [{ id: 501, name: "Ravi", progress: value(1, 2) }, { id: 502, name: "Meena", progress: value(0, 2) }],
    mentors: [{ id: 1, name: "Asha", progress: value(1, 2) }],
  };

  beforeEach(() => {
    moduleProgressApi.batch.mockResolvedValue(batch);
    moduleProgressApi.syllabusVersions.mockResolvedValue([{ syllabusVersionId: 301, versionNumber: 1, status: "Published", modules: [] }]);
    mentorService.getMentors.mockResolvedValue({ data: [{ mentorId: 1, mentorName: "Asha" }, { mentorId: 2, mentorName: "Kiran" }] });
  });

  it("shows server figures and lets an org admin reassign an open module's mentor", async () => {
    moduleProgressApi.assignModuleMentor.mockResolvedValue({ ...batch, modules: [batch.modules[0], { ...batch.modules[1], assignedMentorId: 2, assignedMentorName: "Kiran" }] });
    render(withRole("org-admin", <BatchCurriculumProgress batchId="100" />));
    expect(await screen.findByText("1 of 2 modules delivered")).toBeTruthy();
    expect(screen.getByRole("progressbar", { name: "Meena progress" })).toHaveAttribute("aria-valuenow", "0");
    // A completed module's mentor cannot be changed.
    const select = await screen.findByRole("combobox", { name: "Mentor for module 2" });
    expect(screen.queryByRole("combobox", { name: "Mentor for module 1" })).toBeNull();
    fireEvent.change(select, { target: { value: "2" } });
    await waitFor(() => expect(moduleProgressApi.assignModuleMentor).toHaveBeenCalledWith("100", 1002, 2));
  });

  it("requires a reason to close a batch before the curriculum is complete", async () => {
    moduleProgressApi.closeBatch.mockResolvedValue({ ...batch, batchStatus: "Completed" });
    render(withRole("org-admin", <BatchCurriculumProgress batchId="100" />));
    fireEvent.click(await screen.findByRole("button", { name: /Close batch/ }));
    const dialog = await screen.findByRole("dialog");
    const confirm = within(dialog).getByRole("button", { name: "Close anyway" });
    expect(confirm).toBeDisabled();
    fireEvent.change(within(dialog).getByRole("textbox"), { target: { value: "Course cancelled by the client." } });
    fireEvent.click(confirm);
    await waitFor(() => expect(moduleProgressApi.closeBatch).toHaveBeenCalledWith("100", { force: true, reason: "Course cancelled by the client." }));
    expect(await screen.findByText("Batch completed")).toBeTruthy();
  });

  it("hides admin actions from other staff", async () => {
    render(withRole("employee", <BatchCurriculumProgress batchId="100" />));
    expect(await screen.findByText("1 of 2 modules delivered")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Close batch/ })).toBeNull();
    expect(screen.queryByRole("combobox")).toBeNull();
    expect(mentorService.getMentors).not.toHaveBeenCalled();
  });
});

describe("Syllabus versions panel", () => {
  const modules = [{ id: 1001, name: "Basics" }, { id: 1002, name: "State" }];

  it("lets an editor create and submit a draft, but not approve it", async () => {
    moduleProgressApi.syllabusVersions
      .mockResolvedValueOnce([{ syllabusVersionId: 301, versionNumber: 1, status: "Published", batchCount: 2, approvedAtUtc: "2026-11-01T00:00:00Z", modules: [{ moduleId: 1001, sequenceNumber: 1, moduleName: "Basics" }] }])
      .mockResolvedValue([
        { syllabusVersionId: 302, versionNumber: 2, status: "Draft", batchCount: 0, createdAtUtc: "2026-12-06T00:00:00Z", modules: [{ moduleId: 1001, sequenceNumber: 1, moduleName: "Basics" }, { moduleId: 1002, sequenceNumber: 2, moduleName: "State" }] },
        { syllabusVersionId: 301, versionNumber: 1, status: "Published", batchCount: 2, approvedAtUtc: "2026-11-01T00:00:00Z", modules: [{ moduleId: 1001, sequenceNumber: 1, moduleName: "Basics" }] },
      ]);
    moduleProgressApi.createSyllabusVersion.mockResolvedValue({});
    moduleProgressApi.updateSyllabusVersion.mockResolvedValue({});
    render(withRole("employee", <SyllabusVersionsPanel courseId={10} courseModules={modules} />));
    fireEvent.click(await screen.findByRole("button", { name: "New draft from current syllabus" }));
    await waitFor(() => expect(moduleProgressApi.createSyllabusVersion).toHaveBeenCalledWith(10, ""));
    expect(await screen.findByText("Version 2")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Approve" })).toBeNull();
    expect(screen.queryByRole("button", { name: "New draft from current syllabus" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Edit modules" }));
    fireEvent.click(screen.getByRole("button", { name: "Move State up" }));
    fireEvent.click(screen.getByRole("button", { name: "Save draft" }));
    await waitFor(() => expect(moduleProgressApi.updateSyllabusVersion).toHaveBeenCalledWith(10, 302, [1002, 1001]));
  });

  it("shows Approve to an org admin for a version waiting for approval", async () => {
    moduleProgressApi.syllabusVersions.mockResolvedValue([{ syllabusVersionId: 303, versionNumber: 3, status: "PendingApproval", batchCount: 0, submittedAtUtc: "2026-12-06T00:00:00Z", modules: [] }]);
    moduleProgressApi.approveSyllabusVersion.mockResolvedValue({});
    render(withRole("org-admin", <SyllabusVersionsPanel courseId={10} courseModules={modules} />));
    fireEvent.click(await screen.findByRole("button", { name: "Approve" }));
    await waitFor(() => expect(moduleProgressApi.approveSyllabusVersion).toHaveBeenCalledWith(10, 303));
  });
});
