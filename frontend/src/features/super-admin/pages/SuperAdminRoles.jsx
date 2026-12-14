import { useCallback, useEffect, useState } from "react";
import { Link } from "react-router-dom";
import toast from "react-hot-toast";
import { Check, CircleDot, FileText, KeyRound, Loader2, Pencil, Plus, Power, RefreshCw, Save, ShieldCheck, ShieldPlus, UserRound, Users, X } from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import { ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ColumnHeader, HeaderButton, IconAction, ListPage, ListPageHeader, ListTable } from "../components/ListPageKit";
import { accessError, platformRolesApi } from "@shared/services/accessApi";
import { refreshAccess, usePlatformPermissions } from "@shared/hooks/useAccess";

const iconInput = "w-full rounded-xl border border-slate-300 bg-white pl-11 pr-3.5 text-[15px] text-slate-900 outline-none transition placeholder:text-slate-400 hover:border-slate-400 focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-white";
const fieldLabel = "mb-1.5 block text-[15px] font-bold text-slate-900 dark:text-white";

/** Platform (Kini EduHub staff) roles. Permissions per role are edited in the permission matrix. */
export default function SuperAdminRoles() {
  const [state, setState] = useState({ loading: true, error: "", roles: [] });
  const [editor, setEditor] = useState(null);
  const perms = usePlatformPermissions("super-admin");
  const canManage = perms.can("roles.manage");

  const load = useCallback(() => platformRolesApi.roles().then(
    (roles) => setState({ loading: false, error: "", roles }),
    (e) => setState({ loading: false, error: accessError(e, "Roles could not be loaded.").message, roles: [] })), []);

  useEffect(() => {
    // Load once.
    load();
  }, [load]);

  const roles = state.roles;
  return (
    <ListPage>
      <ListPageHeader title="Platform Roles" subtitle="Roles for Kini EduHub staff. Organization roles (admin, HR, mentors, students) are managed by each institute."
        actions={<>
          <HeaderButton onClick={load}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</HeaderButton>
          {canManage && <HeaderButton primary onClick={() => setEditor({ mode: "create" })}><Plus className="h-4 w-4" aria-hidden="true" /> Create role</HeaderButton>}
        </>} />

      {!state.loading && !state.error && (
        <div className="grid grid-cols-2 gap-3 md:grid-cols-3">
          <KPI label="Roles" value={roles.length} icon={ShieldCheck} accent="navy" />
          <KPI label="Active roles" value={roles.filter((r) => r.isActive).length} icon={CircleDot} accent="green" />
          <KPI label="Custom roles" value={roles.filter((r) => !r.isSystem).length} description="Created by your team" icon={ShieldPlus} accent="purple" />
        </div>
      )}

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading ? <LoadingPanel /> : (
          <ListTable minWidth={980} head={<>
            <ColumnHeader label="Role" Icon={ShieldCheck} tone="text-[#0B1F4D] dark:text-white" />
            <ColumnHeader label="Description" Icon={FileText} tone="text-violet-700 dark:text-violet-300" />
            <ColumnHeader label="Users" Icon={Users} tone="text-blue-700 dark:text-blue-300" align="right" />
            <ColumnHeader label="Permissions" Icon={KeyRound} tone="text-orange-700 dark:text-orange-300" align="right" />
            <ColumnHeader label="Status" Icon={CircleDot} tone="text-emerald-700 dark:text-emerald-300" />
            <ColumnHeader label="Actions" align="right" />
          </>}>
            {roles.map((r) => (
              <tr key={r.roleId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                <td className="px-5 py-4">
                  <p className="flex items-center gap-2 font-bold text-[#0B1F4D] dark:text-white">{r.code === "SUPER_ADMIN" && <ShieldCheck className="h-4 w-4 text-amber-500" aria-hidden="true" />}{r.name}</p>
                  <p className="mt-0.5 flex flex-wrap items-center gap-1.5 font-mono text-xs text-slate-500">{r.code}
                    {r.isSystem && <span className="rounded-full bg-slate-100 px-1.5 py-0.5 font-sans text-[11px] font-bold text-slate-600 dark:bg-slate-800 dark:text-slate-300">Built-in</span>}
                  </p>
                </td>
                <td className="max-w-[420px] px-5 py-4 text-slate-700 dark:text-slate-300">{r.description || "—"}</td>
                <td className="px-5 py-4 text-right">
                  <span className="inline-block min-w-9 rounded-full bg-blue-50 px-2.5 py-1 text-center text-sm font-bold tabular-nums text-blue-700 dark:bg-blue-500/15 dark:text-blue-300">{r.users}</span>
                </td>
                <td className="px-5 py-4 text-right">
                  <Link to="/super-admin/permissions" className="inline-flex items-center gap-1 rounded-full bg-orange-50 px-2.5 py-1 text-sm font-bold tabular-nums text-orange-700 hover:bg-orange-100 dark:bg-orange-500/15 dark:text-orange-300" title="Open the permission matrix">
                    <KeyRound className="h-3.5 w-3.5" aria-hidden="true" />{r.permissions.length}
                  </Link>
                </td>
                <td className="px-5 py-4">{r.isActive
                  ? <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-bold text-emerald-700 ring-1 ring-emerald-200 dark:bg-emerald-500/15 dark:text-emerald-300 dark:ring-emerald-500/30"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" />Active</span>
                  : <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-600 ring-1 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700"><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" />Inactive</span>}</td>
                <td className="px-5 py-4">
                  {canManage && r.editable ? <div className="flex justify-end gap-2">
                    <IconAction label={`Edit ${r.name}`} onClick={() => setEditor({ mode: "edit", role: r })} tone="text-blue-600 dark:text-blue-400"><Pencil className="h-4 w-4" /></IconAction>
                    <IconAction label={`${r.isActive ? "Deactivate" : "Activate"} ${r.name}`} onClick={() => setEditor({ mode: "toggle", role: r })} tone={r.isActive ? "text-rose-600 dark:text-rose-400" : "text-emerald-600 dark:text-emerald-400"}><Power className="h-4 w-4" /></IconAction>
                  </div> : !r.editable && <p className="text-right text-xs font-semibold text-slate-500">Locked</p>}
                </td>
              </tr>
            ))}
          </ListTable>
        )}
      </section>
      {editor && <RoleEditor editor={editor} onClose={() => setEditor(null)} onDone={() => { setEditor(null); load(); refreshAccess(); }} />}
    </ListPage>
  );
}

function RoleEditor({ editor, onClose, onDone }) {
  const r = editor.role;
  const toggle = editor.mode === "toggle";
  const [form, setForm] = useState({ name: r?.name ?? "", description: r?.description ?? "", isActive: toggle ? !r.isActive : r?.isActive ?? true });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const save = async () => {
    setBusy(true);
    setError("");
    try {
      if (editor.mode === "create") await platformRolesApi.createRole({ ...form, permissions: [] });
      else await platformRolesApi.updateRole(r.roleId, form);
      toast.success(editor.mode === "create" ? "Role created. Give it permissions in the permission matrix." : toggle ? `Role ${form.isActive ? "activated" : "deactivated"}` : "Role saved");
      onDone();
    } catch (e) {
      setError(accessError(e, "The role could not be saved.").message);
    } finally {
      setBusy(false);
    }
  };
  const title = toggle ? `${form.isActive ? "Activate" : "Deactivate"} ${r.name}` : editor.mode === "create" ? "Create Role" : `Edit ${r.name}`;
  const HeadIcon = toggle ? Power : editor.mode === "create" ? ShieldPlus : Pencil;
  const danger = toggle && !form.isActive;
  return (
    <Modal open onClose={() => !busy && onClose()} trapFocus ariaLabelledBy="role-editor-title" bodyClassName="!px-5 !py-5 sm:!px-6"
      hero={
        <div className="flex shrink-0 items-center gap-3.5 bg-[#0B1F4D] px-5 py-4 text-white sm:px-6">
          <HeadIcon className="h-7 w-7 shrink-0" aria-hidden="true" />
          <h2 id="role-editor-title" className="min-w-0 flex-1 break-words text-lg font-bold leading-snug sm:text-xl">{title}</h2>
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
        <button type="button" onClick={save} disabled={busy || (!toggle && !form.name.trim())}
          className={`inline-flex h-11 items-center gap-2 rounded-full px-6 text-sm font-bold text-white transition disabled:opacity-50 ${danger ? "bg-rose-600 hover:bg-rose-700" : "bg-[#0B1F4D] hover:bg-[#152c63]"}`}>
          {busy ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : toggle ? <Check className="h-4 w-4" aria-hidden="true" /> : <Save className="h-4 w-4" aria-hidden="true" />}
          {toggle ? "Confirm" : "Save"}
        </button>
      </div>}>
      {toggle && (
        <p className="text-sm text-slate-600 dark:text-slate-300">
          {form.isActive
            ? `${r.name} becomes available again for platform users.`
            : `People with only this role lose its permissions within a minute (${r.users} user${r.users === 1 ? "" : "s"}).`}
        </p>
      )}
      {!toggle && <div className="space-y-5">
        <div>
          <label htmlFor="role-name" className={fieldLabel}>Name <span className="text-red-500">*</span></label>
          <div className="relative">
            <UserRound className="pointer-events-none absolute left-3.5 top-1/2 h-5 w-5 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input id="role-name" value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="Enter role name" autoComplete="off" className={`${iconInput} h-12`} />
          </div>
        </div>
        <div>
          <label htmlFor="role-description" className={fieldLabel}>Description</label>
          <div className="relative">
            <Pencil className="pointer-events-none absolute left-3.5 top-3.5 h-5 w-5 text-slate-500" aria-hidden="true" />
            <textarea id="role-description" rows={3} maxLength={500} value={form.description} onChange={(e) => setForm({ ...form, description: e.target.value })}
              placeholder="Enter role description…" className={`${iconInput} resize-y py-3 pb-7`} />
            <span className="pointer-events-none absolute bottom-2 right-3 text-xs tabular-nums text-slate-400">{form.description.length} / 500</span>
          </div>
        </div>
        {editor.mode === "create" && <p className="text-[13px] text-slate-500 dark:text-slate-400">A new role starts with no permissions. Give it permissions in the permission matrix after saving.</p>}
      </div>}
      {error && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{error}</p>}
    </Modal>
  );
}
