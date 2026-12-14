import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { AlertTriangle, Check, KeyRound, Loader2, LogIn, Mail, ShieldCheck, XCircle } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import apiClient from "@shared/services/apiClient";
import { API_ENDPOINTS } from "@/api/endpoints";
import getApiErrorMessage from "@/utils/getApiErrorMessage";
import { superAdminAuth } from "../services/superAdminAuth";

// Same policy the backend enforces for platform owner accounts.
const PASSWORD_RULES = [
  { label: "12+ characters", test: (v) => v.length >= 12 },
  { label: "Uppercase letter", test: (v) => /[A-Z]/.test(v) },
  { label: "Lowercase letter", test: (v) => /[a-z]/.test(v) },
  { label: "Number", test: (v) => /\d/.test(v) },
  { label: "Symbol", test: (v) => /[^A-Za-z0-9]/.test(v) },
];

const EVENT_LABELS = {
  "SignIn.Succeeded": "Signed in",
  "SignIn.Failed": "Failed sign-in",
  "SignIn.LockedOut": "Locked after failed attempts",
  "SignOut": "Signed out",
  "Password.Changed": "Password changed",
  "Password.Reset": "Password reset by email code",
  "Mfa.Enabled": "Two-step sign-in turned on",
};

const formatDateTime = (value) => {
  if (!value) return "—";
  const date = new Date(String(value).endsWith("Z") ? value : `${value}Z`);
  return Number.isNaN(date.getTime()) ? "—" : date.toLocaleString("en-IN", { day: "2-digit", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });
};

const Card = ({ title, icon: Icon, children }) => (
  <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
    <h2 className="mb-4 flex items-center gap-2 text-base font-bold text-slate-900 dark:text-white"><Icon className="h-5 w-5 text-blue-600" />{title}</h2>
    {children}
  </section>
);

const INPUT = "h-11 w-full rounded-xl border border-slate-300 bg-white px-3.5 text-sm font-medium text-slate-900 shadow-sm focus:border-blue-500 focus:outline-none focus:ring-2 focus:ring-blue-200 dark:border-slate-700 dark:bg-slate-950 dark:text-white";

export default function SuperAdminProfile() {
  const [profile, setProfile] = useState({ status: "loading" });
  const [activity, setActivity] = useState({ status: "loading", rows: [] });
  const [form, setForm] = useState({ currentPassword: "", newPassword: "", confirmPassword: "" });
  const [saving, setSaving] = useState(false);
  const [formError, setFormError] = useState("");

  const load = useCallback(async () => {
    try {
      const data = await superAdminAuth.profile();
      setProfile({ status: "success", data });
      try {
        const response = await apiClient.get(API_ENDPOINTS.superAdmin.auditLogs, { params: { search: data.email, pageSize: 10 } });
        const body = response?.data?.data && !Array.isArray(response.data.data) ? response.data.data : response?.data;
        setActivity({ status: "success", rows: (body?.data ?? []).filter((r) => EVENT_LABELS[r.action]) });
      } catch {
        setActivity({ status: "error", rows: [] });
      }
    } catch (error) {
      setProfile({ status: "error", error: getApiErrorMessage(error, "Your profile could not be loaded.") });
    }
  }, []);

  useEffect(() => {
    // Initial load of the signed-in account.
    // eslint-disable-next-line react-hooks/set-state-in-effect
    load();
  }, [load]);

  const passed = PASSWORD_RULES.map((rule) => rule.test(form.newPassword));
  const valid = passed.every(Boolean) && form.newPassword === form.confirmPassword && form.currentPassword.length > 0;

  const submit = async (event) => {
    event.preventDefault();
    if (!valid || saving) return;
    setSaving(true);
    setFormError("");
    try {
      await superAdminAuth.changePassword(form);
      setForm({ currentPassword: "", newPassword: "", confirmPassword: "" });
      toast.success("Password changed");
      load();
    } catch (error) {
      setFormError(error?.response?.data?.message || getApiErrorMessage(error, "Your password could not be changed."));
    } finally {
      setSaving(false);
    }
  };

  if (profile.status === "loading") {
    return <div className="flex items-center justify-center gap-2 p-12 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading your profile…</div>;
  }
  if (profile.status === "error") {
    return (
      <div role="alert" className="m-4 flex flex-col items-center gap-3 rounded-2xl border border-slate-200 bg-white p-10 text-center dark:border-slate-800 dark:bg-slate-900">
        <AlertTriangle className="h-6 w-6 text-rose-500" />
        <p className="text-sm text-slate-600 dark:text-slate-300">{profile.error}</p>
        <button type="button" onClick={load} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Try again</button>
      </div>
    );
  }

  const p = profile.data;
  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="My Profile" subtitle="Your platform owner account and its security." />

      <div className="grid gap-3 lg:grid-cols-2">
        <Card title="Account" icon={Mail}>
          <dl className="grid grid-cols-[140px_1fr] gap-y-3 text-sm">
            <dt className="text-slate-500">Email</dt><dd className="font-semibold text-slate-900 dark:text-white">{p.email}</dd>
            <dt className="text-slate-500">Role</dt><dd className="font-semibold text-slate-900 dark:text-white">{p.role}</dd>
            <dt className="text-slate-500">Last sign-in</dt><dd className="text-slate-700 dark:text-slate-300">{formatDateTime(p.lastLoginAt)}</dd>
            <dt className="text-slate-500">Two-step sign-in</dt>
            <dd>
              {p.mfaEnabled ? (
                <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-bold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300"><ShieldCheck className="h-3.5 w-3.5" />On since {formatDateTime(p.mfaEnabledAt)}</span>
              ) : (
                <span className="inline-flex items-center gap-1.5 rounded-full bg-amber-50 px-2.5 py-1 text-xs font-bold text-amber-700">Not set up</span>
              )}
            </dd>
          </dl>
          <p className="mt-4 text-xs text-slate-500">Two-step sign-in is required for platform owners and can't be turned off here. If you lose your authenticator phone, a database administrator must reset it.</p>
        </Card>

        <Card title="Change password" icon={KeyRound}>
          <form onSubmit={submit} className="space-y-3" noValidate>
            {[
              ["currentPassword", "Current password", "current-password"],
              ["newPassword", "New password", "new-password"],
              ["confirmPassword", "Confirm new password", "new-password"],
            ].map(([name, label, auto]) => (
              <label key={name} className="block text-sm">
                <span className="mb-1 block font-semibold text-slate-700 dark:text-slate-200">{label}</span>
                <input type="password" autoComplete={auto} value={form[name]} className={INPUT}
                  onChange={(e) => { setForm((f) => ({ ...f, [name]: e.target.value })); setFormError(""); }} />
              </label>
            ))}
            <div className="grid grid-cols-2 gap-x-3 gap-y-1.5 rounded-xl border border-slate-200 bg-slate-50 p-3 text-[11px] dark:border-slate-700 dark:bg-slate-950/50">
              {PASSWORD_RULES.map((rule, i) => (
                <span key={rule.label} className={`flex items-center gap-1.5 font-medium ${passed[i] ? "text-emerald-600" : "text-slate-500"}`}>
                  {passed[i] ? <Check className="h-3.5 w-3.5" /> : <span className="h-3.5 w-3.5 rounded-full border border-slate-300" />}{rule.label}
                </span>
              ))}
              {form.confirmPassword && form.confirmPassword !== form.newPassword && <span className="col-span-2 text-rose-600">The passwords don't match.</span>}
            </div>
            {formError && <p role="alert" className="text-sm font-medium text-rose-600">{formError}</p>}
            <button type="submit" disabled={!valid || saving} className="inline-flex h-11 items-center gap-2 rounded-xl bg-blue-600 px-5 text-sm font-bold text-white hover:bg-blue-700 disabled:opacity-50">
              {saving && <Loader2 className="h-4 w-4 animate-spin" />}Change password
            </button>
          </form>
        </Card>
      </div>

      <Card title="Recent account activity" icon={LogIn}>
        {activity.status === "loading" ? (
          <p className="text-sm text-slate-500">Loading…</p>
        ) : activity.status === "error" ? (
          <p className="text-sm text-slate-500">Activity could not be loaded.</p>
        ) : !activity.rows.length ? (
          <p className="text-sm text-slate-500">No activity recorded yet.</p>
        ) : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {activity.rows.map((row) => (
              <li key={row.id} className="flex items-center gap-3 py-2.5 text-sm">
                {/Failed|Locked/.test(row.action) ? <XCircle className="h-4 w-4 text-rose-500" /> : <Check className="h-4 w-4 text-emerald-500" />}
                <span className="flex-1 font-medium text-slate-800 dark:text-slate-200">{EVENT_LABELS[row.action]}</span>
                <span className="hidden text-xs text-slate-500 sm:inline">{row.ipAddress ? `IP ${row.ipAddress}` : ""}</span>
                <time className="text-xs text-slate-500" dateTime={row.createdAt}>{formatDateTime(row.createdAt)}</time>
              </li>
            ))}
          </ul>
        )}
      </Card>
    </div>
  );
}
