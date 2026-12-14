import { hrField } from "@features/hr/services/hrApi";

/**
 * One definition of "on leave today", shared by Employee Management and Mentors so the two pages
 * can never disagree. A person is on leave when an APPROVED request from GET /api/hr/leave spans
 * today (browser's local date, inclusive on both ends).
 */

export const localDateKey = (date) =>
  `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;

export const isApprovedLeaveStatus = (status) =>
  String(status ?? "").trim().toLowerCase() === "approved";

export const isLeaveActiveToday = (row, todayKey = localDateKey(new Date())) => {
  if (!isApprovedLeaveStatus(hrField(row, "status"))) return false;
  const from = hrField(row, "fromDate", "startDate");
  const to = hrField(row, "toDate", "endDate");
  if (!from || !to) return false;
  return String(from).slice(0, 10) <= todayKey && todayKey <= String(to).slice(0, 10);
};

/** Employees.EmployeeId of a leave row. The HR API sends it as "EMP-001"; plain numbers are accepted too. */
export const leaveEmployeeRecordId = (row) => {
  const raw = hrField(row, "employeeId");
  const match = /^(?:EMP-?)?0*(\d+)$/i.exec(String(raw ?? "").trim());
  return match ? Number(match[1]) : null;
};

/** Employee record ids (numbers) with approved leave covering today. */
export const employeesOnLeaveToday = (rows = [], today = new Date()) => {
  const todayKey = localDateKey(today);
  return new Set(rows.filter((row) => isLeaveActiveToday(row, todayKey))
    .map(leaveEmployeeRecordId)
    .filter((id) => id != null));
};
