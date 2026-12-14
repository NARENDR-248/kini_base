import { authService } from "@shared/services/authService";
import apiClient from "@shared/services/apiClient";
import { API_ENDPOINTS } from "@/api/endpoints";

const E = API_ENDPOINTS.superAdmin;
const bodyOf = (response) => response?.data?.data ?? response?.data ?? response;

// Two-step calls carry their own short-lived token, never the stored session,
// and a wrong code must not trigger the app-wide "session expired" redirect.
const withToken = (token) => ({ bearerToken: token, skipAuthRedirect: true });

export const superAdminAuth = {
  /** Password step: { token } | { mfaRequired, challengeToken } | { mfaSetupRequired, token } */
  login: async ({ email, password }) => {
    return authService.loginSuperAdmin({
      email: String(email || "").trim().toLowerCase(),
      password,
    });
  },

  /** Authenticator code after the password step → { token } */
  verifyMfa: async (challengeToken, code) =>
    bodyOf(await apiClient.post(E.loginMfa, { code }, withToken(challengeToken))),

  /** New authenticator secret → { secretKey, otpAuthUri } */
  beginMfaSetup: async (setupToken) =>
    bodyOf(await apiClient.post(E.mfaSetup, null, withToken(setupToken))),

  /** Confirms the first code → { token } (full session) */
  enableMfa: async (setupToken, code) =>
    bodyOf(await apiClient.post(E.mfaEnable, { code }, withToken(setupToken))),

  // ---- Password recovery (no session): email → 6-digit code → new password ----
  forgotPassword: async ({ email }) =>
    bodyOf(await apiClient.post(E.passwordForgot, { email }, { skipAuth: true, skipAuthRedirect: true })),
  /** → { resetToken } */
  verifyOtp: async ({ email, otp }) =>
    bodyOf(await apiClient.post(E.passwordVerifyCode, { email, code: otp }, { skipAuth: true, skipAuthRedirect: true })),
  resetPassword: async ({ email, newPassword, confirmPassword, verificationToken }) =>
    bodyOf(await apiClient.post(E.passwordReset, { email, resetToken: verificationToken, newPassword, confirmPassword }, { skipAuth: true, skipAuthRedirect: true })),

  // ---- Signed-in account ----
  profile: async () => bodyOf(await apiClient.get(E.profile)),
  changePassword: async ({ currentPassword, newPassword, confirmPassword }) =>
    bodyOf(await apiClient.post(E.passwordChange, { currentPassword, newPassword, confirmPassword })),
  /** Records the sign-out in the audit log; never blocks signing out. */
  logout: async () => apiClient.post(E.logout, null, { skipAuthRedirect: true }).catch(() => null),
};

export default superAdminAuth;
