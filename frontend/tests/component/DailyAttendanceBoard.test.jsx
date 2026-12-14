import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";

/** HRMS Phase 1, Step 5: daily board, incomplete queue, resolve dialog, admin processing and staff day statuses. */

const api = vi.hoisted(() => ({
  board: vi.fn(),
  incomplete: vi.fn(),
  override: vi.fn(),
  recompute: vi.fn(),
  myDays: vi.fn(),
}));

vi.mock("@shared/services/attendanceSetupApi", () => ({
  dailyAttendanceApi: api,
  apiError: (error, fallback) => ({
    message: error?.response?.data?.message || fallback,
    fields: error?.response?.data?.details || {},
    rows: [],
  }),
}));

vi.mock("sonner", () => ({ toast: { success: vi.fn(), error: vi.fn() } }));

const today = () => {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

const row = (over) => ({
  employeeId: 1, name: "Asha T", role: "Mentor", departmentName: "Training", date: today(),
  shiftName: "General", shiftTime: "09:30–18:30", checkIn: null, checkOut: null, workedMinutes: 0,
  isLate: false, lateMinutes: 0, isEarlyLeave: false, earlyMinutes: 0, workedOnOffDay: false,
  status: "Present", payableFraction: 1, origin: "Live", note: null, summaryId: null, ...over,
});

const boardData = (rows, extra = {}) => ({
  date: today(), isToday: true, processingFrom: null, monthLocked: false, total: rows.length,
  counts: rows.reduce((c, r) => ({ ...c, [r.status]: (c[r.status] ?? 0) + 1 }), {}), rows, ...extra,
});

async function renderBoard(props = {}) {
  const { default: DailyAttendanceBoard } = await import("@features/attendance-daily/DailyAttendanceBoard");
  return render(<DailyAttendanceBoard {...props} />);
}

beforeEach(() => {
  Object.values(api).forEach((fn) => fn.mockReset());
  api.incomplete.mockResolvedValue([]);
});
afterEach(cleanup);

describe("DailyAttendanceBoard", () => {
  it("shows the board with counts, punches and the processing-off notice", async () => {
    api.board.mockResolvedValue(boardData([
      row({ checkIn: `${today()}T09:45:00`, status: "Pending", isLate: true, lateMinutes: 15 }),
      row({ employeeId: 2, name: "Bala T", status: "NoRecord", origin: "Preview", note: "No joining date: not marked absent before automatic processing started" }),
    ]));
    await renderBoard();
    expect(await screen.findByText("Asha T")).toBeInTheDocument();
    expect(screen.getByText("09:45 AM")).toBeInTheDocument();
    expect(screen.getByText(/late 15m/)).toBeInTheDocument();
    expect(screen.getByText(/Daily processing is off/)).toBeInTheDocument();
    expect(screen.getByText(/No joining date/)).toBeInTheDocument();
    expect(api.board).toHaveBeenCalledWith({ date: today() });
  });

  it("filters by a status card and by search", async () => {
    api.board.mockResolvedValue(boardData([
      row({ status: "Present" }),
      row({ employeeId: 2, name: "Bala T", status: "Absent", origin: "Final", summaryId: 9 }),
    ]));
    await renderBoard();
    await screen.findByText("Bala T");
    const cards = screen.getByRole("group", { name: "Filter by status" });
    fireEvent.click(within(cards).getByRole("button", { name: /Absent/ }));
    expect(screen.queryByText("Asha T")).not.toBeInTheDocument();
    expect(screen.getByText("Bala T")).toBeInTheDocument();
    fireEvent.click(within(cards).getByRole("button", { name: /Absent/ }));
    fireEvent.change(screen.getByRole("searchbox", { name: "Search staff" }), { target: { value: "asha" } });
    expect(screen.getByText("Asha T")).toBeInTheDocument();
    expect(screen.queryByText("Bala T")).not.toBeInTheDocument();
  });

  it("shows an error with a retry", async () => {
    api.board.mockRejectedValueOnce({ response: { data: { message: "Nope." } } }).mockResolvedValue(boardData([row()]));
    await renderBoard();
    expect(await screen.findByText("Nope.")).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(await screen.findByText("Asha T")).toBeInTheDocument();
  });

  it("loads the previous day and disables next on today", async () => {
    api.board.mockResolvedValue(boardData([row()]));
    await renderBoard();
    await screen.findByText("Asha T");
    expect(screen.getByRole("button", { name: "Next day" })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Previous day" }));
    await waitFor(() => expect(api.board).toHaveBeenCalledTimes(2));
    expect(api.board.mock.calls[1][0].date).not.toBe(today());
  });

  it("resolves an incomplete day with a reason", async () => {
    api.board.mockResolvedValue(boardData([row()]));
    api.incomplete.mockResolvedValue([{ summaryId: 41, employeeId: 1, name: "Asha T", role: "Mentor", date: "2027-03-01", shiftName: "General", checkIn: "2027-03-01T09:20:00", isLate: false, lateMinutes: 0, canResolve: true }]);
    api.override.mockResolvedValue({});
    await renderBoard({ canResolve: true });
    fireEvent.click(await screen.findByRole("button", { name: "Resolve" }));
    const dialog = screen.getByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Save" }));
    expect(await within(dialog).findByText(/Enter a reason/)).toBeInTheDocument();
    expect(api.override).not.toHaveBeenCalled();
    fireEvent.change(within(dialog).getByLabelText("Status for this day"), { target: { value: "HalfDay" } });
    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: "Left at 1 PM" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Save" }));
    await waitFor(() => expect(api.override).toHaveBeenCalledWith(41, { status: "HalfDay", reason: "Left at 1 PM" }));
  });

  it("is view only without permission, and explains own-record refusals", async () => {
    api.board.mockResolvedValue(boardData([row()]));
    api.incomplete.mockResolvedValue([
      { summaryId: 41, employeeId: 1, name: "Asha T", role: "Mentor", date: "2027-03-01", canResolve: true },
      { summaryId: 42, employeeId: 2, name: "Hari R", role: "HR", date: "2027-03-01", canResolve: false, cannotResolveReason: "You can't resolve your own attendance." },
    ]);
    await renderBoard({ canResolve: false });
    expect(await screen.findByText("View only")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Resolve" })).not.toBeInTheDocument();
    expect(screen.getByText("You can't resolve your own attendance.")).toBeInTheDocument();
  });

  it("admin processing needs an explicit staff choice and is off for today", async () => {
    api.board.mockResolvedValue(boardData([row(), row({ employeeId: 2, name: "Bala T" })]));
    api.recompute.mockResolvedValue({ written: 1, unchanged: 0 });
    await renderBoard({ canRecompute: true });
    await screen.findByText("Bala T");
    expect(screen.getByRole("button", { name: /Process this day/ })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Previous day" }));
    await waitFor(() => expect(screen.getByRole("button", { name: /Process this day/ })).toBeEnabled());
    fireEvent.click(screen.getByRole("button", { name: /Process this day/ }));
    const dialog = screen.getByRole("dialog");
    expect(within(dialog).getByRole("button", { name: "Save for 0 staff" })).toBeDisabled();
    fireEvent.click(within(dialog).getAllByRole("checkbox")[1]);
    fireEvent.click(within(dialog).getByRole("button", { name: "Save for 1 staff" }));
    await waitFor(() => expect(api.recompute).toHaveBeenCalledTimes(1));
    const dto = api.recompute.mock.calls[0][0];
    expect(dto.employeeIds).toEqual([2]);
    expect(dto.from).toBe(dto.to);
  });
});

describe("MyDailyStatuses", () => {
  it("lists processed days newest first, with late minutes and source", async () => {
    api.myDays.mockResolvedValue([
      { date: "2027-03-01", status: "Absent", origin: "Final", workedMinutes: 0, lateMinutes: 0 },
      { date: "2027-03-02", status: "Late", origin: "Final", workedMinutes: 480, lateMinutes: 12, isLate: true },
    ]);
    const { default: MyDailyStatuses } = await import("@features/attendance-daily/MyDailyStatuses");
    render(<MyDailyStatuses />);
    const items = await screen.findAllByRole("listitem");
    expect(items[0]).toHaveTextContent("Late 12m");
    expect(items[0]).toHaveTextContent("8h 00m");
    expect(items[1]).toHaveTextContent("Absent");
    expect(items[1]).toHaveTextContent("Final");
  });

  it("explains when nothing is processed yet, and survives a failure", async () => {
    api.myDays.mockResolvedValueOnce([]).mockRejectedValueOnce(new Error("down"));
    const { default: MyDailyStatuses } = await import("@features/attendance-daily/MyDailyStatuses");
    const { rerender } = render(<MyDailyStatuses refreshKey={1} />);
    expect(await screen.findByText(/No processed days yet/)).toBeInTheDocument();
    rerender(<MyDailyStatuses refreshKey={2} />);
    expect(await screen.findByRole("alert")).toHaveTextContent("Daily statuses could not be loaded.");
  });
});
