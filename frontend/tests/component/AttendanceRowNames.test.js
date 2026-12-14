import { describe, expect, it } from "vitest";
import { normalizeAttendanceRows } from "../../src/features/live-classes/utils/liveClassMappers";

// Shape of GET /api/Attendance/liveclass/{id}: the attendance row with the student nested.
const apiRow = (overrides = {}) => ({
  attendanceId: 2,
  studentId: 9,
  student: { studentId: 9, firstName: " Ravi ", lastName: "Kumar", email: "ravi@test" },
  status: "Present",
  firstJoinTime: "2026-12-06T10:02:00",
  lastLeaveTime: "2026-12-06T10:50:00",
  totalDurationMinutes: 48,
  ...overrides,
});

describe("normalizeAttendanceRows", () => {
  it("names the student from the nested first and last name", () => {
    const [row] = normalizeAttendanceRows([apiRow()]);
    expect(row.name).toBe("Ravi Kumar");
    expect(row.email).toBe("ravi@test");
    expect(row.studentId).toBe(9);
    expect(row.status).toBe("present");
  });

  it("reads join, leave and duration from the attendance row", () => {
    const [row] = normalizeAttendanceRows([apiRow()]);
    expect(row.joinedAt).toBe("2026-12-06T10:02:00");
    expect(row.leftAt).toBe("2026-12-06T10:50:00");
    expect(row.durationLabel).not.toBe("Not Available");
  });

  it("uses a first name alone, prefers an explicit name, and falls back only when none exists", () => {
    const [firstOnly, explicit, none] = normalizeAttendanceRows([
      apiRow({ student: { firstName: "Asha", lastName: null } }),
      apiRow({ studentName: "Given Name" }),
      apiRow({ student: { firstName: "  ", lastName: "" } }),
    ]);
    expect(firstOnly.name).toBe("Asha");
    expect(explicit.name).toBe("Given Name");
    expect(none.name).toBe("Student");
  });
});
