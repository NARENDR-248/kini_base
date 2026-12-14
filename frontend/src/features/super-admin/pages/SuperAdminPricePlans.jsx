import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import {
  Archive, BadgeIndianRupee, Briefcase, CalendarRange, Copy, Eye, GitBranch, GraduationCap, HardDrive, Layers, ListChecks, Loader2, Pencil, Plus,
  Power, PowerOff, RefreshCw, Sparkles, UserCheck, Users, Wand2, BadgePercent, BookOpen, Boxes, CheckCircle2, Clock,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel, StatusPill } from "@shared/components/billing/BillingUi";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListTable, ListTabs, Panel } from "../components/ListPageKit";
import PlanEditorDialog from "../components/PlanEditorDialog";
import { billingError, plansApi } from "@shared/services/subscriptionBillingApi";
import { limitText, money, PLAN_STATUS, storageText } from "@shared/utils/billingFormat";

const EMPTY_PLAN = {
  name: "", code: "", description: "", monthlyPrice: "", annualPrice: "", currency: "INR", trialDays: 14, graceDays: 7,
  maxStudents: "", maxMentors: "", maxEmployees: "", maxBranches: "", maxCourses: "", maxBatches: "", maxStorageMb: "",
  discountPercent: 0, features: "", status: "Active", sortOrder: 0,
};

const LIMITS = [
  ["maxStudents", "Max students"], ["maxMentors", "Max mentors"], ["maxEmployees", "Max employees"], ["maxBranches", "Max branches"],
  ["maxCourses", "Max courses"], ["maxBatches", "Max batches"], ["maxStorageMb", "Max storage (MB)"],
];

const toForm = (p) => ({
  ...EMPTY_PLAN, ...p,
  ...Object.fromEntries(LIMITS.map(([k]) => [k, p[k] ?? ""])),
  description: p.description ?? "", features: (p.features ?? []).join("\n"), status: p.status === "Archived" ? "Inactive" : p.status,
});

const toPayload = (f) => ({
  name: f.name.trim(), code: f.code.trim().toUpperCase(), description: f.description.trim() || null,
  monthlyPrice: Number(f.monthlyPrice || 0), annualPrice: Number(f.annualPrice || 0), currency: f.currency || "INR",
  trialDays: Number(f.trialDays || 0), graceDays: Number(f.graceDays || 0), discountPercent: Number(f.discountPercent || 0),
  ...Object.fromEntries(LIMITS.map(([k]) => [k, f[k] === "" || f[k] === null ? null : Number(f[k])])),
  features: String(f.features || "").split("\n").map((s) => s.trim()).filter(Boolean),
  status: f.status, sortOrder: Number(f.sortOrder || 0),
});

const validate = (f) => {
  const e = {};
  if (f.name.trim().length < 2) e.name = "Enter a plan name.";
  if (!/^[A-Za-z0-9][A-Za-z0-9_-]{1,29}$/.test(f.code.trim())) e.code = "Use 2–30 letters, numbers, dashes or underscores.";
  for (const k of ["monthlyPrice", "annualPrice"]) {
    const v = Number(f[k]);
    if (f[k] === "" || Number.isNaN(v) || v < 0) e[k] = "Enter a price of 0 or more.";
    else if (Math.round(v * 100) !== v * 100) e[k] = "Use at most 2 decimal places.";
  }
  if (Number(f.discountPercent) < 0 || Number(f.discountPercent) > 100) e.discountPercent = "0–100%.";
  if (Number(f.trialDays) < 0 || Number(f.trialDays) > 90) e.trialDays = "0–90 days.";
  if (Number(f.graceDays) < 0 || Number(f.graceDays) > 60) e.graceDays = "0–60 days.";
  for (const [k] of LIMITS) if (f[k] !== "" && (Number.isNaN(Number(f[k])) || Number(f[k]) < 0)) e[k] = "Positive number or empty.";
  return e;
};

const outlineBtn = "rounded-2xl border border-slate-300 bg-white px-4 py-2.5 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-white";
const primaryBtn = "inline-flex items-center gap-2 rounded-2xl bg-orange-500 px-4 py-2.5 text-sm font-bold text-white hover:bg-orange-600 disabled:opacity-60";

export default function SuperAdminPricePlans() {
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [showArchived, setShowArchived] = useState(false);
  const [suggested, setSuggested] = useState([]);
  const [editor, setEditor] = useState(null); // { mode: create|edit|view, plan? }
  const [form, setForm] = useState(EMPTY_PLAN);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const [formError, setFormError] = useState("");
  const [confirm, setConfirm] = useState(null); // { kind, plan }
  const [tab, setTab] = useState(""); // plan status filter, applied to the loaded list

  const load = useCallback(async () => {
    await Promise.all([plansApi.list(showArchived), plansApi.suggested()]).then(([data, sugg]) => {
      setState({ loading: false, error: "", data });
      setSuggested(Array.isArray(sugg) ? sugg : []);
    }, (e) => setState((s) => ({ ...s, loading: false, error: billingError(e, "Plans could not be loaded.").message })));
  }, [showArchived]);

  useEffect(() => {
    // Load plans when the archived filter changes.
    load();
  }, [load]);

  const open = (mode, plan) => {
    setEditor({ mode, plan });
    setForm(plan ? toForm(plan) : EMPTY_PLAN);
    setErrors({});
    setFormError("");
  };

  const save = async () => {
    const found = validate(form);
    setErrors(found);
    if (Object.keys(found).length || busy) return;
    setBusy(true);
    setFormError("");
    try {
      if (editor.mode === "edit") await plansApi.update(editor.plan.planId, toPayload(form));
      else await plansApi.create(toPayload(form));
      toast.success(editor.mode === "edit" ? "Plan updated. Existing subscriptions and invoices keep their original price." : "Plan created");
      setEditor(null);
      load();
    } catch (e) {
      const { message, fieldErrors } = billingError(e, "The plan could not be saved.");
      setErrors(fieldErrors);
      setFormError(message);
    } finally {
      setBusy(false);
    }
  };

  const addSuggested = async () => {
    setBusy(true);
    try {
      for (const plan of suggested) await plansApi.create(plan);
      toast.success(`${suggested.length} suggested plan${suggested.length === 1 ? "" : "s"} added`);
      load();
    } catch (e) {
      toast.error(billingError(e, "The suggested plans could not be added.").message);
    } finally {
      setBusy(false);
    }
  };

  const runAction = async () => {
    const { kind, plan } = confirm;
    setBusy(true);
    try {
      await { activate: plansApi.activate, deactivate: plansApi.deactivate, archive: plansApi.archive, duplicate: plansApi.duplicate }[kind](plan.planId);
      toast.success({ activate: "Plan activated", deactivate: "Plan deactivated", archive: "Plan archived", duplicate: "Copy created (inactive)" }[kind]);
      setConfirm(null);
      load();
    } catch (e) {
      toast.error(billingError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const d = state.data;
  const all = d?.data ?? [];
  const plans = tab ? all.filter((p) => p.status === tab) : all;
  const countOf = (st) => all.filter((p) => p.status === st).length;
  const tabs = [
    { value: "", label: "All", count: all.length },
    { value: "Active", label: "Active", count: countOf("Active") },
    { value: "Inactive", label: "Inactive", count: countOf("Inactive") },
    { value: "Archived", label: "Archived", count: showArchived ? countOf("Archived") : undefined },
  ];
  // Archived plans are only fetched when asked for.
  const showTab = (v) => { setTab(v); if (v === "Archived") setShowArchived(true); };

  return (
    <ListPage>
      <ListPageHeader title="Subscription Plans" subtitle="What institutes can buy. Price changes apply to new purchases only."
        actions={<>
          <HeaderButton onClick={load} disabled={state.loading}><RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh</HeaderButton>
          <HeaderButton primary onClick={() => open("create")}><Plus className="h-4 w-4" aria-hidden="true" /> Create plan</HeaderButton>
        </>} />

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-5">
        <KPI label="Total plans" value={d?.totalPlans ?? 0} icon={Layers} accent="blue" loading={state.loading && !d} onClick={() => showTab("")} />
        <KPI label="Active plans" value={d?.activePlans ?? 0} icon={Power} accent="green" loading={state.loading && !d} onClick={() => showTab("Active")} />
        <KPI label="Inactive plans" value={d?.inactivePlans ?? 0} icon={PowerOff} accent="navy" loading={state.loading && !d} onClick={() => showTab("Inactive")} />
        <KPI label="Organizations on paid plans" value={d?.organizationsOnPaidPlans ?? 0} icon={Users} accent="orange" loading={state.loading && !d} />
        <KPI label="Organizations on trial" value={d?.organizationsOnTrial ?? 0} icon={Sparkles} accent="purple" loading={state.loading && !d} />
      </div>

      {suggested.length > 0 && !state.loading && (
        <Panel title="Suggested starting plans" Icon={Wand2} tone="violet"
          description="Proposed defaults. Nothing is created or assigned until you add them, and every price and limit stays editable."
          action={<button type="button" onClick={addSuggested} disabled={busy} className={primaryBtn}>{busy ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Plus className="h-4 w-4" aria-hidden="true" />}Add {suggested.length} suggested plan{suggested.length === 1 ? "" : "s"}</button>}>
          <div className="grid gap-3 md:grid-cols-3">
            {suggested.map((p) => (
              <div key={p.code} className="rounded-xl border border-slate-200 p-4 dark:border-slate-700">
                <p className="font-bold text-[#0B1F4D] dark:text-white">{p.name} <span className="ml-1 font-mono text-xs font-normal text-slate-500">{p.code}</span></p>
                <p className="mt-1 text-2xl font-extrabold text-[#0B1F4D] dark:text-white">{money(p.monthlyPrice)}<span className="text-sm font-semibold text-slate-500"> / month</span></p>
                <p className="mt-1 text-xs text-slate-500">{limitText(p.maxStudents)} students · {limitText(p.maxMentors)} mentors · {limitText(p.maxBranches)} branches</p>
              </div>
            ))}
          </div>
        </Panel>
      )}

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Plan status" tabs={tabs} value={tab} onChange={showTab} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 px-5 py-3 dark:border-slate-800">
          <p className="text-sm font-semibold text-slate-700 dark:text-slate-300">{plans.length} plan{plans.length === 1 ? "" : "s"}</p>
          <label className="inline-flex cursor-pointer items-center gap-2 rounded-full border border-slate-200 px-3 py-1.5 text-sm font-semibold text-slate-700 dark:border-slate-700 dark:text-slate-300">
            <input type="checkbox" className="accent-orange-500" checked={showArchived} onChange={(e) => { setShowArchived(e.target.checked); if (!e.target.checked && tab === "Archived") setTab(""); }} /> Show archived
          </label>
        </div>
        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading && !d ? <LoadingPanel text="Loading plans…" /> : !plans.length ? (
          <EmptyPanel title={all.length ? "No plans with this status" : "No plans yet"} text={all.length ? undefined : "Create a plan, or add the suggested starting plans above."} />
        ) : (
          <div className={state.loading ? "opacity-60" : ""} aria-busy={state.loading}>
            <ListTable minWidth={1360} head={<>
              <ColumnHeader label="Plan" Icon={Layers} tone="text-[#0B1F4D] dark:text-white" />
              <ColumnHeader label="Monthly" Icon={BadgeIndianRupee} tone="text-emerald-700 dark:text-emerald-300" align="right" />
              <ColumnHeader label="Annual" Icon={CalendarRange} tone="text-teal-700 dark:text-teal-300" align="right" />
              <ColumnHeader label="Students" Icon={GraduationCap} tone="text-blue-700 dark:text-blue-300" />
              <ColumnHeader label="Mentors" Icon={UserCheck} tone="text-violet-700 dark:text-violet-300" />
              <ColumnHeader label="Employees" Icon={Briefcase} tone="text-sky-700 dark:text-sky-300" />
              <ColumnHeader label="Branches" Icon={GitBranch} tone="text-amber-700 dark:text-amber-300" />
              <ColumnHeader label="Storage" Icon={HardDrive} tone="text-slate-700 dark:text-slate-200" />
              <ColumnHeader label="Subscribers" Icon={Users} tone="text-orange-700 dark:text-orange-300" align="right" />
              <ColumnHeader label="Status" Icon={ListChecks} tone="text-slate-700 dark:text-slate-200" />
              <ColumnHeader label="Actions" align="right" />
            </>}>
              {plans.map((p) => (
                <tr key={p.planId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
                  <td className="px-5 py-4">
                    <button type="button" onClick={() => open("view", p)} className="text-left font-bold text-[#0B1F4D] hover:text-orange-600 dark:text-white">{p.name}</button>
                    <p className="mt-0.5 font-mono text-xs text-slate-500">{p.code}
                      {p.discountPercent > 0 && <span className="ml-1.5 rounded-full bg-emerald-50 px-1.5 py-0.5 font-sans text-[11px] font-bold text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">{p.discountPercent}% off</span>}
                    </p>
                  </td>
                  <td className="px-5 py-4 text-right font-bold tabular-nums text-[#0B1F4D] dark:text-white">{money(p.monthlyPrice, p.currency)}</td>
                  <td className="px-5 py-4 text-right tabular-nums text-slate-700 dark:text-slate-300">{money(p.annualPrice > 0 ? p.annualPrice : p.monthlyPrice * 12, p.currency)}</td>
                  <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{limitText(p.maxStudents)}</td>
                  <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{limitText(p.maxMentors)}</td>
                  <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{limitText(p.maxEmployees)}</td>
                  <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{limitText(p.maxBranches)}</td>
                  <td className="px-5 py-4 text-slate-700 dark:text-slate-300">{storageText(p.maxStorageMb)}</td>
                  <td className="px-5 py-4 text-right">
                    <span className={`inline-block min-w-9 rounded-full px-2.5 py-1 text-center text-sm font-bold tabular-nums ${p.activeSubscribers > 0 ? "bg-orange-50 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>{p.activeSubscribers}</span>
                  </td>
                  <td className="px-5 py-4"><StatusPill value={p.status} map={PLAN_STATUS} /></td>
                  <td className="px-5 py-4">
                    <div className="flex justify-end gap-2">
                      <IconButton title="View" onClick={() => open("view", p)} icon={Eye} />
                      {p.status !== "Archived" && <IconButton title="Edit" onClick={() => open("edit", p)} icon={Pencil} tone="text-blue-600 dark:text-blue-400" />}
                      {p.status === "Inactive" && <IconButton title="Activate" onClick={() => setConfirm({ kind: "activate", plan: p })} icon={Power} tone="text-emerald-600 dark:text-emerald-400" />}
                      {p.status === "Active" && <IconButton title="Deactivate" onClick={() => setConfirm({ kind: "deactivate", plan: p })} icon={PowerOff} tone="text-amber-600 dark:text-amber-400" />}
                      <IconButton title="Duplicate" onClick={() => setConfirm({ kind: "duplicate", plan: p })} icon={Copy} />
                      {p.status !== "Archived" && <IconButton title="Archive" onClick={() => setConfirm({ kind: "archive", plan: p })} icon={Archive} tone="text-rose-600 dark:text-rose-400" />}
                    </div>
                  </td>
                </tr>
              ))}
            </ListTable>
          </div>
        )}
      </section>

      {/* View: compact read-only dialog (≤ 900px). Create / edit: the two-panel PlanEditorDialog. */}
      <Modal open={editor?.mode === "view"} onClose={() => setEditor(null)} compact size="lg" title={editor?.plan?.name}
        footer={editor?.mode === "view" && (
          <div className="flex justify-end gap-2">
            {editor.plan.status !== "Archived" && <button type="button" onClick={() => open("edit", editor.plan)} className={outlineBtn}><span className="inline-flex items-center gap-2"><Pencil className="h-4 w-4" aria-hidden="true" />Edit plan</span></button>}
            <button type="button" onClick={() => setEditor(null)} className={primaryBtn}>Close</button>
          </div>
        )}>
        {editor?.mode === "view" && <PlanView plan={editor.plan} />}
      </Modal>

      <PlanEditorDialog open={editor?.mode === "create" || editor?.mode === "edit"} mode={editor?.mode} planName={editor?.plan?.name}
        value={form} onChange={setForm} errors={errors} formError={formError} busy={busy}
        onCancel={() => !busy && setEditor(null)} onSave={save} />

      <Modal open={Boolean(confirm)} onClose={() => !busy && setConfirm(null)}
        title={confirm ? { activate: "Activate plan", deactivate: "Deactivate plan", archive: "Archive plan", duplicate: "Duplicate plan" }[confirm.kind] : ""}
        description={confirm ? {
          activate: `${confirm.plan.name} can be bought again.`,
          deactivate: `${confirm.plan.name} is hidden from new purchases. Current subscribers keep it.`,
          archive: `${confirm.plan.name} is retired for good (it can't be edited or re-activated). Current subscribers keep it; it is never deleted.`,
          duplicate: `Creates an inactive copy of ${confirm.plan.name} you can edit.`,
        }[confirm.kind] : ""}
        footer={
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => setConfirm(null)} disabled={busy} className={outlineBtn}>Cancel</button>
            <button type="button" onClick={runAction} disabled={busy} className={`inline-flex items-center gap-2 rounded-2xl px-4 py-2.5 text-sm font-bold text-white disabled:opacity-60 ${confirm?.kind === "archive" ? "bg-rose-600 hover:bg-rose-700" : "bg-orange-500 hover:bg-orange-600"}`}>{busy && <Loader2 className="h-4 w-4 animate-spin" />}Confirm</button>
          </div>
        } />
    </ListPage>
  );
}

const VIEW_LIMITS = [
  ["maxStudents", "Students", GraduationCap, "text-blue-600 bg-blue-50 dark:bg-blue-500/15 dark:text-blue-300"],
  ["maxMentors", "Mentors", UserCheck, "text-violet-600 bg-violet-50 dark:bg-violet-500/15 dark:text-violet-300"],
  ["maxEmployees", "Employees", Briefcase, "text-sky-600 bg-sky-50 dark:bg-sky-500/15 dark:text-sky-300"],
  ["maxBranches", "Branches", GitBranch, "text-amber-600 bg-amber-50 dark:bg-amber-500/15 dark:text-amber-300"],
  ["maxCourses", "Courses", BookOpen, "text-emerald-600 bg-emerald-50 dark:bg-emerald-500/15 dark:text-emerald-300"],
  ["maxBatches", "Batches", Boxes, "text-rose-600 bg-rose-50 dark:bg-rose-500/15 dark:text-rose-300"],
];

function ViewHeading({ children }) {
  return <h3 className="mb-3 flex items-center gap-2 text-sm font-extrabold text-[#0B1F4D] dark:text-white"><span aria-hidden="true" className="h-4 w-1 rounded-full bg-orange-500" />{children}</h3>;
}

/** Read-only plan details: price summary, billing terms, usage limits, description and features. */
function PlanView({ plan: p }) {
  const annual = p.annualPrice > 0 ? p.annualPrice : p.monthlyPrice * 12;
  const fullYear = p.monthlyPrice * 12;
  const saving = fullYear > annual ? fullYear - annual : 0;
  const terms = [
    ["Discount", `${p.discountPercent}%`, BadgePercent],
    ["Free trial", `${p.trialDays} days`, Sparkles],
    ["Grace period", `${p.graceDays} days`, Clock],
    ["Storage", storageText(p.maxStorageMb), HardDrive],
  ];
  return (
    <div className="space-y-6">
      <div className="grid gap-4 rounded-2xl bg-gradient-to-br from-[#0B1F4D] to-[#1D3A7A] p-5 text-white sm:grid-cols-[1fr_auto]">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <span className="rounded-md bg-white/15 px-2 py-0.5 font-mono text-xs font-bold tracking-wide">{p.code}</span>
            <StatusPill value={p.status} map={PLAN_STATUS} />
          </div>
          {p.description && <p className="mt-2 text-sm text-blue-100">{p.description}</p>}
          <p className="mt-4 flex items-baseline gap-1.5"><span className="text-4xl font-extrabold tracking-tight">{money(p.monthlyPrice, p.currency)}</span><span className="text-sm font-semibold text-blue-200">/ month</span></p>
          <p className="mt-1 text-sm text-blue-100">{money(annual, p.currency)} / year{saving > 0 && <span className="ml-2 rounded-full bg-emerald-400/20 px-2 py-0.5 text-xs font-bold text-emerald-200">Save {money(saving, p.currency)}</span>}</p>
        </div>
        <div className="flex items-center gap-3 self-start rounded-2xl bg-white/10 px-4 py-3 sm:flex-col sm:items-end sm:text-right">
          <Users className="h-5 w-5 text-orange-300" aria-hidden="true" />
          <div><p className="text-3xl font-extrabold leading-none">{p.activeSubscribers}</p><p className="mt-1 text-xs font-semibold text-blue-200">Active subscribers</p></div>
        </div>
      </div>

      <section>
        <ViewHeading>Billing terms</ViewHeading>
        <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
          {terms.map(([label, value, Icon]) => (
            <div key={label} className="rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
              <p className="flex items-center gap-1.5 text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400"><Icon className="h-3.5 w-3.5" aria-hidden="true" />{label}</p>
              <p className="mt-1.5 text-lg font-extrabold text-[#0B1F4D] dark:text-white">{value}</p>
            </div>
          ))}
        </div>
      </section>

      <section>
        <ViewHeading>Usage limits</ViewHeading>
        <div className="grid grid-cols-2 gap-3 md:grid-cols-3">
          {VIEW_LIMITS.map(([k, label, Icon, tone]) => (
            <div key={k} className="flex items-center gap-3 rounded-2xl border border-slate-200 p-3.5 dark:border-slate-700">
              <span className={`grid h-10 w-10 shrink-0 place-items-center rounded-xl ${tone}`}><Icon className="h-5 w-5" aria-hidden="true" /></span>
              <div className="min-w-0"><p className="text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Max {label.toLowerCase()}</p><p className="text-lg font-extrabold text-[#0B1F4D] dark:text-white">{limitText(p[k])}</p></div>
            </div>
          ))}
        </div>
      </section>

      {p.features?.length > 0 && (
        <section>
          <ViewHeading>Included features</ViewHeading>
          <ul className="grid gap-2 sm:grid-cols-2">
            {p.features.map((f) => (
              <li key={f} className="flex items-center gap-2.5 rounded-xl bg-emerald-50/70 px-3 py-2.5 text-sm font-semibold text-slate-800 dark:bg-emerald-500/10 dark:text-slate-100">
                <CheckCircle2 className="h-4 w-4 shrink-0 text-emerald-600 dark:text-emerald-400" aria-hidden="true" />{f}
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}

/** Round outlined icon button for row actions. */
function IconButton({ title, onClick, icon: Icon, tone = "text-slate-600 dark:text-slate-300" }) {
  return (
    <button type="button" title={title} aria-label={title} onClick={onClick}
      className={`grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800 ${tone}`}><Icon className="h-4 w-4" /></button>
  );
}
