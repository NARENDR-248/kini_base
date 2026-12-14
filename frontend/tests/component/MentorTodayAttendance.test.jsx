import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { render, screen, waitFor } from "@testing-library/react";

/**
 * HRMS Phase 1, Step 4 regression: a mentor's real check-in must show on working days, weekly offs and holidays,
 * report summary rows must not become attendance days, and dates must not shift with the browser's time zone.
 */

const api = vi.hoisted(() => ({ list: [], report: [] }));
vi.mock("@shared/services/employeeAttendanceService", () => ({
  default: {
    my: vi.fn(async () => ({ success: true, data: api.list })),
    myReport: vi.fn(async () => ({ success: true, data: api.report })),
  },
}));

const today = vi.hoisted(() => ({ value: null }));
vi.mock("@shared/services/attendanceSetupApi", () => ({
  staffTodayApi: { today: vi.fn(async () => today.value), registerDevice: vi.fn() },
  apiError: (_e, fallback) => ({ message: fallback }),
}));

const row = (date, checkIn, checkOut = null, employeeId = 1) => ({
  employeeAttendanceId: Number(date.replaceAll("-", "")), employeeId, employeeName: "Mentor", attendanceDate: date,
  checkIn, checkOut, workingHours: 0, status: "PRESENT", isLateCheckout: false,
});
const summary = { employeeId: 1, employeeName: "Mentor", totalWorkingDays: 1, presentDays: 1 };

const loadAt = async (isoNow, range) => {
  vi.setSystemTime(new Date(isoNow));
  vi.resetModules();
  const { mentorWorkAttendance } = await import("@features/mentor/services/mentorWorkAttendance");
  const rows = await mentorWorkAttendance.load({ id: 1, email: "" }, range);
  return { rows, today: mentorWorkAttendance.getToday() };
};

describe("mentor attendance loader", () => {
  beforeEach(() => { vi.useFakeTimers({ toFake: ["Date"] }); });
  afterEach(() => { vi.useRealTimers(); });

  it.each([
    ["working day (Wednesday)", "2026-12-09", "2026-12-09T09:41:00"],
    ["weekly off (Sunday)", "2026-12-13", "2026-12-13T03:33:36.922708"],
    ["public holiday (Republic Day)", "2027-01-26", "2027-01-26T10:02:00"],
  ])("keeps the real check-in on a %s", async (_label, date, checkIn) => {
    api.list = [row(date, checkIn)];
    api.report = [summary];
    const { rows, today: t } = await loadAt(`${date}T12:00:00+05:30`, { fromDate: date, toDate: date });
    expect(rows).toHaveLength(1);
    expect(t?.date).toBe(date);
    expect(t?.checkIn).toBeTruthy();
    expect(t?.checkOut).toBeNull();
  });

  it("never turns the report's summary row into a day", async () => {
    api.list = [];
    api.report = [summary];
    const { rows, today: t } = await loadAt("2026-12-13T12:00:00+05:30", { fromDate: "2026-12-07", toDate: "2026-12-13" });
    expect(rows).toEqual([]);
    expect(t).toBeNull();
  });

  it("a check-in just after midnight stays on its own date", async () => {
    api.list = [row("2026-12-13", "2026-12-13T00:05:00")];
    api.report = [];
    const { rows } = await loadAt("2026-12-13T00:10:00+05:30", { fromDate: "2026-12-12", toDate: "2026-12-13" });
    expect(rows[0].date).toBe("2026-12-13");
  });

  it("the server's date is not shifted west of UTC", async () => {
    const env = globalThis.process.env;
    const previous = env.TZ;
    env.TZ = "America/New_York";
    try {
      api.list = [row("2026-12-13", "2026-12-13T09:30:00")];
      api.report = [];
      const { rows } = await loadAt("2026-12-13T12:00:00-05:00", { fromDate: "2026-12-13", toDate: "2026-12-13" });
      expect(rows[0].date).toBe("2026-12-13");
    } finally {
      env.TZ = previous;
    }
  });
});

describe("punchTime", () => {
  it.each([
    ["2026-12-13T03:33:36.922708", "03:33 AM"],
    ["2026-12-13T15:05:00", "03:05 PM"],
    ["2026-12-13T00:10:00", "12:10 AM"],
    ["2026-12-13T12:00:00", "12:00 PM"],
    [null, "--:--"],
  ])("%s → %s", async (value, expected) => {
    const { punchTime } = await import("@shared/utils/punchTime");
    expect(punchTime(value)).toBe(expected);
  });
});

describe("StaffCheckInNotice", () => {
  const base = {
    date: "2026-12-13", holidayName: null, shift: { shiftId: 3, name: "General", start: "09:30", end: "18:30", graceMinutes: 10 },
    checkIn: null, checkOut: null, status: "Pending", isLate: false, lateMinutes: 0,
    security: { requireApprovedDevice: false, deviceStatus: "NotRegistered", networkRestricted: false, networkAllowed: true, singleSession: false },
  };
  const show = async (value) => {
    today.value = value;
    const { default: StaffCheckInNotice } = await import("@shared/components/StaffCheckInNotice");
    render(<StaffCheckInNotice refreshKey={1} />);
  };

  it("weekly off with a check-in shows both the day and the real punch", async () => {
    await show({ ...base, dayType: "WeeklyOff", status: "WeeklyOff", checkIn: "2026-12-13T03:33:36.922708" });
    await waitFor(() => expect(screen.getByText(/Today: Weekly off/)).toBeInTheDocument());
    expect(screen.getByText(/non-working day: checked in 03:33 AM, not checked out yet/)).toBeInTheDocument();
  });

  it("holiday with check-in and check-out shows the holiday name and both times", async () => {
    await show({ ...base, date: "2027-01-26", dayType: "Holiday", holidayName: "Republic Day", status: "Holiday", checkIn: "2027-01-26T10:02:00", checkOut: "2027-01-26T13:15:00" });
    await waitFor(() => expect(screen.getByText(/Today: Holiday \(Republic Day\)/)).toBeInTheDocument());
    expect(screen.getByText(/checked in 10:02 AM, checked out 01:15 PM/)).toBeInTheDocument();
  });

  it("working day shows the shift and lateness, and no non-working-day note", async () => {
    await show({ ...base, dayType: "Working", checkIn: "2026-12-09T10:30:00", isLate: true, lateMinutes: 60 });
    await waitFor(() => expect(screen.getByText(/Today's shift: General, 09:30–18:30/)).toBeInTheDocument());
    expect(screen.getByText("Late by 60 min")).toBeInTheDocument();
    expect(screen.queryByText(/non-working day/)).toBeNull();
  });

  it("weekly off without a punch shows only the day", async () => {
    await show({ ...base, dayType: "WeeklyOff", status: "WeeklyOff" });
    await waitFor(() => expect(screen.getByText(/Today: Weekly off/)).toBeInTheDocument());
    expect(screen.queryByText(/non-working day/)).toBeNull();
  });
});

describe("attendance period range", () => {
  it.each([
    ["Week", "2026-12-13T09:00:00+05:30", "2026-12-07", "2026-12-13"],
    ["Month", "2026-12-31T23:30:00+05:30", "2026-12-01", "2026-12-31"],
    ["Last Week", "2026-12-13T09:00:00+05:30", "2026-11-30", "2026-12-06"],
  ])("%s on %s covers %s to %s, last day included", async (period, now, from, to) => {
    const { getAttendancePeriodRange } = await import("@features/mentor/utils/attendanceDateRange");
    const range = getAttendancePeriodRange(period, new Date(now));
    expect([range.fromDate, range.toDate]).toEqual([from, to]);
    // The page filters rows by these date keys, so a record dated on the last day is inside the period.
    expect(to >= range.fromDate && to <= range.toDate).toBe(true);
  });
});
