/**
 * Phase 7I: one student account = one active session = one device. The server enforces it; this module only
 * keeps the browser's device id (issued by the server at sign-in), and turns the server's reasons into messages.
 */

const DEVICE_KEY = "kini_device_id";
const DEVICE_SHAPE = /^[a-f0-9]{32}$/;

/** Sign-in endpoints that start a student session (the device id goes with these only). */
export const STUDENT_SIGN_IN_PATHS = ["/api/Auth/login", "/api/v1/students/google-login"];

/**
 * HRMS Phase 1 (D8): requests that carry the same device id for staff: staff sign-in (Google), and check-in, check-out
 * and the device state of the attendance card. The institute may allow attendance only from HR-approved devices.
 */
export const STAFF_DEVICE_PATHS = [
  "/api/v1/employees/google-login",
  "/api/EmployeeAttendance/check-in",
  "/api/EmployeeAttendance/check-out",
  "/api/EmployeeAttendance/my/today",
  "/api/EmployeeAttendance/my/device",
];

export const getDeviceId = () => {
  try {
    const id = localStorage.getItem(DEVICE_KEY);
    return id && DEVICE_SHAPE.test(id) ? id : null;
  } catch {
    return null;
  }
};

export const rememberDeviceId = (id) => {
  try {
    if (typeof id === "string" && DEVICE_SHAPE.test(id)) localStorage.setItem(DEVICE_KEY, id);
  } catch {
    // Private mode etc.: the server simply issues a new id next time.
  }
};

/** What the sign-in page says after the server ended a student session (X-Session-Status). */
export const SESSION_MESSAGES = {
  replaced: { title: "Signed in on another device", text: "Your account has been logged in on another device. Only one device can use your account at a time. Sign in again to continue here." },
  expired: { title: "Session expired", text: "You were signed out after a period of inactivity. Sign in again to continue." },
  ended: { title: "You've been signed out", text: "Your session has ended. Sign in again to continue." },
  "password-changed": { title: "Password changed", text: "Your password was changed, so you were signed out. Sign in with your new password." },
  "account-closed": { title: "Account unavailable", text: "This account can no longer sign in. Contact your institute if you think this is a mistake." },
};
