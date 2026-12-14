import apiClient from "./apiClient";

/**
 * HRMS Phase 1, Step 3: shifts, assignments, holidays, weekly offs and the attendance policy.
 * The server takes the institute from the sign-in; every list is that institute's only.
 */
const base = "/api/hr";
const body = (response) => response?.data?.data ?? response?.data;
const id = (value) => encodeURIComponent(value);

export const attendanceSetupApi = {
  overview: () => apiClient.get(`${base}/attendance-setup/overview`).then(body),
  employees: () => apiClient.get(`${base}/attendance-setup/employees`).then(body),
  calendar: (employeeId, year, month) => apiClient.get(`${base}/attendance-setup/calendar`, { params: { employeeId, year, month } }).then(body),

  shifts: (includeInactive = false) => apiClient.get(`${base}/shifts`, { params: { includeInactive } }).then(body),
  createShift: (dto) => apiClient.post(`${base}/shifts`, dto).then(body),
  updateShift: (shiftId, dto) => apiClient.put(`${base}/shifts/${id(shiftId)}`, dto).then(body),
  setDefaultShift: (shiftId) => apiClient.post(`${base}/shifts/${id(shiftId)}/default`, {}).then(body),
  /** Resolves to the server's message ("Shift deleted." or "Shift deactivated. …"). */
  deleteShift: (shiftId) => apiClient.delete(`${base}/shifts/${id(shiftId)}`).then((r) => r?.data?.message),

  shiftAssignments: (employeeId) => apiClient.get(`${base}/shift-assignments`, { params: { employeeId } }).then(body),
  assignShift: (dto) => apiClient.post(`${base}/shift-assignments`, dto).then(body),
  deleteShiftAssignment: (assignmentId) => apiClient.delete(`${base}/shift-assignments/${id(assignmentId)}`).then(body),

  holidays: (year) => apiClient.get(`${base}/holidays`, { params: { year } }).then(body),
  createHoliday: (dto) => apiClient.post(`${base}/holidays`, dto).then(body),
  updateHoliday: (holidayId, dto) => apiClient.put(`${base}/holidays/${id(holidayId)}`, dto).then(body),
  deleteHoliday: (holidayId) => apiClient.delete(`${base}/holidays/${id(holidayId)}`).then(body),
  importHolidays: (rows) => apiClient.post(`${base}/holidays/import`, { rows }).then(body),

  weeklyOffs: () => apiClient.get(`${base}/weekly-offs`).then(body),
  createWeeklyOff: (dto) => apiClient.post(`${base}/weekly-offs`, dto).then(body),
  updateWeeklyOff: (policyId, dto) => apiClient.put(`${base}/weekly-offs/${id(policyId)}`, dto).then(body),
  setDefaultWeeklyOff: (policyId) => apiClient.post(`${base}/weekly-offs/${id(policyId)}/default`, {}).then(body),
  deleteWeeklyOff: (policyId) => apiClient.delete(`${base}/weekly-offs/${id(policyId)}`).then(body),
  weeklyOffAssignments: (employeeId) => apiClient.get(`${base}/weekly-offs/assignments`, { params: { employeeId } }).then(body),
  assignWeeklyOff: (dto) => apiClient.post(`${base}/weekly-offs/assignments`, dto).then(body),
  deleteWeeklyOffAssignment: (assignmentId) => apiClient.delete(`${base}/weekly-offs/assignments/${id(assignmentId)}`).then(body),

  policy: () => apiClient.get(`${base}/attendance-policy`).then(body),
  savePolicy: (dto) => apiClient.put(`${base}/attendance-policy`, dto).then(body),

  // D8: devices staff use for check-in.
  staffDevices: (status) => apiClient.get(`${base}/staff-devices`, { params: { status } }).then(body),
  approveDevice: (deviceId) => apiClient.post(`${base}/staff-devices/${id(deviceId)}/approve`, {}).then(body),
  revokeDevice: (deviceId) => apiClient.post(`${base}/staff-devices/${id(deviceId)}/revoke`, {}).then(body),
};

/**
 * HRMS Phase 1, Step 5: daily attendance board, incomplete-days queue, HR overrides, the admin recompute,
 * and the signed-in staff member's own daily statuses.
 */
export const dailyAttendanceApi = {
  board: ({ date, status, departmentId, search } = {}) =>
    apiClient.get(`${base}/attendance/daily`, { params: { date, status: status || undefined, departmentId: departmentId || undefined, search: search || undefined } }).then(body),
  incomplete: ({ from, to } = {}) => apiClient.get(`${base}/attendance/incomplete`, { params: { from, to } }).then(body),
  override: (summaryId, dto) => apiClient.post(`${base}/attendance/days/${id(summaryId)}/override`, dto).then(body),
  recompute: (dto) => apiClient.post(`${base}/attendance/days/recompute`, dto).then(body),
  myDays: ({ from, to } = {}) => apiClient.get("/api/EmployeeAttendance/my/days", { params: { from, to } }).then(body),
};

/**
 * HRMS Phase 1, Step 6: monthly attendance statements, finalization, locking (institute admin) and the month history,
 * and the signed-in staff member's own monthly statement. Attendance only: no salary figures.
 */
const monthParams = ({ year, month, search, role, shift, status } = {}) => ({
  year, month, search: search || undefined, role: role || undefined, shift: shift || undefined, status: status || undefined,
});
export const monthlyAttendanceApi = {
  month: (filter) => apiClient.get(`${base}/attendance/month`, { params: monthParams(filter) }).then(body),
  statement: (employeeId, { year, month }) => apiClient.get(`${base}/attendance/month/employee/${id(employeeId)}`, { params: { year, month } }).then(body),
  history: ({ year, month }) => apiClient.get(`${base}/attendance/month/history`, { params: { year, month } }).then(body),
  /** Resolves to the CSV as a Blob (same filters and permissions as the page). */
  exportCsv: (filter) => apiClient.get(`${base}/attendance/month/export`, { params: monthParams(filter), responseType: "blob" }).then((r) => r.data),
  finalize: ({ year, month }, dto = {}) => apiClient.post(`${base}/attendance/month/finalize`, dto, { params: { year, month } }).then(body),
  lock: ({ year, month }) => apiClient.post(`${base}/attendance/month/lock`, {}, { params: { year, month } }).then(body),
  unlock: ({ year, month }, reason) => apiClient.post(`${base}/attendance/month/unlock`, { reason }, { params: { year, month } }).then(body),
  myMonth: ({ year, month } = {}) => apiClient.get("/api/EmployeeAttendance/my/month", { params: { year, month } }).then(body),
};

/** D8: the signed-in staff member's own day and device (HR and mentors). */
export const staffTodayApi = {
  today: () => apiClient.get("/api/EmployeeAttendance/my/today").then(body),
  registerDevice: () => apiClient.post("/api/EmployeeAttendance/my/device", {}).then(body),
};

/** D8 check-in refusals whose server message is the one to show (device approval, office network). */
export const STAFF_SECURITY_CODES = ["DEVICE_NOT_APPROVED", "DEVICE_LIMIT", "NETWORK_NOT_ALLOWED"];
export const staffSecurityMessage = (error) =>
  STAFF_SECURITY_CODES.includes(error?.response?.data?.code) ? error.response.data.message : null;

/** The server's message for a refusal, with field errors when it sent them. */
export const apiError = (error, fallback) => ({
  message: error?.response?.data?.message || fallback,
  fields: error?.response?.data?.details && !Array.isArray(error.response.data.details) ? error.response.data.details : {},
  rows: Array.isArray(error?.response?.data?.details) ? error.response.data.details : [],
});
