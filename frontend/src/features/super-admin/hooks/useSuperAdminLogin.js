import { useCallback, useRef, useState } from "react";
import { useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { useAuth } from "@shared/hooks/useAuth";
import { ROUTES } from "@shared/constants/routeConstants";
import { ROLES } from "@shared/constants/roles";
import getApiErrorMessage from "@/utils/getApiErrorMessage";
import { superAdminAuth } from "../services/superAdminAuth";

const tokenOf = (response) => {
  const nested = response?.data && typeof response.data === "object" ? response.data : {};
  return response?.token || response?.accessToken || response?.jwtToken
    || nested?.token || nested?.accessToken || nested?.jwtToken || "";
};

/**
 * Super Admin sign-in in up to three steps:
 *   "credentials" → password
 *   "code"        → 6-digit authenticator code (two-step sign-in is on)
 *   "setup"       → first sign-in: connect an authenticator app, confirm a code
 * Only a full session (after a code) is stored; the short-lived tokens of the
 * middle steps stay in memory and are never persisted.
 */
export const useSuperAdminLogin = () => {
  const navigate = useNavigate();
  const { login: persistLogin } = useAuth();
  const [status, setStatus] = useState("idle");
  const [errorMessage, setErrorMessage] = useState("");
  const [step, setStep] = useState("credentials");
  const [setup, setSetup] = useState(null); // { secretKey, otpAuthUri }
  const pending = useRef({ token: "", email: "", rememberMe: false });

  const resetState = useCallback(() => {
    setStatus("idle");
    setErrorMessage("");
  }, []);

  const startOver = useCallback(() => {
    pending.current = { token: "", email: "", rememberMe: false };
    setSetup(null);
    setStep("credentials");
    setStatus("idle");
    setErrorMessage("");
  }, []);

  const fail = useCallback((error, fallback) => {
    const status = error?.response?.status;
    const message = status === 429
      ? "Too many attempts. Please wait a few minutes and try again."
      : error?.response?.data?.message || getApiErrorMessage(error, fallback);
    setErrorMessage(message);
    setStatus("error");
    // The middle-step token has expired or was refused: back to the password.
    if (status === 401 && ["SESSION_INVALID", undefined].includes(error?.response?.data?.code) && pending.current.token) {
      pending.current.token = "";
      setSetup(null);
      setStep("credentials");
    }
  }, []);

  const finish = useCallback((response) => {
    const token = tokenOf(response);
    if (!token) throw new Error("Sign-in succeeded, but no session was returned.");
    const email = pending.current.email;
    const user = { name: "Super Admin", email, identityVerifiedFromLogin: true, role: ROLES.SUPER_ADMIN };
    persistLogin({ token, user, response: { ...response, role: ROLES.SUPER_ADMIN }, rememberMe: pending.current.rememberMe });
    pending.current = { token: "", email: "", rememberMe: false };
    setStatus("success");
    toast.success(response?.message || "Super Admin login successful");
    navigate(ROUTES.SUPER_ADMIN.DASHBOARD, { replace: true });
  }, [navigate, persistLogin]);

  const login = useCallback(async ({ email, password, rememberMe }) => {
    setStatus("loading");
    setErrorMessage("");
    pending.current = { token: "", email: String(email || "").trim().toLowerCase(), rememberMe: Boolean(rememberMe) };
    try {
      const response = await superAdminAuth.login({ email, password });

      if (response?.mfaRequired) {
        pending.current.token = response.challengeToken;
        setStep("code");
        setStatus("idle");
        return;
      }

      if (response?.mfaSetupRequired) {
        pending.current.token = tokenOf(response);
        const secret = await superAdminAuth.beginMfaSetup(pending.current.token);
        setSetup(secret);
        setStep("setup");
        setStatus("idle");
        return;
      }

      finish(response);
    } catch (error) {
      fail(error, error?.response?.status === 401 ? "Invalid Super Admin email or password." : "Unable to sign in to the Super Admin portal.");
    }
  }, [fail, finish]);

  const submitCode = useCallback(async (code) => {
    setStatus("loading");
    setErrorMessage("");
    try {
      const response = step === "setup"
        ? await superAdminAuth.enableMfa(pending.current.token, code)
        : await superAdminAuth.verifyMfa(pending.current.token, code);
      finish(response);
    } catch (error) {
      fail(error, "That code is not valid. Check your authenticator app and try again.");
    }
  }, [fail, finish, step]);

  return {
    login,
    submitCode,
    startOver,
    resetState,
    step,
    setup,
    status,
    isLoading: status === "loading",
    errorMessage,
  };
};
