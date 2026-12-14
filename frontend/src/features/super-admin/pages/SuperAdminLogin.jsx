import { useEffect, useState } from "react";
import { Navigate, Link, useNavigate, useSearchParams } from "react-router-dom";
import { motion } from "framer-motion";
import { ArrowLeft, ArrowRight, Building2, Clock, Copy, Eye, EyeOff, KeyRound, Lock, Mail, Moon, ShieldCheck, Smartphone, Sun, X } from "lucide-react";
import AuthHero from "@features/auth/components/AuthHero";
import HeroBackground from "@features/auth/components/HeroBackground";
import GrainOverlay from "@features/auth/components/GrainOverlay";
import GlowOrb from "@features/auth/components/GlowOrb";
import { useThemeContext } from "@shared/context/ThemeContext";
import { useSuperAdminLogin } from "../hooks/useSuperAdminLogin";
import { useAuth } from "@shared/hooks/useAuth";
import { ROUTES } from "@shared/constants/routeConstants";
import SuperAdminPasswordRecovery from "../components/SuperAdminPasswordRecovery";

const SESSION_NOTICES = {
  expired: { title: "Your session has ended", text: "For security, Super Admin sign-ins expire after a while. Sign in again to continue." },
  inactive: { title: "Your account is deactivated", text: "Your platform account was deactivated. Ask a Super Admin to activate it." },
};

const inputClass = "h-[52px] w-full rounded-xl border border-slate-300 bg-white px-4 text-center font-mono text-xl font-bold tracking-[.5em] text-slate-950 shadow-sm outline-none transition hover:border-slate-400 focus:border-blue-600 focus:ring-4 focus:ring-blue-100 dark:border-slate-700 dark:bg-slate-950 dark:text-white dark:focus:ring-blue-500/20";

/** The authenticator-code step, and on first sign-in the authenticator setup above it. */
function TwoStepPanel({ step, setup, isLoading, onSubmit, onBack }) {
  const [code, setCode] = useState("");
  const ready = code.length === 6;
  const copyKey = () => navigator.clipboard?.writeText(setup?.secretKey || "").then(() => {}, () => {});
  const groupedKey = (setup?.secretKey || "").replace(/(.{4})/g, "$1 ").trim();

  return (
    <form onSubmit={(event) => { event.preventDefault(); if (ready && !isLoading) onSubmit(code); }} className="space-y-4">
      {step === "setup" ? (
        <div className="space-y-3 rounded-2xl border border-blue-200 bg-blue-50/60 p-4 text-sm text-slate-700 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-slate-200">
          <p className="flex items-center gap-2 font-bold text-slate-900 dark:text-white"><Smartphone size={16} /> Set up two-step sign-in</p>
          <ol className="list-decimal space-y-1.5 pl-5 text-xs leading-5">
            <li>Open an authenticator app (Google Authenticator, Microsoft Authenticator or Authy).</li>
            <li>Add an account and choose <span className="font-semibold">Enter a setup key</span>, or on this phone <a href={setup?.otpAuthUri} className="font-semibold text-blue-600 underline dark:text-cyan-400">open it in the app</a>.</li>
            <li>Enter the 6-digit code the app shows.</li>
          </ol>
          <div className="flex items-center gap-2 rounded-xl border border-slate-200 bg-white p-2.5 dark:border-slate-700 dark:bg-slate-950">
            <KeyRound size={16} className="shrink-0 text-slate-500" />
            <code className="min-w-0 flex-1 break-all font-mono text-xs font-semibold text-slate-900 dark:text-white" aria-label="Setup key">{groupedKey}</code>
            <button type="button" onClick={copyKey} className="flex h-8 w-8 shrink-0 items-center justify-center rounded-lg text-slate-500 transition hover:bg-slate-100 dark:hover:bg-slate-800" aria-label="Copy setup key"><Copy size={15} /></button>
          </div>
          <p className="text-[11px] leading-4 text-slate-500 dark:text-slate-400">Keep this key private. Anyone with it can create your sign-in codes.</p>
        </div>
      ) : (
        <p className="text-sm font-medium text-slate-600 dark:text-slate-300">Enter the 6-digit code from your authenticator app.</p>
      )}

      <div>
        <label htmlFor="super-admin-code" className="mb-2 block text-xs font-semibold tracking-wide text-slate-700 dark:text-slate-200">Authentication code</label>
        <input
          id="super-admin-code"
          inputMode="numeric"
          autoComplete="one-time-code"
          autoFocus
          maxLength={6}
          value={code}
          onChange={(event) => setCode(event.target.value.replace(/\D/g, "").slice(0, 6))}
          className={inputClass}
          placeholder="000000"
        />
      </div>

      <button type="submit" disabled={!ready || isLoading} className="flex h-[52px] w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-[#0f55f7] to-[#06b6a8] px-4 text-sm font-bold text-white shadow-[0_10px_24px_rgba(15,85,247,.25)] transition hover:-translate-y-0.5 hover:brightness-105 disabled:cursor-not-allowed disabled:opacity-50">
        {isLoading ? <><span className="h-4 w-4 animate-spin rounded-full border-2 border-white/40 border-t-white" />Checking...</> : <>{step === "setup" ? "Turn on and sign in" : "Verify and sign in"}<ArrowRight size={16} /></>}
      </button>

      <button type="button" onClick={onBack} className="flex w-full items-center justify-center gap-1.5 text-sm font-semibold text-slate-500 transition hover:text-slate-800 dark:text-slate-400 dark:hover:text-white">
        <ArrowLeft size={15} /> Use a different account
      </button>
    </form>
  );
}

const SuperAdminLogin = () => {
  const navigate = useNavigate();
  const { isDark, toggle: toggleTheme } = useThemeContext();
  const { isAuthenticated, role } = useAuth();
  const { login, submitCode, startOver, resetState, step, setup, isLoading, errorMessage } = useSuperAdminLogin();
  const [showPassword, setShowPassword] = useState(false);
  // Super Admin accounts recover here, never through the general user reset.
  const [recovering, setRecovering] = useState(false);
  const [form, setForm] = useState({ email: "", password: "", rememberMe: false });
  // Set by the API client when a signed-in session is refused (?session=expired|inactive).
  const [searchParams] = useSearchParams();
  const sessionNotice = SESSION_NOTICES[searchParams.get("session")];

  useEffect(() => resetState(), [resetState]);

  if (isAuthenticated && role === "super-admin") {
    return <Navigate to={ROUTES.SUPER_ADMIN.DASHBOARD} replace />;
  }

  const submit = (event) => {
    event.preventDefault();
    login(form);
  };

  return (
    <main className={`fixed inset-0 flex min-h-dvh w-full items-center justify-center overflow-x-hidden overflow-y-auto transition-colors duration-300 lg:h-dvh lg:overflow-hidden ${isDark ? "bg-slate-950" : "bg-slate-100"}`}>
      <HeroBackground />
      <GrainOverlay />
      <GlowOrb className="pointer-events-none absolute left-1/2 top-1/2 h-[500px] w-[500px] -translate-x-1/2 -translate-y-1/2 rounded-full bg-brand/10 blur-[120px]" />

      <div className={`relative z-10 grid min-h-[620px] w-full grid-cols-1 overflow-hidden border shadow-[0_32px_80px_-18px_rgba(8,15,70,.55)] lg:h-full lg:min-h-0 lg:grid-cols-[55%_45%] ${isDark ? "border-indigo-400/70 bg-[#070b35]" : "border-indigo-300/70 bg-[#070b35]"}`}>
        <div className="relative h-72 w-full overflow-hidden bg-[#070b35] sm:h-80 lg:h-full">
          <AuthHero />
        </div>

        <section className="relative m-0 flex min-h-0 w-full flex-col justify-start overflow-y-auto bg-white pb-6 pt-16 dark:bg-slate-900 lg:m-3 lg:w-auto lg:rounded-[24px] xl:m-4">
          <div className="absolute right-6 top-5 z-30 flex items-center gap-2">
            <button type="button" onClick={toggleTheme} className="flex h-8 w-8 items-center justify-center rounded-lg border border-slate-200/60 bg-white/80 text-slate-500 transition hover:bg-slate-50 dark:border-slate-800 dark:bg-slate-950 dark:text-amber-400" aria-label="Toggle theme">
              {isDark ? <Sun size={14} /> : <Moon size={14} />}
            </button>
            <button type="button" onClick={() => navigate("/")} className="flex h-8 w-8 items-center justify-center rounded-lg border border-slate-200/60 bg-white/80 text-slate-500 transition hover:bg-slate-50 dark:border-slate-800 dark:bg-slate-950 dark:text-slate-400" aria-label="Close">
              <X size={14} />
            </button>
          </div>

          <motion.div initial={{ opacity: 0, y: 10 }} animate={{ opacity: 1, y: 0 }} className="mx-auto flex w-full max-w-[410px] shrink-0 flex-col px-5 py-3 sm:px-6">
            <header className="mb-5">
              <div className="mb-3 flex h-11 w-11 items-center justify-center rounded-xl bg-gradient-to-br from-blue-600 to-indigo-700 text-white shadow-lg shadow-blue-600/20"><ShieldCheck size={22} /></div>
              <p className="text-[11px] font-extrabold uppercase tracking-[.2em] text-blue-600 dark:text-cyan-400">Secure Super Admin Portal</p>
              <h1 className="mt-1.5 text-3xl font-extrabold tracking-[-.04em] text-slate-950 dark:text-white">{recovering ? "Account recovery" : step === "credentials" ? <>Welcome Back! <span className="inline-block origin-bottom animate-bounce">👋</span></> : "Two-step sign-in"}</h1>
              <p className="mt-2 text-sm font-medium text-slate-600 dark:text-slate-300">{recovering ? "Reset your Super Admin password with a code sent to your email" : step === "credentials" ? "Sign in to manage the complete platform" : "One more step to protect the platform"}</p>
            </header>

            {errorMessage && (
              <div role="alert" className="mb-4 flex items-start gap-3 rounded-2xl border border-red-300 bg-red-50 p-4 text-red-700 dark:border-red-500/30 dark:bg-red-500/10 dark:text-red-300">
                <div className="mt-0.5 grid h-7 w-7 shrink-0 place-items-center rounded-full bg-red-100 font-bold dark:bg-red-500/20">!</div>
                <div><p className="text-sm font-bold">Sign in failed</p><p className="mt-1 text-xs font-medium leading-5">{errorMessage}</p></div>
              </div>
            )}

            {sessionNotice && !errorMessage && !recovering && step === "credentials" && (
              <div role="status" className="mb-4 flex items-start gap-3 rounded-2xl border border-amber-300 bg-amber-50 p-4 text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
                <Clock className="mt-0.5 h-5 w-5 shrink-0" aria-hidden="true" />
                <div><p className="text-sm font-bold">{sessionNotice.title}</p><p className="mt-1 text-xs font-medium leading-5">{sessionNotice.text}</p></div>
              </div>
            )}

            {recovering ? (
              <SuperAdminPasswordRecovery onBackToSignIn={() => setRecovering(false)} />
            ) : step !== "credentials" ? (
              <TwoStepPanel key={step} step={step} setup={setup} isLoading={isLoading} onSubmit={submitCode} onBack={startOver} />
            ) : (
            <form onSubmit={submit} className="space-y-4">
              <div>
                <label htmlFor="super-admin-email" className="mb-2 block text-xs font-semibold tracking-wide text-slate-700 dark:text-slate-200">Email Address</label>
                <div className="relative">
                  <Mail className="absolute left-4 top-1/2 h-5 w-5 -translate-y-1/2 text-slate-500" />
                  <input id="super-admin-email" type="email" required autoComplete="username" value={form.email} onChange={(event) => setForm((value) => ({ ...value, email: event.target.value }))} className="h-[52px] w-full rounded-xl border border-slate-300 bg-white pl-12 pr-4 text-sm font-medium text-slate-950 shadow-sm outline-none transition hover:border-slate-400 focus:border-blue-600 focus:ring-4 focus:ring-blue-100 dark:border-slate-700 dark:bg-slate-950 dark:text-white dark:focus:ring-blue-500/20" placeholder="admin@kiniedxhub.com" />
                </div>
              </div>

              <div>
                <div className="mb-2 flex items-center justify-between">
                  <label htmlFor="super-admin-password" className="block text-xs font-semibold tracking-wide text-slate-700 dark:text-slate-200">Password</label>
                  <button type="button" onClick={() => { resetState(); setRecovering(true); }} className="rounded text-sm font-semibold text-blue-600 hover:underline focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-blue-500 dark:text-cyan-400">Forgot Password?</button>
                </div>
                <div className="relative">
                  <Lock className="absolute left-4 top-1/2 h-5 w-5 -translate-y-1/2 text-slate-500" />
                  <input id="super-admin-password" type={showPassword ? "text" : "password"} minLength={8} required autoComplete="current-password" value={form.password} onChange={(event) => setForm((value) => ({ ...value, password: event.target.value }))} className="h-[52px] w-full rounded-xl border border-slate-300 bg-white pl-12 pr-12 text-sm font-medium text-slate-950 shadow-sm outline-none transition hover:border-slate-400 focus:border-blue-600 focus:ring-4 focus:ring-blue-100 dark:border-slate-700 dark:bg-slate-950 dark:text-white dark:focus:ring-blue-500/20" placeholder="Enter your password" />
                  <button type="button" onClick={() => setShowPassword((value) => !value)} className="absolute right-2 top-1/2 flex h-10 w-10 -translate-y-1/2 items-center justify-center rounded-xl text-slate-500 transition hover:bg-slate-100 dark:hover:bg-slate-800" aria-label={showPassword ? "Hide password" : "Show password"}>{showPassword ? <EyeOff size={19} /> : <Eye size={19} />}</button>
                </div>
              </div>

              <label className="flex cursor-pointer items-center gap-2 text-sm font-medium text-slate-600 dark:text-slate-300"><input type="checkbox" checked={form.rememberMe} onChange={(event) => setForm((value) => ({ ...value, rememberMe: event.target.checked }))} className="h-4 w-4 rounded border-slate-400 accent-blue-600" />Remember me for 30 days</label>

              <button type="submit" disabled={isLoading} className="flex h-[52px] w-full items-center justify-center gap-2 rounded-xl bg-gradient-to-r from-[#0f55f7] to-[#06b6a8] px-4 text-sm font-bold text-white shadow-[0_10px_24px_rgba(15,85,247,.25)] transition hover:-translate-y-0.5 hover:brightness-105 disabled:cursor-not-allowed disabled:opacity-50">
                {isLoading ? <><span className="h-4 w-4 animate-spin rounded-full border-2 border-white/40 border-t-white" />Signing in...</> : <>Sign in<ArrowRight size={16} /></>}
              </button>
            </form>
            )}

            <div className="relative my-5"><div className="absolute inset-0 flex items-center"><div className="w-full border-t border-slate-100 dark:border-slate-800" /></div><div className="relative flex justify-center"><span className="bg-white px-3 text-[10px] font-bold uppercase tracking-widest text-slate-400 dark:bg-slate-900">Other portals</span></div></div>

            <Link to={ROUTES.AUTH.LOGIN} className="flex h-11 w-full items-center justify-center gap-2 rounded-xl border border-slate-300 bg-white text-sm font-bold text-slate-600 transition hover:border-blue-300 hover:bg-blue-50 hover:text-blue-700 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-300"><Building2 size={16} />Student, Employee or Organization Login</Link>
          </motion.div>
        </section>
      </div>
    </main>
  );
};

export default SuperAdminLogin;
