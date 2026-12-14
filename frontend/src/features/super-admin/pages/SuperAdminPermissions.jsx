import { useCallback, useEffect, useMemo, useState } from "react";
import toast from "react-hot-toast";
import { KeyRound, Loader2, RefreshCw, RotateCcw, Save, ShieldCheck } from "lucide-react";
import { ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { HeaderButton, ListPage, ListPageHeader, ListTable } from "../components/ListPageKit";
import { accessError, platformRolesApi } from "@shared/services/accessApi";
import { refreshAccess, usePlatformPermissions } from "@shared/hooks/useAccess";

const MODULE_LABEL = { "platform-users": "Platform users" };
const ACTION_LABEL = { view: "View", create: "Create", edit: "Edit", approve: "Approve", reject: "Reject", suspend: "Suspend", activate: "Activate", archive: "Archive",
  export: "Export", manage: "Manage", verify: "Verify", email: "Email", publish: "Publish", monitor: "Monitor", reply: "Reply", assign: "Assign", resolve: "Resolve" };
// Column colours, in role order; Super Admin is always navy.
const ROLE_TONES = ["text-violet-700 dark:text-violet-300", "text-blue-700 dark:text-blue-300", "text-amber-700 dark:text-amber-300", "text-emerald-700 dark:text-emerald-300", "text-sky-700 dark:text-sky-300", "text-rose-700 dark:text-rose-300"];

/** Roles × permissions matrix. You can only grant or remove permissions you hold yourself. */
export default function SuperAdminPermissions() {
  const [state, setState] = useState({ loading: true, error: "", roles: [], permissions: [] });
  const [draft, setDraft] = useState({});
  const [busy, setBusy] = useState("");
  const me = usePlatformPermissions("super-admin");
  const canManage = me.can("roles.manage");

  const load = useCallback(() => Promise.all([platformRolesApi.roles(), platformRolesApi.permissions()]).then(([roles, permissions]) => {
    setState({ loading: false, error: "", roles, permissions });
    setDraft(Object.fromEntries(roles.map((r) => [r.roleId, new Set(r.permissions)])));
  }, (e) => setState({ loading: false, error: accessError(e, "Permissions could not be loaded.").message, roles: [], permissions: [] })), []);

  useEffect(() => {
    // Load once.
    load();
  }, [load]);

  const modules = useMemo(() => {
    const map = new Map();
    state.permissions.forEach((p) => { if (!map.has(p.module)) map.set(p.module, []); map.get(p.module).push(p); });
    return [...map.entries()];
  }, [state.permissions]);

  const dirty = (role) => {
    const d = draft[role.roleId];
    return d && (d.size !== role.permissions.length || role.permissions.some((p) => !d.has(p)));
  };
  const toggle = (roleId, code) => setDraft((all) => { const next = new Set(all[roleId]); if (next.has(code)) next.delete(code); else next.add(code); return { ...all, [roleId]: next }; });

  const save = async (role) => {
    setBusy(String(role.roleId));
    try {
      await platformRolesApi.setRolePermissions(role.roleId, [...draft[role.roleId]]);
      toast.success(`${role.name} permissions saved. They apply within a minute, including to signed-in users.`);
      await load();
      refreshAccess();
    } catch (e) {
      toast.error(accessError(e, "The permissions could not be saved.").message);
    } finally {
      setBusy("");
    }
  };

  const roles = state.roles;
  const total = state.permissions.length;
  const changed = roles.filter(dirty).length;
  return (
    <ListPage>
      <ListPageHeader title="Platform Permissions" subtitle="What each platform role can do. Super Admin always has everything."
        actions={<HeaderButton onClick={load}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</HeaderButton>} />
      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 px-5 py-4 dark:border-slate-800">
          <div className="flex items-start gap-3">
            <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-violet-50 text-violet-600 dark:bg-violet-500/15 dark:text-violet-300"><KeyRound className="h-5 w-5" aria-hidden="true" /></span>
            <div>
              <h2 className="text-lg font-bold text-[#0B1F4D] dark:text-white">Permission matrix</h2>
              <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-400">Tick what each role may do, then save that role. You can only grant permissions you hold yourself.</p>
            </div>
          </div>
          {changed > 0 && <span className="rounded-full bg-orange-50 px-3 py-1 text-sm font-bold text-orange-700 dark:bg-orange-500/15 dark:text-orange-300">{changed} role{changed === 1 ? "" : "s"} with unsaved changes</span>}
        </div>
        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading ? <LoadingPanel /> : (
          <ListTable minWidth={Math.max(900, 320 + roles.length * 170)} head={<>
            <th scope="col" className="whitespace-nowrap px-5 py-4 text-left text-sm font-bold uppercase tracking-wide text-[#0B1F4D] dark:text-white">
              <span className="flex items-center gap-2"><KeyRound className="h-4 w-4" aria-hidden="true" />Permission</span>
            </th>
            {roles.map((r, i) => {
              const tone = r.editable ? ROLE_TONES[i % ROLE_TONES.length] : "text-[#0B1F4D] dark:text-white";
              return (
                <th key={r.roleId} scope="col" className={`px-4 py-4 text-center text-sm font-bold uppercase tracking-wide ${tone}`}>
                  <span className="flex items-center justify-center gap-1.5 whitespace-nowrap">{!r.editable && <ShieldCheck className="h-4 w-4 text-amber-500" aria-hidden="true" />}{r.name}</span>
                  <span className="mt-1 block text-xs font-semibold normal-case tracking-normal text-slate-500">{draft[r.roleId]?.size ?? 0} of {total}{!r.isActive && " · inactive"}</span>
                </th>
              );
            })}
          </>}>
            {modules.map(([module, list]) => [
              <tr key={module}>
                <td colSpan={roles.length + 1} className="bg-slate-50 px-5 py-2 dark:bg-slate-800/40">
                  <span className="text-xs font-extrabold uppercase tracking-wide text-[#0B1F4D] dark:text-white">{MODULE_LABEL[module] ?? module.charAt(0).toUpperCase() + module.slice(1)}</span>
                </td>
              </tr>,
              ...list.map((p) => (
                <tr key={p.code} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                  <td className="px-5 py-2.5">
                    <span className="font-semibold text-slate-800 dark:text-slate-100">{ACTION_LABEL[p.action] ?? p.action.charAt(0).toUpperCase() + p.action.slice(1)}</span>
                    <span className="ml-2 rounded-md bg-slate-100 px-1.5 py-0.5 font-mono text-xs text-slate-600 dark:bg-slate-800 dark:text-slate-400">{p.code}</span>
                  </td>
                  {roles.map((r) => {
                    const locked = !r.editable || !canManage || !me.can(p.code);
                    const was = r.permissions.includes(p.code);
                    const now = draft[r.roleId]?.has(p.code) ?? false;
                    return (
                      <td key={r.roleId} className={`px-4 py-2.5 text-center ${was !== now ? "bg-orange-50 dark:bg-orange-500/10" : ""}`}>
                        <input type="checkbox" className="h-4 w-4 cursor-pointer accent-orange-500 disabled:cursor-not-allowed" checked={now} disabled={locked} onChange={() => toggle(r.roleId, p.code)}
                          aria-label={`${r.name}: ${p.code}`} title={!r.editable ? "Super Admin always has every permission" : !me.can(p.code) ? "You can't grant a permission you don't have" : undefined} />
                      </td>
                    );
                  })}
                </tr>
              )),
            ])}
            {canManage && (
              <tr className="bg-slate-50/70 dark:bg-slate-800/30">
                <td className="px-5 py-4 text-sm font-semibold text-slate-600 dark:text-slate-300">Save each role separately.</td>
                {roles.map((r) => (
                  <td key={r.roleId} className="px-4 py-4 text-center">
                    {r.editable ? <div className="flex justify-center gap-2">
                      <button type="button" disabled={!dirty(r) || Boolean(busy)} onClick={() => setDraft((all) => ({ ...all, [r.roleId]: new Set(r.permissions) }))} title="Reset" aria-label={`Reset ${r.name}`}
                        className="grid h-9 w-9 place-items-center rounded-full border border-slate-300 bg-white text-slate-600 hover:border-slate-400 disabled:opacity-40 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300"><RotateCcw className="h-4 w-4" /></button>
                      <button type="button" disabled={!dirty(r) || Boolean(busy)} onClick={() => save(r)} aria-label={`Save ${r.name}`}
                        className="inline-flex h-9 items-center gap-1.5 rounded-full bg-orange-500 px-3.5 text-sm font-bold text-white hover:bg-orange-600 disabled:opacity-40">{busy === String(r.roleId) ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" />} Save</button>
                    </div> : <span className="text-xs font-semibold text-slate-500">Always everything</span>}
                  </td>
                ))}
              </tr>
            )}
          </ListTable>
        )}
      </section>
    </ListPage>
  );
}
