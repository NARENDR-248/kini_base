import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import {
  BarChart3, Check, CircleDot, Clock, Crown, CreditCard, Headphones, Loader2, Mail, Plus, Power, RefreshCw, Shield, ShieldAlert, ShieldCheck, UserCheck,
  UserCog, UserPlus, UserRound, UserX, Users, X,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import { ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ColumnHeader, HeaderButton, IconAction, ListPage, ListPageHeader, ListTable } from "../components/ListPageKit";
import { accessError, platformRolesApi } from "@shared/services/accessApi";
import { refreshAccess, usePlatformPermissions } from "@shared/hooks/useAccess";
import { formatDateTime } from "@shared/utils/billingFormat";

const initials = (name) => String(name || "?").replace(/@.*/, "").split(/[\s._-]+/).filter(Boolean).slice(0, 2).map((w) => w[0].toUpperCase()).join("");

/**
 * Kini EduHub staff accounts. A new user sets their password with "Forgot password" on the
 * Super Admin sign-in page, then sets up two-step verification.
 */
export default function SuperAdminPlatformUsers() {
  const [state, setState] = useState({ loading: true, error: "", users: [], roles: [] });
  const [dialog, setDialog] = useState(null);
  const me = usePlatformPermissions("super-admin");
  const canManage = me.can("platform-users.manage");

  const load = useCallback(() => Promise.all([platformRolesApi.users(), platformRolesApi.roles().catch(() => [])]).then(
    ([users, roles]) => setState({ loading: false, error: "", users, roles }),
    (e) => setState({ loading: false, error: accessError(e, "Platform users could not be loaded.").message, users: [], roles: [] })), []);

  useEffect(() => {
    // Load once.
    load();
  }, [load]);

  const roleName = (code) => state.roles.find((r) => r.code === code)?.name ?? code;
  const users = state.users;
  return (
    <ListPage>
      <ListPageHeader title="Platform Users" subtitle="Kini EduHub staff who can sign in to the Super Admin portal."
        actions={<>
          <HeaderButton onClick={load}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</HeaderButton>
          {canManage && <HeaderButton primary onClick={() => setDialog({ kind: "create" })}><Plus className="h-4 w-4" aria-hidden="true" /> Add platform user</HeaderButton>}
        </>} />

      {!state.loading && !state.error && (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
          <KPI label="Platform users" value={users.length} icon={Users} accent="navy" />
          <KPI label="Active" value={users.filter((u) => u.isActive).length} icon={UserCheck} accent="green" />
          <KPI label="Two-step not set up" value={users.filter((u) => !u.mfaEnabled).length} icon={ShieldAlert} accent="orange" />
          <KPI label="Deactivated" value={users.filter((u) => !u.isActive).length} icon={UserX} accent="red" />
        </div>
      )}

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading ? <LoadingPanel /> : (
          <ListTable minWidth={980} head={<>
            <ColumnHeader label="User" Icon={Users} tone="text-[#0B1F4D] dark:text-white" />
            <ColumnHeader label="Roles" Icon={ShieldCheck} tone="text-violet-700 dark:text-violet-300" />
            <ColumnHeader label="Two-step" Icon={ShieldAlert} tone="text-blue-700 dark:text-blue-300" />
            <ColumnHeader label="Last sign-in" Icon={Clock} tone="text-amber-700 dark:text-amber-300" />
            <ColumnHeader label="Status" Icon={CircleDot} tone="text-emerald-700 dark:text-emerald-300" />
            <ColumnHeader label="Actions" align="right" />
          </>}>
            {users.map((u) => (
              <tr key={u.superAdminId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                <td className="px-5 py-4">
                  <div className="flex items-center gap-3">
                    <span aria-hidden="true" className="grid h-10 w-10 shrink-0 place-items-center rounded-full bg-[#0B1F4D] text-sm font-extrabold text-white">{initials(u.fullName || u.email)}</span>
                    <div className="min-w-0">
                      <p className="flex flex-wrap items-center gap-2 font-bold text-[#0B1F4D] dark:text-white">{u.fullName || u.email}
                        {u.isMe && <span className="rounded-full bg-orange-500 px-2 py-0.5 text-[11px] font-bold text-white">You</span>}
                      </p>
                      <p className="mt-0.5 truncate text-sm text-slate-500 dark:text-slate-400">{u.email}</p>
                    </div>
                  </div>
                </td>
                <td className="px-5 py-4">
                  <div className="flex flex-wrap gap-1.5">{u.roles.length ? u.roles.map((c) => (
                    <span key={c} className={`inline-flex items-center gap-1 rounded-full px-2.5 py-1 text-xs font-bold ${c === "SUPER_ADMIN" ? "bg-amber-50 text-amber-800 dark:bg-amber-500/15 dark:text-amber-300" : "bg-violet-50 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300"}`}>
                      {c === "SUPER_ADMIN" && <ShieldCheck className="h-3.5 w-3.5" aria-hidden="true" />}{roleName(c)}
                    </span>
                  )) : <span className="rounded-full bg-rose-50 px-2.5 py-1 text-xs font-bold text-rose-700 dark:bg-rose-500/15 dark:text-rose-300">No role (no access)</span>}</div>
                </td>
                <td className="px-5 py-4">{u.mfaEnabled
                  ? <span className="inline-flex items-center gap-1.5 rounded-full bg-blue-50 px-2.5 py-1 text-xs font-bold text-blue-700 dark:bg-blue-500/15 dark:text-blue-300"><ShieldCheck className="h-3.5 w-3.5" aria-hidden="true" />On</span>
                  : <span className="inline-flex items-center gap-1.5 rounded-full bg-amber-50 px-2.5 py-1 text-xs font-bold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300"><ShieldAlert className="h-3.5 w-3.5" aria-hidden="true" />Not set up</span>}</td>
                <td className="whitespace-nowrap px-5 py-4 text-slate-700 dark:text-slate-300">{u.lastLoginAt ? formatDateTime(u.lastLoginAt) : <span className="text-slate-400">Never</span>}</td>
                <td className="px-5 py-4">{u.isActive
                  ? <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-bold text-emerald-700 ring-1 ring-emerald-200 dark:bg-emerald-500/15 dark:text-emerald-300 dark:ring-emerald-500/30"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" />Active</span>
                  : <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-600 ring-1 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" />Deactivated</span>}</td>
                <td className="px-5 py-4">
                  {canManage && <div className="flex justify-end gap-2">
                    <IconAction label={`Change roles of ${u.email}`} onClick={() => setDialog({ kind: "roles", user: u })} tone="text-blue-600 dark:text-blue-400"><UserCog className="h-4 w-4" /></IconAction>
                    {!u.isMe && <IconAction label={`${u.isActive ? "Deactivate" : "Activate"} ${u.email}`} onClick={() => setDialog({ kind: "active", user: u })} tone={u.isActive ? "text-rose-600 dark:text-rose-400" : "text-emerald-600 dark:text-emerald-400"}><Power className="h-4 w-4" /></IconAction>}
                  </div>}
                </td>
              </tr>
            ))}
          </ListTable>
        )}
      </section>
      {dialog && <UserDialog dialog={dialog} roles={state.roles.filter((r) => r.isActive)} onClose={() => setDialog(null)} onDone={() => { setDialog(null); load(); refreshAccess(); }} />}
    </ListPage>
  );
}

function UserDialog({ dialog, roles, onClose, onDone }) {
  const u = dialog.user;
  const [form, setForm] = useState({ email: "", fullName: "", roles: new Set(u?.roles ?? []), reason: "" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const toggleRole = (code) => setForm((f) => { const roles2 = new Set(f.roles); if (roles2.has(code)) roles2.delete(code); else roles2.add(code); return { ...f, roles: roles2 }; });

  const save = async () => {
    setBusy(true);
    setError("");
    try {
      if (dialog.kind === "create") {
        await platformRolesApi.createUser({ email: form.email, fullName: form.fullName, roles: [...form.roles] });
        toast.success(`Added. Ask ${form.email} to use “Forgot password” on the Super Admin sign-in page to set a password.`);
      } else if (dialog.kind === "roles") {
        await platformRolesApi.setUserRoles(u.superAdminId, [...form.roles], form.reason || null);
        toast.success("Roles updated. They apply within a minute.");
      } else {
        await platformRolesApi.setUserActive(u.superAdminId, !u.isActive);
        toast.success(u.isActive ? "User deactivated. Their access ends within a minute." : "User activated");
      }
      onDone();
    } catch (e) {
      setError(accessError(e, "The change could not be saved.").message);
    } finally {
      setBusy(false);
    }
  };

  const title = dialog.kind === "create" ? "Add Platform User" : dialog.kind === "roles" ? `Roles of ${u.email}` : `${u.isActive ? "Deactivate" : "Activate"} ${u.email}`;
  const HeadIcon = dialog.kind === "create" ? UserPlus : dialog.kind === "roles" ? UserCog : Power;
  const danger = dialog.kind === "active" && u.isActive;
  const needsRoles = dialog.kind !== "active" && form.roles.size === 0;
  return (
    <Modal open onClose={() => !busy && onClose()} trapFocus ariaLabelledBy="platform-user-title" bodyClassName="!px-5 !py-5 sm:!px-6"
      hero={
        <div className="flex shrink-0 items-center gap-3.5 bg-[#0B1F4D] px-5 py-4 text-white sm:px-6">
          <HeadIcon className="h-7 w-7 shrink-0" aria-hidden="true" />
          <h2 id="platform-user-title" className="min-w-0 flex-1 break-words text-lg font-bold leading-snug sm:text-xl">{title}</h2>
          <button type="button" onClick={() => !busy && onClose()} aria-label="Close" className="grid h-9 w-9 shrink-0 place-items-center rounded-full transition hover:bg-white/10">
            <X className="h-5 w-5" />
          </button>
        </div>
      }
      footer={<div className="flex flex-wrap justify-end gap-3">
        <button type="button" onClick={onClose} disabled={busy}
          className="inline-flex h-11 items-center gap-2 rounded-full border border-[#0B1F4D] bg-white px-5 text-sm font-bold text-[#0B1F4D] transition hover:bg-slate-50 disabled:opacity-60 dark:border-slate-500 dark:bg-slate-900 dark:text-white">
          <X className="h-4 w-4" aria-hidden="true" /> Cancel
        </button>
        <button type="button" onClick={save} disabled={busy || needsRoles}
          className={`inline-flex h-11 items-center gap-2 rounded-full px-5 text-sm font-bold text-white transition disabled:opacity-50 ${danger ? "bg-rose-600 hover:bg-rose-700" : "bg-[#0B1F4D] hover:bg-[#152c63]"}`}>
          {busy ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : dialog.kind === "create" ? <UserPlus className="h-4 w-4" aria-hidden="true" /> : <Check className="h-4 w-4" aria-hidden="true" />}
          {dialog.kind === "create" ? "Add User" : "Confirm"}
        </button>
      </div>}>
      {dialog.kind === "active" && (
        <p className="text-sm text-slate-600 dark:text-slate-300">
          {u.isActive
            ? "They can't sign in or use the portal; their sessions stop working within a minute. The last active Super Admin can't be deactivated."
            : "They can sign in again with their existing password and two-step verification."}
        </p>
      )}
      {dialog.kind !== "active" && (
        <div className="space-y-5">
          {dialog.kind === "create" && <>
            <IconField id="pu-email" label="Email" required icon={Mail}>
              <input id="pu-email" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} autoComplete="off" placeholder="Enter email address" className={iconInput} />
            </IconField>
            <IconField id="pu-name" label="Full Name" icon={UserRound}>
              <input id="pu-name" value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} autoComplete="off" placeholder="Enter full name" className={iconInput} />
            </IconField>
          </>}
          <fieldset>
            <legend className="mb-2 text-[15px] font-bold text-slate-900 dark:text-white">Roles <span className="text-red-500">*</span></legend>
            <div className="space-y-2.5">{roles.map((r) => {
              const on = form.roles.has(r.code);
              const look = ROLE_LOOK[r.code] ?? ROLE_LOOK.default;
              return (
                <label key={r.code} className={`flex cursor-pointer items-center gap-3.5 rounded-xl border px-4 py-3 transition ${on ? "border-[#1E3A8A] bg-blue-50/70 ring-1 ring-[#1E3A8A] dark:border-blue-400 dark:bg-blue-500/10 dark:ring-blue-400" : "border-slate-200 hover:border-slate-300 dark:border-slate-700"}`}>
                  <input type="checkbox" className="h-[18px] w-[18px] shrink-0 accent-[#1E3A8A]" checked={on} onChange={() => toggleRole(r.code)} />
                  <span className="min-w-0 flex-1">
                    <span className="block text-[15px] font-bold text-[#0B1F4D] dark:text-white">{r.name}</span>
                    {r.description && <span className="mt-0.5 block text-[13px] leading-snug text-slate-600 dark:text-slate-400">{r.description}</span>}
                  </span>
                  <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-full ${look.tone}`} aria-hidden="true"><look.Icon className="h-5 w-5" /></span>
                </label>
              );
            })}</div>
            {needsRoles && <p className="mt-2 text-xs text-slate-500">Choose at least one role.</p>}
          </fieldset>
          {dialog.kind === "roles" && (
            <label className="block">
              <span className="mb-1.5 block text-[15px] font-bold text-slate-900 dark:text-white">Reason</span>
              <input value={form.reason} maxLength={300} onChange={(e) => setForm({ ...form, reason: e.target.value })} placeholder="Why the roles are changing (optional)" className={`${iconInput} !pl-3.5`} />
            </label>
          )}
        </div>
      )}
      {error && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{error}</p>}
    </Modal>
  );
}

const iconInput = "h-12 w-full rounded-xl border border-slate-300 bg-white pl-11 pr-3.5 text-[15px] text-slate-900 outline-none transition placeholder:text-slate-400 hover:border-slate-400 focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-white";

const ROLE_LOOK = {
  PLATFORM_ADMIN: { Icon: Shield, tone: "bg-blue-100 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300" },
  PLATFORM_AUDITOR: { Icon: BarChart3, tone: "bg-violet-100 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300" },
  PLATFORM_FINANCE: { Icon: CreditCard, tone: "bg-emerald-100 text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300" },
  PLATFORM_SUPPORT: { Icon: Headphones, tone: "bg-orange-100 text-orange-600 dark:bg-orange-500/15 dark:text-orange-300" },
  SUPER_ADMIN: { Icon: Crown, tone: "bg-purple-100 text-purple-700 dark:bg-purple-500/15 dark:text-purple-300" },
  default: { Icon: ShieldCheck, tone: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300" },
};

/** Label + input with a leading icon. */
function IconField({ id, label: text, required, icon: Icon, children }) {
  return (
    <div>
      <label htmlFor={id} className="mb-1.5 block text-[15px] font-bold text-slate-900 dark:text-white">{text}{required && <span className="text-red-500"> *</span>}</label>
      <div className="relative">
        <Icon className="pointer-events-none absolute left-3.5 top-1/2 h-5 w-5 -translate-y-1/2 text-slate-500" aria-hidden="true" />
        {children}
      </div>
    </div>
  );
}
