import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";

/** HRMS Phase 1, Step 6: monthly statements, finalize / lock / unlock dialogs, history, CSV and the own statement. */

const api = vi.hoisted(() => ({
  month: vi.fn(), statement: vi.fn(), history: vi.fn(), exportCsv: vi.fn(),
  finalize: vi.fn(), lock: vi.fn(), unlock: vi.fn(), myMonth: vi.fn(),
}));
const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn() }));

vi.mock("@shared/services/attendanceSetupApi", () => ({
  monthlyAttendanceApi: api,
  apiError: (error, fallback) => ({
    message: error?.response?.data?.message || fallback,
    fields: error?.response?.data?.details && !Array.isArray(error.response.data.details) ? error.response.data.details : {},
    rows: [],
  }),
}));
vi.mock("sonner", () => ({ toast }));

const figures = (over = {}) => ({
  scheduledDays: 23, presentDays: 17, lateDays: 3, halfDays: 0, absentDays: 1, incompleteDays: 0, paidLeaveDays: 1, unpaidLeaveDays: 0,
  holidayDays: 0, weeklyOffDays: 8, notEmployedDays: 0, noClassDays: 0, pendingDays: 0, previewDays: 0, noRecordDays: 0,
  workedOnOffDays: 0, earlyLeaveDays: 0, overrideDays: 0, scheduledMinutes: 0, workedMinutes: 10080, lateMinutes: 45, earlyMinutes: 0,
  scheduledClasses: 0, heldClasses: 0, missedClasses: 0, verifiedClasses: 0, pendingReviews: 0, scheduledTeachingMinutes: 0,
  creditedTeachingMinutes: 0, basePayableDays: 29, lateDeductionDays: 0.5, sandwichDeductionDays: 0, payableDays: 28.5, ...over,
});

const checks = (failing = []) => [
  { code: "NOT_LOCKED", ok: true, count: 0, message: "The month is not locked." },
  { code: "MONTH_ENDED", ok: !failing.includes("MONTH_ENDED"), count: 0, message: "The month has ended and every shift cut-off has passed." },
  { code: "EMPLOYMENT_RESOLVED", ok: !failing.includes("EMPLOYMENT_RESOLVED"), count: 2, message: failing.includes("EMPLOYMENT_RESOLVED") ? "2 staff member(s) have unresolved employment data." : "Every staff member's employment data is complete." },
  { code: "ALL_DAYS_SAVED", ok: !failing.includes("ALL_DAYS_SAVED"), count: 0, message: "Every day of every tracked staff member is saved." },
  { code: "NO_INCOMPLETE", ok: true, count: 0, message: "No incomplete days." },
  { code: "NO_PENDING_TEACHING", ok: true, count: 0, message: "No teaching reviews are pending." },
];

const overview = (over = {}) => ({
  year: 2026, month: 11, state: "Closed", processingFrom: null, version: null, lockedBy: null, lockedAtUtc: null,
  canFinalize: true, canRecompute: true, canLock: true, canUnlock: false, checks: checks(), totals: figures(), total: 2, shiftNames: ["General"],
  rows: [
    { employeeId: 101, name: "Employee A", role: "Mentor", attendanceMode: "Office", shifts: ["General"], isMentor: true, isProvisional: true, issue: null, changedAfterLock: false, figures: figures({ creditedTeachingMinutes: 3780 }) },
    { employeeId: 103, name: "Employee C", role: "HR", attendanceMode: "Office", shifts: ["General"], isMentor: false, isProvisional: true, issue: "NoJoiningDate", issueMessage: "No joining date", changedAfterLock: false, figures: figures({ payableDays: 0, noRecordDays: 23 }) },
  ],
  ...over,
});

const statement = (over = {}) => ({
  employeeId: 101, name: "Employee A", role: "Mentor", attendanceMode: "Office", year: 2026, month: 11, isLocked: false, isProvisional: true,
  version: null, issue: null, issueMessage: null, leaveIsProvisional: true, ruleVersion: 1, policy: {}, figures: figures({ creditedTeachingMinutes: 3780 }),
  explanation: ["Base payable days 29 = 17 present days = 17 + 3 late days = 3 + 1 leave day = 1 + 8 weekly off days = 8.", "Payable days = 29 − 0.5 − 0 = 28.5."],
  days: [{ date: "2026-11-02", weekday: "Mon", status: "Late", origin: "Preview", payableFraction: 1, workedMinutes: 480, lateMinutes: 20, explanation: "Late by 20 min, still a full day → 1 (preview, not saved yet)", teaching: { classes: 2, creditedMinutes: 160 } }],
  teaching: { mentorId: 7, scheduledClasses: 45, heldClasses: 42, missedClasses: 3, cancelledClasses: 0, verifiedClasses: 42, rejectedClasses: 0, pendingReviews: 0, scheduledMinutes: 4050, creditedMinutes: 3780, completionPercent: 93.3 },
  changedAfterLock: [], ...over,
});

async function renderPage(props = {}) {
  const { default: MonthlyStatements } = await import("@features/attendance-monthly/MonthlyStatements");
  return render(<MonthlyStatements {...props} />);
}

beforeEach(() => {
  Object.values(api).forEach((fn) => fn.mockReset());
  toast.success.mockReset(); toast.error.mockReset();
});
afterEach(cleanup);

describe("MonthlyStatements", () => {
  it("shows the month, totals, the lock checklist and every staff row with its issue", async () => {
    api.month.mockResolvedValue(overview({ checks: checks(["EMPLOYMENT_RESOLVED"]), canLock: false }));
    await renderPage({ canEdit: true, isAdmin: true });
    expect(await screen.findByText("Employee A")).toBeInTheDocument();
    expect(screen.getAllByText("Provisional").length).toBeGreaterThan(0);
    expect(screen.getByText("28.5", { selector: "p" })).toBeInTheDocument();
    expect(screen.getByText("No joining date")).toBeInTheDocument();
    expect(screen.getByText("2 staff member(s) have unresolved employment data.")).toBeInTheDocument();
    expect(screen.getByText(/1 to resolve/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /Finalize month/ })).toBeInTheDocument();
  });

  it("asks the server again with the role, shift and status filters", async () => {
    api.month.mockResolvedValue(overview());
    await renderPage({ canEdit: true });
    await screen.findByText("Employee A");
    fireEvent.change(screen.getByLabelText("Role"), { target: { value: "Mentor" } });
    await waitFor(() => expect(api.month).toHaveBeenLastCalledWith(expect.objectContaining({ role: "Mentor" })));
    fireEvent.change(screen.getByLabelText("Status"), { target: { value: "Unresolved" } });
    await waitFor(() => expect(api.month).toHaveBeenLastCalledWith(expect.objectContaining({ role: "Mentor", status: "Unresolved" })));
  });

  it("HR without Attendance edit sees no finalize, and nobody but the admin sees lock or unlock", async () => {
    api.month.mockResolvedValue(overview({ state: "Locked", canUnlock: true, version: 1, lockedAtUtc: "2026-12-02T05:00:00Z", lockedBy: "OrganizationAdmin:1" }));
    await renderPage({ canEdit: false, isAdmin: false });
    await screen.findByText("Employee A");
    expect(screen.queryByRole("button", { name: /Finalize month/ })).toBeNull();
    expect(screen.queryByRole("button", { name: /Lock month/ })).toBeNull();
    expect(screen.queryByRole("button", { name: /Unlock/ })).toBeNull();
  });

  it("opens a statement with the explanation and office and teaching side by side", async () => {
    api.month.mockResolvedValue(overview());
    api.statement.mockResolvedValue(statement());
    await renderPage();
    fireEvent.click((await screen.findAllByRole("button", { name: "View" }))[0]);
    const dialog = await screen.findByRole("dialog");
    expect(api.statement).toHaveBeenCalledWith(101, { year: expect.any(Number), month: expect.any(Number) });
    expect(within(dialog).getByText("Office attendance")).toBeInTheDocument();
    expect(within(dialog).getByText("Teaching workload")).toBeInTheDocument();
    expect(within(dialog).getByText("63 h")).toBeInTheDocument();
    expect(within(dialog).getByText("93.3%")).toBeInTheDocument();
    expect(within(dialog).getByText(/Payable days = 29 − 0.5 − 0 = 28.5/)).toBeInTheDocument();
    expect(within(dialog).getByText(/Late by 20 min/)).toBeInTheDocument();
  });

  it("finalizes the month and reports what was saved", async () => {
    api.month.mockResolvedValue(overview());
    api.finalize.mockResolvedValue({ written: 120, unchanged: 0, skippedOverride: 1, skippedNoJoiningDate: 23, skippedTeachingOnly: 0 });
    await renderPage({ canEdit: true, isAdmin: false });
    fireEvent.click(await screen.findByRole("button", { name: /Finalize month/ }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(/Daily processing is off/)).toBeInTheDocument();
    expect(within(dialog).queryByRole("checkbox")).toBeNull(); // recompute is for the admin only
    fireEvent.click(within(dialog).getByRole("button", { name: "Finalize month" }));
    await waitFor(() => expect(api.finalize).toHaveBeenCalledWith(expect.any(Object), { recompute: false }));
    expect(toast.success).toHaveBeenCalledWith(expect.stringContaining("saved 120 days"));
  });

  it("won't lock while a check is unmet, and lists what to resolve", async () => {
    api.month.mockResolvedValue(overview({ checks: checks(["ALL_DAYS_SAVED"]), canLock: false }));
    await renderPage({ canEdit: true, isAdmin: true });
    fireEvent.click(await screen.findByRole("button", { name: /Lock month/ }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Resolve these first:")).toBeInTheDocument();
    expect(within(dialog).getByRole("button", { name: "Lock month" })).toBeDisabled();
  });

  it("locks the month when every check is met", async () => {
    api.month.mockResolvedValue(overview());
    api.lock.mockResolvedValue({});
    await renderPage({ canEdit: true, isAdmin: true });
    fireEvent.click(await screen.findByRole("button", { name: /Lock month/ }));
    fireEvent.click(within(await screen.findByRole("dialog")).getByRole("button", { name: "Lock month" }));
    await waitFor(() => expect(api.lock).toHaveBeenCalled());
    expect(toast.success).toHaveBeenCalledWith(expect.stringContaining("is locked"));
  });

  it("unlocking needs a reason, then sends it", async () => {
    api.month.mockResolvedValue(overview({ state: "Locked", canUnlock: true, version: 1, lockedAtUtc: "2026-12-02T05:00:00Z", lockedBy: "OrganizationAdmin:1" }));
    api.unlock.mockResolvedValue({});
    await renderPage({ canEdit: true, isAdmin: true });
    fireEvent.click(await screen.findByRole("button", { name: /Unlock/ }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Unlock month" }));
    expect(await within(dialog).findByText("Enter a reason (at least 3 characters).")).toBeInTheDocument();
    expect(api.unlock).not.toHaveBeenCalled();
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Leave approved late" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Unlock month" }));
    await waitFor(() => expect(api.unlock).toHaveBeenCalledWith(expect.any(Object), "Leave approved late"));
  });

  it("shows the month history with unlock reasons", async () => {
    api.month.mockResolvedValue(overview());
    api.history.mockResolvedValue([{ id: 2, event: "Unlock", actor: "OrganizationAdmin:1", role: "OrganizationAdmin", atUtc: "2026-12-03T05:00:00Z", reason: "Leave approved late", snapshotVersion: 1 }]);
    await renderPage();
    fireEvent.click(await screen.findByRole("button", { name: /History/ }));
    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText("Unlocked")).toBeInTheDocument();
    expect(within(dialog).getByText(/Leave approved late/)).toBeInTheDocument();
  });

  it("shows the server's message when the month can't be loaded", async () => {
    api.month.mockRejectedValue({ response: { data: { message: "Only HR and the institute admin can view or change staff attendance." } } });
    await renderPage();
    expect(await screen.findByText("Only HR and the institute admin can view or change staff attendance.")).toBeInTheDocument();
  });
});

describe("MyMonthlyStatement", () => {
  it("shows the staff member's own statement, locked, with teaching beside office attendance", async () => {
    api.myMonth.mockResolvedValue(statement({ isLocked: true, isProvisional: false, version: 2 }));
    const { default: MyMonthlyStatement } = await import("@features/attendance-monthly/MyMonthlyStatement");
    render(<MyMonthlyStatement />);
    expect(await screen.findByText("Teaching workload")).toBeInTheDocument();
    expect(screen.getByText(/Locked · version 2/)).toBeInTheDocument();
    expect(screen.queryByText("Changed after the lock")).toBeNull();
  });

  it("shows a retry when it can't be loaded", async () => {
    api.myMonth.mockRejectedValue(new Error("x"));
    const { default: MyMonthlyStatement } = await import("@features/attendance-monthly/MyMonthlyStatement");
    render(<MyMonthlyStatement />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Your monthly statement could not be loaded.");
  });
});
