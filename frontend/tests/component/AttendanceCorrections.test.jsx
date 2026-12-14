import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";

/** HRMS Phase 2, Step 4: staff correction requests, the review queue and the change history. */

const api = vi.hoisted(() => ({
  submit: vi.fn(), mine: vi.fn(), withdraw: vi.fn(), queue: vi.fn(), get: vi.fn(),
  approve: vi.fn(), reject: vi.fn(), attachments: vi.fn(), upload: vi.fn(), download: vi.fn(), changes: vi.fn(),
}));

vi.mock("@shared/services/attendanceCorrectionsApi", () => ({ correctionsApi: api, staffNotificationsApi: {} }));
vi.mock("@shared/services/attendanceSetupApi", () => ({
  apiError: (error, fallback) => ({
    message: error?.response?.data?.message || fallback,
    fields: error?.response?.data?.details || {},
    rows: [],
  }),
}));
vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn(), warning: vi.fn() } }));

import MyCorrections from "@features/attendance-corrections/MyCorrections";
import CorrectionsQueue from "@features/attendance-corrections/CorrectionsQueue";
import { toast } from "sonner";

const iso = (offset = 0) => {
  const d = new Date();
  d.setDate(d.getDate() + offset);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

const request = (over) => ({
  id: 7, employeeId: 101, employeeName: "Asha T", date: iso(-1), type: "MissedCheckOut", status: "Pending", reviewerLevel: "Hr",
  original: { checkIn: "09:25", checkOut: null, status: "PRESENT", dayStatus: "Incomplete" },
  requested: { checkIn: null, checkOut: "18:35", dayStatus: null },
  reason: "Forgot to punch out", requestedAtUtc: "2027-06-10T06:30:00Z", reviewedBy: null, reviewedByName: null,
  reviewedAtUtc: null, decisionReason: null, attachmentCount: 0, canWithdraw: true, canDecide: true, ...over,
});

beforeEach(() => {
  Object.values(api).forEach((fn) => fn.mockReset());
  api.changes.mockResolvedValue([]);
});
afterEach(cleanup);

describe("MyCorrections (staff)", () => {
  it("lists the staff member's requests with what was recorded and what was asked", async () => {
    api.mine.mockResolvedValue([request(), request({ id: 8, status: "Rejected", canWithdraw: false, decisionReason: "No entry in the register" })]);
    render(<MyCorrections />);
    const items = await screen.findAllByRole("listitem");
    expect(items).toHaveLength(2);
    expect(within(items[0]).getByText("Pending")).toBeInTheDocument();
    expect(items[0]).toHaveTextContent("Missed check-out");
    expect(items[0]).toHaveTextContent("06:35 PM");
    expect(within(items[0]).getByRole("button", { name: "Withdraw" })).toBeInTheDocument();
    expect(items[1]).toHaveTextContent("Reviewer: “No entry in the register”");
    expect(within(items[1]).queryByRole("button", { name: "Withdraw" })).toBeNull();
  });

  it("checks the form, then sends a missed check-out request with HH:mm times", async () => {
    api.mine.mockResolvedValue([]);
    api.submit.mockResolvedValue(request());
    render(<MyCorrections />);
    fireEvent.click(await screen.findByRole("button", { name: /Request correction/ }));
    fireEvent.click(screen.getByRole("button", { name: "Send request" }));
    expect(await screen.findByText("Enter the time you left.")).toBeInTheDocument();
    expect(screen.getByText("Enter a reason (at least 3 characters).")).toBeInTheDocument();
    expect(api.submit).not.toHaveBeenCalled();

    fireEvent.change(screen.getByLabelText("Check-out time"), { target: { value: "18:35" } });
    fireEvent.change(screen.getByLabelText("Reason"), { target: { value: "Forgot to punch out" } });
    fireEvent.click(screen.getByRole("button", { name: "Send request" }));
    await waitFor(() => expect(api.submit).toHaveBeenCalledWith({
      date: iso(-1), type: "MissedCheckOut", checkIn: undefined, checkOut: "18:35", dayStatus: undefined, reason: "Forgot to punch out",
    }));
    await waitFor(() => expect(api.mine).toHaveBeenCalledTimes(2));
    expect(toast.success).toHaveBeenCalled();
  });

  it("asks for the status for a day-status request and refuses future days", async () => {
    api.mine.mockResolvedValue([]);
    api.submit.mockResolvedValue(request({ type: "DayStatus" }));
    render(<MyCorrections />);
    fireEvent.click(await screen.findByRole("button", { name: /Request correction/ }));
    fireEvent.change(screen.getByLabelText("What is wrong"), { target: { value: "DayStatus" } });
    expect(screen.queryByLabelText("Check-out time")).toBeNull();
    fireEvent.change(screen.getByLabelText("Correct status"), { target: { value: "HalfDay" } });
    fireEvent.change(screen.getByLabelText("Reason"), { target: { value: "Left at lunch with approval" } });
    fireEvent.change(screen.getByLabelText("Day"), { target: { value: iso(2) } });
    fireEvent.click(screen.getByRole("button", { name: "Send request" }));
    expect(await screen.findByText("You can't correct a future day.")).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Day"), { target: { value: iso(-2) } });
    fireEvent.click(screen.getByRole("button", { name: "Send request" }));
    await waitFor(() => expect(api.submit).toHaveBeenCalledWith(expect.objectContaining({ type: "DayStatus", dayStatus: "HalfDay", date: iso(-2) })));
  });

  it("shows the server's refusal, such as a pending request for the same day", async () => {
    api.mine.mockResolvedValue([]);
    api.submit.mockRejectedValue({ response: { status: 409, data: { code: "CORRECTION_PENDING", message: "You already have a pending request for this day." } } });
    render(<MyCorrections />);
    fireEvent.click(await screen.findByRole("button", { name: /Request correction/ }));
    fireEvent.change(screen.getByLabelText("Check-out time"), { target: { value: "18:35" } });
    fireEvent.change(screen.getByLabelText("Reason"), { target: { value: "Forgot to punch out" } });
    fireEvent.click(screen.getByRole("button", { name: "Send request" }));
    await waitFor(() => expect(toast.error).toHaveBeenCalledWith("You already have a pending request for this day."));
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("refuses a file that is not a PDF, JPEG or PNG", async () => {
    api.mine.mockResolvedValue([]);
    render(<MyCorrections />);
    fireEvent.click(await screen.findByRole("button", { name: /Request correction/ }));
    const exe = new File(["MZ"], "tool.exe", { type: "application/x-msdownload" });
    fireEvent.change(screen.getByLabelText("Evidence (optional)"), { target: { files: [exe] } });
    expect(await screen.findByText(/tool\.exe: use a PDF, JPEG or PNG file/)).toBeInTheDocument();
  });

  it("withdraws after confirmation", async () => {
    api.mine.mockResolvedValue([request()]);
    api.withdraw.mockResolvedValue(request({ status: "Withdrawn" }));
    render(<MyCorrections />);
    fireEvent.click(await screen.findByRole("button", { name: "Withdraw" }));
    const dialog = screen.getByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Withdraw" }));
    await waitFor(() => expect(api.withdraw).toHaveBeenCalledWith(7));
  });
});

describe("CorrectionsQueue (HR and institute admin)", () => {
  it("lists pending requests and filters them by name and type", async () => {
    api.queue.mockResolvedValue([request(), request({ id: 9, employeeName: "Bala T", type: "MissedCheckIn" })]);
    render(<CorrectionsQueue canDecide />);
    expect(await screen.findByText("Asha T")).toBeInTheDocument();
    expect(screen.getByText("Bala T")).toBeInTheDocument();
    fireEvent.change(screen.getByPlaceholderText("Search by name"), { target: { value: "bala" } });
    expect(screen.queryByText("Asha T")).toBeNull();
    fireEvent.change(screen.getByPlaceholderText("Search by name"), { target: { value: "" } });
    fireEvent.change(screen.getByRole("combobox"), { target: { value: "MissedCheckOut" } });
    expect(screen.queryByText("Bala T")).toBeNull();
  });

  it("approves with an optional note and reloads the queue", async () => {
    api.queue.mockResolvedValueOnce([request()]).mockResolvedValueOnce([]);
    api.approve.mockResolvedValue(request({ status: "Approved" }));
    render(<CorrectionsQueue canDecide />);
    fireEvent.click(await screen.findByRole("button", { name: /Review Asha T's request/ }));
    const dialog = screen.getByRole("dialog");
    expect(dialog).toHaveTextContent("Forgot to punch out");
    fireEvent.change(within(dialog).getByLabelText("Note to the staff member"), { target: { value: "Checked CCTV" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Approve" }));
    await waitFor(() => expect(api.approve).toHaveBeenCalledWith(7, { note: "Checked CCTV", replaceOverride: false }));
    expect(await screen.findByText("Nothing to review")).toBeInTheDocument();
  });

  it("needs a reason to reject", async () => {
    api.queue.mockResolvedValue([request()]);
    api.reject.mockResolvedValue(request({ status: "Rejected" }));
    render(<CorrectionsQueue canDecide />);
    fireEvent.click(await screen.findByRole("button", { name: /Review Asha T's request/ }));
    const dialog = screen.getByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Reject" }));
    expect(within(dialog).getByRole("alert")).toHaveTextContent("Enter the reason for rejecting");
    expect(api.reject).not.toHaveBeenCalled();
    fireEvent.change(within(dialog).getByLabelText("Note to the staff member"), { target: { value: "No entry in the register" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Reject" }));
    await waitFor(() => expect(api.reject).toHaveBeenCalledWith(7, "No entry in the register"));
  });

  it("offers to replace an HR decision only after the server reports one", async () => {
    api.queue.mockResolvedValue([request()]);
    api.approve
      .mockRejectedValueOnce({ response: { status: 409, data: { code: "DAY_OVERRIDDEN", message: "x" } } })
      .mockResolvedValueOnce(request({ status: "Approved" }));
    render(<CorrectionsQueue canDecide />);
    fireEvent.click(await screen.findByRole("button", { name: /Review Asha T's request/ }));
    const dialog = screen.getByRole("dialog");
    expect(within(dialog).queryByRole("checkbox")).toBeNull();
    fireEvent.click(within(dialog).getByRole("button", { name: "Approve" }));
    const box = await within(dialog).findByRole("checkbox");
    expect(within(dialog).getByRole("alert")).toHaveTextContent("Replace the HR decision");
    fireEvent.click(box);
    fireEvent.click(within(dialog).getByRole("button", { name: "Approve" }));
    await waitFor(() => expect(api.approve).toHaveBeenLastCalledWith(7, { note: "", replaceOverride: true }));
  });

  it("is view-only without the edit permission, and shows earlier changes by name", async () => {
    api.queue.mockResolvedValue([request()]);
    api.changes.mockResolvedValue([{
      id: 1, employeeId: 101, date: iso(-2), source: "DayOverride", before: '{"dayStatus":"Late"}', after: '{"dayStatus":"Present"}',
      reason: "Client visit", actor: "User:50", actorName: "Hari T", atUtc: "2027-06-09T05:00:00Z",
    }]);
    render(<CorrectionsQueue canDecide={false} />);
    fireEvent.click(await screen.findByRole("button", { name: /Review Asha T's request/ }));
    const dialog = screen.getByRole("dialog");
    expect(within(dialog).queryByRole("button", { name: "Approve" })).toBeNull();
    expect(dialog).toHaveTextContent("deciding needs the Attendance edit permission");
    expect(await within(dialog).findByText(/Hari T/)).toBeInTheDocument();
    expect(dialog).toHaveTextContent("HR set the day's status");
    expect(api.changes).toHaveBeenCalledWith({ employeeId: 101, from: iso(-4), to: iso(-1) });
  });
});
