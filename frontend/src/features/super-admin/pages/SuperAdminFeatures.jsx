import { useCallback, useEffect, useMemo, useState } from "react";
import toast from "react-hot-toast";
import {
  Building2, CalendarClock, CheckCircle2, CircleDot, Gauge, GitCompareArrows, History as HistoryIcon, Layers, ListChecks, Loader2, Pencil, Plus,
  Power, RefreshCw, RotateCcw, Save, Search, SlidersHorizontal, Tag, ToggleLeft, Users, XCircle,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import { EmptyPanel, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { ColumnHeader, FieldLabel, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";
import { accessError, featuresApi } from "@shared/services/accessApi";
import { plansApi } from "@shared/services/subscriptionBillingApi";
import { superAdminOrganizationsApi } from "@shared/services/organizationLifecycleApi";
import { usePlatformPermissions, refreshAccess } from "@shared/hooks/useAccess";
import { formatDateTime } from "@shared/utils/billingFormat";

const TABS = ["All features", "Plan features", "Organization features", "Usage limits", "History"];
const CATEGORIES = ["Academic", "Administration", "HR", "Advanced", "Website"];
const CATEGORY_TONE = {
  Academic: "bg-blue-50 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300",
  Administration: "bg-violet-50 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300",
  HR: "bg-teal-50 text-teal-700 dark:bg-teal-500/15 dark:text-teal-300",
  Advanced: "bg-orange-50 text-orange-700 dark:bg-orange-500/15 dark:text-orange-300",
  Website: "bg-sky-50 text-sky-700 dark:bg-sky-500/15 dark:text-sky-300",
};
const PAGE_SIZE = 20;
const control = "h-11 rounded-xl border border-slate-300 bg-white px-3 text-sm text-slate-800 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 disabled:bg-slate-50 disabled:text-slate-500 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100 dark:disabled:bg-slate-900";
const outlineBtn = "inline-flex h-11 items-center justify-center gap-2 rounded-2xl border border-slate-300 bg-white px-4 text-sm font-bold text-[#0B1F4D] hover:border-slate-400 disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-white";
const primaryBtn = "inline-flex h-11 items-center justify-center gap-2 rounded-2xl bg-orange-500 px-4 text-sm font-bold text-white hover:bg-orange-600 disabled:opacity-50";
const SOURCE_LABEL = {
  Core: "Core (always on)", GloballyDisabled: "Disabled platform-wide", OverrideEnabled: "Enabled for this organization", OverrideDisabled: "Disabled for this organization",
  Legacy: "Legacy access (all features)", NoPlan: "No plan yet (all features)", Plan: "Included in plan", KeptUntilRenewal: "Kept until renewal", NotInPlan: "Not in plan",
};
const SECTION_ICON = { "All features": Layers, "Plan features": ToggleLeft, "Organization features": Building2, "Usage limits": Gauge, History: HistoryIcon };

const ReasonInput = ({ value, onChange, placeholder = "Why is this changing? (5–500 characters)" }) => (
  <label className="block text-sm">
    <span className="mb-1.5 block text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">Reason <span className="text-rose-500">*</span></span>
    <input value={value} onChange={(e) => onChange(e.target.value)} maxLength={500} placeholder={placeholder} className={`${control} w-full`} />
  </label>
);

/** Section inside the main card: icon, title, description, optional action on the right. */
function Section({ tab, title, description, action, children }) {
  const Icon = SECTION_ICON[tab] ?? Layers;
  return (
    <div className="p-5">
      <div className="mb-4 flex flex-wrap items-start justify-between gap-3">
        <div className="flex min-w-0 items-start gap-3">
          <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-blue-50 text-blue-600 dark:bg-blue-500/15 dark:text-blue-300"><Icon className="h-5 w-5" aria-hidden="true" /></span>
          <div className="min-w-0">
            <h2 className="text-lg font-bold text-[#0B1F4D] dark:text-white">{title}</h2>
            {description && <p className="mt-0.5 text-sm text-slate-600 dark:text-slate-400">{description}</p>}
          </div>
        </div>
        {action}
      </div>
      {children}
    </div>
  );
}

/** Round outlined icon button for row actions. */
function IconButton({ label, onClick, children, tone = "text-slate-600 dark:text-slate-300" }) {
  return (
    <button type="button" title={label} aria-label={label} onClick={onClick}
      className={`grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800 ${tone}`}>{children}</button>
  );
}

function StatusTag({ feature: f }) {
  const [label, tone] = f.isCore ? ["Core", "bg-blue-50 text-blue-700 ring-blue-200 dark:bg-blue-500/15 dark:text-blue-300 dark:ring-blue-500/30"]
    : f.isActive ? ["Enabled", "bg-emerald-50 text-emerald-700 ring-emerald-200 dark:bg-emerald-500/15 dark:text-emerald-300 dark:ring-emerald-500/30"]
      : ["Disabled", "bg-rose-50 text-rose-700 ring-rose-200 dark:bg-rose-500/15 dark:text-rose-300 dark:ring-rose-500/30"];
  return <span className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-1 text-xs font-bold ring-1 ${tone}`}><span aria-hidden="true" className="h-1.5 w-1.5 rounded-full bg-current" />{label}</span>;
}

/** Super Admin Feature Management: catalogue, plan features, organization overrides, usage limits, history. */
export default function SuperAdminFeatures() {
  const [tab, setTab] = useState(TABS[0]);
  const [overview, setOverview] = useState({ loading: true, error: "", data: null });
  const perms = usePlatformPermissions("super-admin");
  const canManage = perms.can("features.manage");

  const load = useCallback(() => featuresApi.overview().then(
    (data) => setOverview({ loading: false, error: "", data }),
    (e) => setOverview({ loading: false, error: accessError(e, "Features could not be loaded.").message, data: null })), []);

  useEffect(() => {
    // Load the catalogue once.
    load();
  }, [load]);

  const d = overview.data;
  return (
    <ListPage>
      <ListPageHeader title="Feature Management" subtitle="Which modules each plan and each institute can use. Changes apply within a minute, including to signed-in users."
        actions={<HeaderButton onClick={load}><RefreshCw className="h-4 w-4" aria-hidden="true" /> Refresh</HeaderButton>} />
      <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-5">
        <KPI label="Platform features" value={d?.totalFeatures ?? 0} icon={Layers} accent="blue" loading={overview.loading} onClick={() => setTab("All features")} />
        <KPI label="Enabled" value={d?.enabledFeatures ?? 0} icon={CheckCircle2} accent="green" loading={overview.loading} />
        <KPI label="Disabled" value={d?.disabledFeatures ?? 0} icon={XCircle} accent="red" loading={overview.loading} />
        <KPI label="Subscription plans" value={d?.plans ?? 0} icon={ToggleLeft} accent="purple" loading={overview.loading} onClick={() => setTab("Plan features")} />
        <KPI label="Organization overrides" value={d?.organizationOverrides ?? 0} icon={Building2} accent="orange" loading={overview.loading} onClick={() => setTab("Organization features")} />
      </div>
      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Feature management sections" tabs={TABS.map((t) => ({ value: t, label: t }))} value={tab} onChange={setTab} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        {overview.error ? <ErrorPanel message={overview.error} onRetry={load} /> : overview.loading ? <LoadingPanel /> : (
          <>
            {tab === "All features" && <AllFeatures features={d.features} canManage={canManage} onChanged={load} />}
            {tab === "Plan features" && <PlanFeatures features={d.features} canManage={canManage} onChanged={load} />}
            {tab === "Organization features" && <OrganizationFeatures canManage={canManage} onChanged={load} />}
            {tab === "Usage limits" && <UsageLimits canManage={canManage} />}
            {tab === "History" && <History />}
          </>
        )}
      </section>
    </ListPage>
  );
}

// ---------------- All features ----------------

function AllFeatures({ features, canManage, onChanged }) {
  const [query, setQuery] = useState("");
  const [category, setCategory] = useState("");
  const [page, setPage] = useState(1);
  const [editor, setEditor] = useState(null);
  const rows = features.filter((f) => (!category || f.category === category) && (!query || `${f.name} ${f.code}`.toLowerCase().includes(query.toLowerCase())));
  const pages = Math.max(1, Math.ceil(rows.length / PAGE_SIZE));
  const current = Math.min(page, pages);
  const visible = rows.slice((current - 1) * PAGE_SIZE, current * PAGE_SIZE);
  return (
    <>
      <Section tab="All features" title="Platform feature catalogue" description="Codes are stable and used by the system; names are for display."
        action={canManage && <button type="button" onClick={() => setEditor({ mode: "create" })} className={primaryBtn}><Plus className="h-4 w-4" aria-hidden="true" /> Create feature</button>}>
        <div className="grid gap-4 sm:grid-cols-[minmax(0,2fr)_minmax(0,1fr)] sm:items-end">
          <label className="block">
            <FieldLabel>Search</FieldLabel>
            <span className="relative mt-1.5 block">
              <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
              <input value={query} onChange={(e) => { setQuery(e.target.value); setPage(1); }} placeholder="Feature name or code" aria-label="Search features" className={`${control} w-full pl-10`} />
            </span>
          </label>
          <label className="block"><FieldLabel>Category</FieldLabel>
            <select value={category} onChange={(e) => { setCategory(e.target.value); setPage(1); }} className={`${control} mt-1.5 w-full`} aria-label="Category">
              <option value="">All categories</option>{CATEGORIES.map((c) => <option key={c}>{c}</option>)}
            </select>
          </label>
        </div>
      </Section>
      {!rows.length ? <EmptyPanel title="No features match" text="Try another search or category." /> : (
        <ListTable minWidth={900} head={<>
          <ColumnHeader label="Feature" Icon={Layers} tone="text-[#0B1F4D] dark:text-white" />
          <ColumnHeader label="Category" Icon={Tag} tone="text-violet-700 dark:text-violet-300" />
          <ColumnHeader label="Plans" Icon={ToggleLeft} tone="text-blue-700 dark:text-blue-300" align="right" />
          <ColumnHeader label="Overrides" Icon={Building2} tone="text-orange-700 dark:text-orange-300" align="right" />
          <ColumnHeader label="Status" Icon={CircleDot} tone="text-emerald-700 dark:text-emerald-300" />
          <ColumnHeader label="Actions" align="right" />
        </>}>
          {visible.map((f) => (
            <tr key={f.featureId} className="hover:bg-slate-50/70 dark:hover:bg-slate-800/40">
              <td className="px-5 py-3.5"><p className="font-bold text-[#0B1F4D] dark:text-white">{f.name}</p><p className="mt-0.5 font-mono text-xs text-slate-500">{f.code}</p></td>
              <td className="px-5 py-3.5"><span className={`rounded-full px-2.5 py-1 text-xs font-bold ${CATEGORY_TONE[f.category] ?? "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300"}`}>{f.category}</span></td>
              <td className="px-5 py-3.5 text-right font-semibold tabular-nums text-slate-800 dark:text-slate-100">{f.planCount}</td>
              <td className="px-5 py-3.5 text-right tabular-nums">
                <span className={f.overrideCount > 0 ? "rounded-full bg-orange-50 px-2.5 py-1 font-bold text-orange-700 dark:bg-orange-500/15 dark:text-orange-300" : "text-slate-500"}>{f.overrideCount}</span>
              </td>
              <td className="px-5 py-3.5"><StatusTag feature={f} /></td>
              <td className="px-5 py-3.5">
                {canManage && <div className="flex justify-end gap-2">
                  <IconButton label={`Edit ${f.name}`} onClick={() => setEditor({ mode: "edit", feature: f })} tone="text-blue-600 dark:text-blue-400"><Pencil className="h-4 w-4" /></IconButton>
                  {!f.isCore && <IconButton label={`${f.isActive ? "Disable" : "Enable"} ${f.name}`} onClick={() => setEditor({ mode: "toggle", feature: f })} tone={f.isActive ? "text-rose-600 dark:text-rose-400" : "text-emerald-600 dark:text-emerald-400"}><Power className="h-4 w-4" /></IconButton>}
                </div>}
              </td>
            </tr>
          ))}
        </ListTable>
      )}
      <ListPager page={current} pageSize={PAGE_SIZE} total={rows.length} loading={false} onPage={setPage} noun="features" />
      {editor && <FeatureEditor editor={editor} onClose={() => setEditor(null)} onDone={() => { setEditor(null); onChanged(); refreshAccess(); }} />}
    </>
  );
}

// Code prefix the existing catalogue uses for each category.
const CODE_PREFIX = { Academic: "academic", Administration: "admin", HR: "hr", Advanced: "adv", Website: "website" };
const CATEGORY_HINT = {
  Academic: "Courses, classes, students and mentors",
  Administration: "Running the institute: admissions, fees, staff",
  HR: "Employees, attendance, payroll",
  Advanced: "AI, analytics and integrations",
  Website: "Institute website templates and options",
};

function FeatureEditor({ editor, onClose, onDone }) {
  const f = editor.feature;
  const toggle = editor.mode === "toggle";
  const creating = editor.mode === "create";
  const [form, setForm] = useState({ code: f?.code ?? "", name: f?.name ?? "", category: f?.category ?? "Academic", description: f?.description ?? "", isActive: toggle ? !f.isActive : f?.isActive ?? true, sortOrder: f?.sortOrder ?? 0, reason: "" });
  const [busy, setBusy] = useState(false);
  const [errors, setErrors] = useState({});
  const [error, setError] = useState("");
  const save = async () => {
    if (toggle && form.reason.trim().length < 5) { setError("Give a reason of at least 5 characters."); return; }
    setBusy(true);
    setError("");
    try {
      if (creating) await featuresApi.create(form);
      else await featuresApi.update(f.featureId, form);
      toast.success(toggle ? `${f.name} ${form.isActive ? "enabled" : "disabled"} platform-wide` : "Feature saved");
      onDone();
    } catch (e) {
      const r = accessError(e, "The feature could not be saved.");
      setErrors(r.fieldErrors);
      setError(r.message);
    } finally {
      setBusy(false);
    }
  };
  const set = (k) => (e) => setForm({ ...form, [k]: e.target.value });
  const label = "mb-1.5 flex items-center justify-between gap-2 text-xs font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400";
  const fieldError = (k) => errors[k] && <span className="mt-1 block text-xs font-medium text-rose-600">{errors[k]}</span>;
  const prefix = CODE_PREFIX[form.category] ?? "module";
  const reasonLength = form.reason.trim().length;
  const title = toggle ? `${form.isActive ? "Enable" : "Disable"} ${f.name}` : creating ? "Create feature" : `Edit ${f.name}`;

  return (
    <Modal open onClose={() => !busy && onClose()} size={toggle ? "md" : "lg"} title={title}
      description={toggle ? (form.isActive ? "Institutes whose plan or override includes it get it back." : "Turns it off for every institute, including Legacy ones, until enabled again. Data is kept.") : undefined}
      footer={<div className="flex flex-wrap items-center justify-between gap-3">
        <p className="text-xs text-slate-500">{toggle ? "The change is recorded in the feature history." : "Saved changes apply within a minute and are recorded in the history."}</p>
        <div className="flex gap-2">
          <button type="button" onClick={onClose} disabled={busy} className={outlineBtn}>Cancel</button>
          <button type="button" onClick={save} disabled={busy} className={toggle && !form.isActive ? "inline-flex h-11 items-center gap-2 rounded-2xl bg-rose-600 px-4 text-sm font-bold text-white hover:bg-rose-700 disabled:opacity-60" : primaryBtn}>
            {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : toggle ? <Power className="h-4 w-4" aria-hidden="true" /> : creating ? <Plus className="h-4 w-4" aria-hidden="true" /> : <Save className="h-4 w-4" aria-hidden="true" />}
            {toggle ? "Confirm" : creating ? "Create feature" : "Save changes"}
          </button>
        </div>
      </div>}>
      <div className="space-y-5">
        {!toggle && <>
          <div className="flex items-start gap-3 rounded-2xl border border-blue-100 bg-blue-50/60 p-4 dark:border-blue-500/20 dark:bg-blue-500/10">
            <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-white text-blue-600 shadow-sm dark:bg-slate-900 dark:text-blue-300"><Layers className="h-5 w-5" aria-hidden="true" /></span>
            <p className="text-sm text-slate-700 dark:text-slate-300">
              {creating
                ? <>A feature is a module institutes can be given through a plan or an override. A new feature isn't in any plan until you tick it in <strong>Plan features</strong>.</>
                : <>The code stays the same; the system uses it. Name, category and description are for display.</>}
            </p>
          </div>

          <fieldset>
            <legend className={label}>Category</legend>
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
              {CATEGORIES.map((c) => (
                <label key={c} className={`flex cursor-pointer flex-col gap-0.5 rounded-xl border p-3 transition ${form.category === c ? "border-orange-400 bg-orange-50/70 dark:border-orange-500/60 dark:bg-orange-500/10" : "border-slate-200 hover:border-slate-300 dark:border-slate-700"}`}>
                  <span className="flex items-center gap-2">
                    <input type="radio" name="feature-category" className="h-4 w-4 accent-orange-500" checked={form.category === c} onChange={() => setForm({ ...form, category: c })} />
                    <span className={`rounded-full px-2 py-0.5 text-xs font-bold ${CATEGORY_TONE[c]}`}>{c}</span>
                  </span>
                  <span className="pl-6 text-[11px] leading-snug text-slate-500">{CATEGORY_HINT[c]}</span>
                </label>
              ))}
            </div>
          </fieldset>

          <div className="grid gap-4 sm:grid-cols-2">
            <label className="block text-sm">
              <span className={label}><span>Name <span className="text-rose-500">*</span></span></span>
              <input value={form.name} onChange={set("name")} maxLength={150} placeholder="e.g. Training Programmes" className={`${control} w-full`} />
              {fieldError("name")}
            </label>
            {creating ? (
              <label className="block text-sm">
                <span className={label}><span>Code <span className="text-rose-500">*</span></span></span>
                <input value={form.code} onChange={set("code")} placeholder={`${prefix}.training`} className={`${control} w-full font-mono`} />
                {errors.code ? fieldError("code") : <span className="mt-1 block text-xs text-slate-500">{form.category} codes start with <code className="rounded bg-slate-100 px-1 font-mono text-slate-700 dark:bg-slate-800 dark:text-slate-300">{prefix}.</code> Can't be changed later.</span>}
              </label>
            ) : (
              <div className="text-sm">
                <span className={label}>Code</span>
                <p className="flex h-11 items-center rounded-xl border border-dashed border-slate-300 bg-slate-50 px-3 font-mono text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300">{f.code}</p>
              </div>
            )}
          </div>

          <label className="block text-sm">
            <span className={label}>Description <span className="font-semibold normal-case tracking-normal text-slate-400">{form.description.length}/500</span></span>
            <textarea rows={3} value={form.description} onChange={set("description")} maxLength={500} placeholder="What institutes can do with this module."
              className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm outline-none focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950" />
          </label>
        </>}

        <label className="block text-sm">
          <span className={label}>
            <span>Reason <span className="text-rose-500">*</span></span>
            <span className={`font-semibold normal-case tracking-normal ${reasonLength && reasonLength < 5 ? "text-rose-500" : "text-slate-400"}`}>{reasonLength}/500</span>
          </span>
          <input value={form.reason} onChange={set("reason")} maxLength={500} placeholder="Why is this changing? (5–500 characters)" className={`${control} w-full`} />
          <span className="mt-1 block text-xs text-slate-500">Saved in the feature history with your name.</span>
        </label>
        {error && <p role="alert" className="rounded-xl bg-rose-50 px-3 py-2 text-sm font-medium text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">{error}</p>}
      </div>
    </Modal>
  );
}

// ---------------- Plan features ----------------

function PlanFeatures({ features, canManage, onChanged }) {
  const [plans, setPlans] = useState([]);
  const [planId, setPlanId] = useState("");
  const [saved, setSaved] = useState(null);
  const [draft, setDraft] = useState(new Set());
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    plansApi.list(false).then((d) => { const list = d?.data ?? []; setPlans(list); if (list[0]) setPlanId(String(list[0].planId)); }, () => setPlans([]));
  }, []);

  useEffect(() => {
    if (!planId) return;
    featuresApi.planFeatures(planId).then((d) => { setSaved(d); setDraft(new Set(d.featureCodes)); }, (e) => toast.error(accessError(e).message));
  }, [planId]);

  const dirty = saved && (draft.size !== saved.featureCodes.length || saved.featureCodes.some((c) => !draft.has(c)));
  const removedCount = saved ? saved.featureCodes.filter((c) => !draft.has(c)).length : 0;
  const toggle = (code) => setDraft((s) => { const n = new Set(s); if (n.has(code)) n.delete(code); else n.add(code); return n; });
  const save = async () => {
    setBusy(true);
    try {
      const d = await featuresApi.setPlanFeatures(planId, [...draft], reason.trim() || null);
      setSaved(d);
      setDraft(new Set(d.featureCodes));
      setReason("");
      toast.success("Plan features saved");
      onChanged();
      refreshAccess();
    } catch (e) {
      toast.error(accessError(e, "The plan features could not be saved.").message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Section tab="Plan features" title="Plan features" description="Added features apply to subscribers at once. Removed features stay with current subscribers until their next renewal."
      action={<label className="block min-w-[200px]"><FieldLabel>Plan</FieldLabel><select value={planId} onChange={(e) => setPlanId(e.target.value)} className={`${control} mt-1.5 w-full`} aria-label="Plan">{plans.map((p) => <option key={p.planId} value={p.planId}>{p.name}</option>)}</select></label>}>
      {!plans.length ? <EmptyPanel title="No plans" text="Create a subscription plan first." /> : !saved ? <LoadingPanel /> : (
        <>
          <div className="grid gap-4 md:grid-cols-2">
            {CATEGORIES.map((cat) => {
              const list = features.filter((f) => f.category === cat);
              const on = list.filter((f) => f.isCore || draft.has(f.code)).length;
              return (
                <fieldset key={cat} className="rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
                  <legend className="flex items-center gap-2 px-1">
                    <span className={`rounded-full px-2.5 py-1 text-xs font-bold ${CATEGORY_TONE[cat]}`}>{cat}</span>
                    <span className="text-xs font-semibold text-slate-500">{on} of {list.length} on</span>
                  </legend>
                  <ul className="mt-1 space-y-2">
                    {list.map((f) => (
                      <li key={f.code}>
                        <label className={`flex items-center gap-2.5 text-sm text-slate-800 dark:text-slate-100 ${f.isCore || !canManage ? "opacity-70" : "cursor-pointer"}`}>
                          <input type="checkbox" className="h-4 w-4 accent-orange-500" checked={f.isCore || draft.has(f.code)} disabled={f.isCore || !canManage} onChange={() => toggle(f.code)} />
                          <span className="font-medium">{f.name}</span>
                          {f.isCore && <span className="rounded-full bg-blue-50 px-2 py-0.5 text-[11px] font-bold text-blue-700 dark:bg-blue-500/15 dark:text-blue-300">Core</span>}
                          {!f.isActive && !f.isCore && <span className="rounded-full bg-rose-50 px-2 py-0.5 text-[11px] font-bold text-rose-700 dark:bg-rose-500/15 dark:text-rose-300">Disabled platform-wide</span>}
                        </label>
                      </li>
                    ))}
                  </ul>
                </fieldset>
              );
            })}
          </div>
          {canManage && (
            <div className="mt-5 flex flex-wrap items-end gap-3 border-t border-slate-100 pt-5 dark:border-slate-800">
              <div className="min-w-[260px] flex-1"><ReasonInput value={reason} onChange={setReason} placeholder="Optional note for the history" /></div>
              <button type="button" disabled={!dirty || busy} onClick={() => setDraft(new Set(saved.featureCodes))} className={outlineBtn}><RotateCcw className="h-4 w-4" aria-hidden="true" /> Reset</button>
              <button type="button" disabled={!dirty || busy} onClick={save} className={primaryBtn}>{busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" aria-hidden="true" />} Save changes</button>
              {removedCount > 0 && <p className="w-full rounded-xl bg-amber-50 px-3 py-2 text-xs font-medium text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">{removedCount} feature{removedCount === 1 ? "" : "s"} will be removed for new purchases; current subscribers keep {removedCount === 1 ? "it" : "them"} until renewal.</p>}
            </div>
          )}
        </>
      )}
    </Section>
  );
}

// ---------------- Organization features ----------------

function OrgPicker({ value, onChange }) {
  const [orgs, setOrgs] = useState([]);
  useEffect(() => {
    superAdminOrganizationsApi.list({ pageSize: 100, sortBy: "name", sortDir: "asc" }).then((d) => { const list = d?.data ?? []; setOrgs(list); if (list[0] && !value) onChange(String(list[0].organizationId)); }, () => setOrgs([]));
    // eslint-disable-next-line react-hooks/exhaustive-deps -- load the list once
  }, []);
  return (
    <label className="block min-w-[240px]"><FieldLabel>Organization</FieldLabel>
      <select value={value} onChange={(e) => onChange(e.target.value)} className={`${control} mt-1.5 w-full`} aria-label="Organization">
        {orgs.map((o) => <option key={o.organizationId} value={o.organizationId}>{o.organizationName} ({o.organizationCode})</option>)}
      </select>
    </label>
  );
}

function PlanLine({ data, extra }) {
  return (
    <div className="mb-4 flex flex-wrap items-center gap-2 text-sm">
      <span className="rounded-full bg-violet-50 px-3 py-1 font-semibold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">Plan: {data.planName || "none"}</span>
      <span className="rounded-full bg-slate-100 px-3 py-1 font-semibold text-slate-700 dark:bg-slate-800 dark:text-slate-300">Policy: {data.policy}</span>
      {extra && <span className="text-slate-600 dark:text-slate-400">{extra}</span>}
    </div>
  );
}

function OrganizationFeatures({ canManage, onChanged }) {
  const [orgId, setOrgId] = useState("");
  const [data, setData] = useState(null);
  const [changes, setChanges] = useState({});
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [confirmReset, setConfirmReset] = useState(false);

  const load = useCallback(() => {
    if (!orgId) return;
    featuresApi.organizationFeatures(orgId).then((d) => { setData(d); setChanges({}); }, (e) => toast.error(accessError(e).message));
  }, [orgId]);

  useEffect(() => {
    // Load when the organization changes.
    load();
  }, [load]);

  const rowSetting = (f) => changes[f.code]?.setting ?? f.setting;
  const rowExpiry = (f) => changes[f.code]?.expiresAt ?? (f.expiresAt ? f.expiresAt.slice(0, 10) : "");
  const change = (f, patch) => setChanges((c) => ({ ...c, [f.code]: { setting: rowSetting(f), expiresAt: rowExpiry(f), ...patch } }));
  const pending = Object.entries(changes).filter(([code, v]) => {
    const f = data?.features.find((x) => x.code === code);
    return f && (v.setting !== f.setting || (v.expiresAt || "") !== (f.expiresAt ? f.expiresAt.slice(0, 10) : ""));
  });

  const save = async (resetAll = false) => {
    if (reason.trim().length < 5) { toast.error("Give a reason of at least 5 characters."); return; }
    setBusy(true);
    try {
      const payload = resetAll ? { resetAll: true, reason } : {
        reason, changes: pending.map(([code, v]) => ({ featureCode: code, setting: v.setting, expiresAt: v.setting !== "Inherit" && v.expiresAt ? new Date(`${v.expiresAt}T23:59:59Z`).toISOString() : null })),
      };
      const d = await featuresApi.setOrganizationFeatures(orgId, payload);
      setData(d);
      setChanges({});
      setReason("");
      setConfirmReset(false);
      toast.success(resetAll ? "Reset to plan defaults" : "Organization features saved");
      onChanged();
    } catch (e) {
      toast.error(accessError(e, "The changes could not be saved.").message);
    } finally {
      setBusy(false);
    }
  };

  const grouped = useMemo(() => CATEGORIES.map((cat) => [cat, (data?.features ?? []).filter((f) => f.category === cat)]), [data]);
  return (
    <>
      <Section tab="Organization features" title="Organization features" description="Inherit from the plan, or enable/disable one module for one institute (optionally until a date). Overrides never lift suspension or read-only subscription status."
        action={<OrgPicker value={orgId} onChange={setOrgId} />}>
        {data && <PlanLine data={data} extra={data.policy === "Legacy" ? "All features until a plan is active" : undefined} />}
      </Section>
      {!data ? <LoadingPanel /> : (
        <>
          <ListTable minWidth={980} head={<>
            <ColumnHeader label="Feature" Icon={Layers} tone="text-[#0B1F4D] dark:text-white" />
            <ColumnHeader label="Effective" Icon={CircleDot} tone="text-emerald-700 dark:text-emerald-300" />
            <ColumnHeader label="Why" Icon={GitCompareArrows} tone="text-violet-700 dark:text-violet-300" />
            <ColumnHeader label="Setting" Icon={SlidersHorizontal} tone="text-blue-700 dark:text-blue-300" />
            <ColumnHeader label="Until" Icon={CalendarClock} tone="text-amber-700 dark:text-amber-300" />
          </>}>
            {grouped.map(([cat, list]) => list.length > 0 && [
              <tr key={cat}><td colSpan={5} className="bg-slate-50 px-5 py-2 dark:bg-slate-800/40"><span className={`rounded-full px-2.5 py-1 text-xs font-bold ${CATEGORY_TONE[cat]}`}>{cat}</span></td></tr>,
              ...list.map((f) => {
                const changed = pending.some(([code]) => code === f.code);
                return (
                  <tr key={f.code} className={changed ? "bg-orange-50/60 dark:bg-orange-500/10" : "hover:bg-slate-50/70 dark:hover:bg-slate-800/40"}>
                    <td className="px-5 py-3"><p className="font-bold text-[#0B1F4D] dark:text-white">{f.name}</p><p className="mt-0.5 font-mono text-xs text-slate-500">{f.code}</p></td>
                    <td className="px-5 py-3">{f.enabled
                      ? <span className="rounded-full bg-emerald-50 px-2.5 py-1 text-xs font-bold text-emerald-700 dark:bg-emerald-500/15 dark:text-emerald-300">On</span>
                      : <span className="rounded-full bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-500 dark:bg-slate-800 dark:text-slate-400">Off</span>}</td>
                    <td className="px-5 py-3 text-sm text-slate-600 dark:text-slate-300">{SOURCE_LABEL[f.source] ?? f.source}</td>
                    <td className="px-5 py-3">
                      <select value={rowSetting(f)} disabled={!canManage || f.source === "Core"} onChange={(e) => change(f, { setting: e.target.value })} className={`${control} h-10`} aria-label={`${f.name} setting`}>
                        <option value="Inherit">Inherit from plan</option><option value="Enable">Enable</option><option value="Disable">Disable</option>
                      </select>
                    </td>
                    <td className="px-5 py-3"><input type="date" value={rowExpiry(f)} disabled={!canManage || rowSetting(f) === "Inherit"} min={new Date().toISOString().slice(0, 10)} onChange={(e) => change(f, { expiresAt: e.target.value })} className={`${control} h-10`} aria-label={`${f.name} expiry`} /></td>
                  </tr>
                );
              }),
            ])}
          </ListTable>
          {canManage && (
            <div className="flex flex-wrap items-end gap-3 border-t border-slate-100 p-5 dark:border-slate-800">
              <div className="min-w-[260px] flex-1"><ReasonInput value={reason} onChange={setReason} /></div>
              <button type="button" disabled={busy} onClick={() => setConfirmReset(true)} className={outlineBtn}><RotateCcw className="h-4 w-4" aria-hidden="true" /> Reset to plan defaults</button>
              <button type="button" disabled={!pending.length || busy} onClick={() => save(false)} className={primaryBtn}>{busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" aria-hidden="true" />} Save {pending.length || ""} change{pending.length === 1 ? "" : "s"}</button>
            </div>
          )}
        </>
      )}
      <Modal open={confirmReset} onClose={() => !busy && setConfirmReset(false)} title="Reset to plan defaults" description={`Removes every override for ${data?.organizationName}. Its features then follow its plan only. The history keeps a record.`}
        footer={<div className="flex justify-end gap-2"><button type="button" onClick={() => setConfirmReset(false)} className={outlineBtn}>Cancel</button><button type="button" onClick={() => save(true)} disabled={busy} className="inline-flex h-11 items-center gap-2 rounded-2xl bg-rose-600 px-4 text-sm font-bold text-white hover:bg-rose-700 disabled:opacity-60">Reset</button></div>}>
        <ReasonInput value={reason} onChange={setReason} />
      </Modal>
    </>
  );
}

// ---------------- Usage limits ----------------

const LIMIT_FIELDS = { Students: "maxStudents", Mentors: "maxMentors", Employees: "maxEmployees", Branches: "maxBranches", Courses: "maxCourses", Batches: "maxBatches", StorageMb: "maxStorageMb", ConcurrentClasses: "maxConcurrentClasses" };
const LIMIT_LABEL = { StorageMb: "Storage (MB)", ConcurrentClasses: "Concurrent classes" };

function UsageLimits({ canManage }) {
  const [orgId, setOrgId] = useState("");
  const [data, setData] = useState(null);
  const [form, setForm] = useState({});
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!orgId) return;
    featuresApi.limits(orgId).then((d) => { setData(d); setForm(Object.fromEntries(d.limits.map((l) => [l.resource, l.override ?? ""]))); }, (e) => toast.error(accessError(e).message));
  }, [orgId]);

  const save = async () => {
    if (reason.trim().length < 5) { toast.error("Give a reason of at least 5 characters."); return; }
    setBusy(true);
    try {
      const payload = { reason, ...Object.fromEntries(Object.entries(LIMIT_FIELDS).map(([r, field]) => [field, form[r] === "" || form[r] === null || form[r] === undefined ? null : Number(form[r])])) };
      const d = await featuresApi.setLimits(orgId, payload);
      setData(d);
      setReason("");
      toast.success("Limits saved");
    } catch (e) {
      toast.error(accessError(e, "The limits could not be saved.").message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Section tab="Usage limits" title="Usage limits" description="Leave empty to use the plan's limit; enter -1 for unlimited. Limits only stop new records; nothing existing is removed."
      action={<OrgPicker value={orgId} onChange={setOrgId} />}>
      {!data ? <LoadingPanel /> : (
        <>
          <PlanLine data={data} />
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
            {data.limits.map((l) => {
              const pct = l.limit ? Math.min(100, Math.round((l.used / l.limit) * 100)) : null;
              return (
                <div key={l.resource} className="rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
                  <div className="flex items-baseline justify-between gap-2">
                    <p className="flex items-center gap-2 text-sm font-bold text-[#0B1F4D] dark:text-white"><Users className="h-4 w-4 text-slate-400" aria-hidden="true" />{LIMIT_LABEL[l.resource] ?? l.resource}</p>
                    {l.enforced ? <p className="text-lg font-extrabold tabular-nums text-[#0B1F4D] dark:text-white">{l.used}<span className="text-sm font-semibold text-slate-500"> / {l.limit ?? "∞"}</span></p> : <p className="text-xs text-slate-500">{l.limit ?? "∞"} (not measured)</p>}
                  </div>
                  {pct != null && <div className="mt-2 h-2 rounded-full bg-slate-100 dark:bg-slate-800"><div className={`h-2 rounded-full ${pct >= 100 ? "bg-rose-500" : pct >= 80 ? "bg-amber-500" : "bg-blue-600"}`} style={{ width: `${pct}%` }} /></div>}
                  <p className="mt-1.5 text-xs text-slate-500">{l.source}</p>
                  <input type="number" min={-1} value={form[l.resource] ?? ""} disabled={!canManage} onChange={(e) => setForm({ ...form, [l.resource]: e.target.value })} placeholder="Use plan" aria-label={`${l.resource} override`} className={`${control} mt-3 w-full`} />
                </div>
              );
            })}
          </div>
          {canManage && (
            <div className="mt-5 flex flex-wrap items-end gap-3 border-t border-slate-100 pt-5 dark:border-slate-800">
              <div className="min-w-[260px] flex-1"><ReasonInput value={reason} onChange={setReason} /></div>
              <button type="button" onClick={save} disabled={busy} className={primaryBtn}>{busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Save className="h-4 w-4" aria-hidden="true" />} Save limits</button>
            </div>
          )}
        </>
      )}
    </Section>
  );
}

// ---------------- History ----------------

function History() {
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, data: null, error: "" });
  useEffect(() => {
    featuresApi.history({ page, pageSize: 20 }).then((data) => setState({ loading: false, data, error: "" }), (e) => setState({ loading: false, data: null, error: accessError(e).message }));
  }, [page]);
  const rows = state.data?.data ?? [];
  return (
    <>
      <Section tab="History" title="Feature change history" description="Every catalogue, plan, override and limit change, newest first.">
        {state.error ? <ErrorPanel message={state.error} /> : state.loading ? <LoadingPanel /> : !rows.length ? <EmptyPanel title="No changes yet" /> : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {rows.map((h) => (
              <li key={h.id} className="flex gap-3 py-3.5">
                <span className="mt-0.5 grid h-9 w-9 shrink-0 place-items-center rounded-full bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"><ListChecks className="h-4 w-4" aria-hidden="true" /></span>
                <div className="min-w-0 flex-1">
                  <p className="flex flex-wrap items-center gap-2 text-sm">
                    <span className="font-bold text-[#0B1F4D] dark:text-white">{h.changeType}</span>
                    {h.featureCode && <span className="rounded-md bg-slate-100 px-1.5 py-0.5 font-mono text-xs text-slate-700 dark:bg-slate-800 dark:text-slate-300">{h.featureCode}</span>}
                    {h.planName && <span className="rounded-full bg-violet-50 px-2 py-0.5 text-xs font-bold text-violet-700 dark:bg-violet-500/15 dark:text-violet-300">Plan {h.planName}</span>}
                    {h.organizationName && <span className="rounded-full bg-blue-50 px-2 py-0.5 text-xs font-bold text-blue-700 dark:bg-blue-500/15 dark:text-blue-300">{h.organizationName}</span>}
                  </p>
                  <p className="mt-1 text-sm text-slate-700 dark:text-slate-300">{h.previousValue ?? "—"} <span className="text-slate-400">→</span> <span className="font-semibold">{h.newValue ?? "—"}</span>{h.reason ? <span className="text-slate-500"> · “{h.reason}”</span> : ""}</p>
                  <p className="mt-0.5 text-xs text-slate-500">{formatDateTime(h.createdAt)} · {h.changedBy ?? "system"}</p>
                </div>
              </li>
            ))}
          </ul>
        )}
      </Section>
      <ListPager page={page} pageSize={20} total={state.data?.totalRecords ?? 0} loading={state.loading} onPage={setPage} noun="changes" />
    </>
  );
}
