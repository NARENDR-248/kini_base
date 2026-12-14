import { useCallback, useEffect, useState } from "react";
import { useNavigate } from "react-router-dom";
import toast from "react-hot-toast";
import {
  Activity, AlertTriangle, Archive, Ban, BookOpen, Building2, CalendarDays, Clock3, Download, Eye, FileText, GraduationCap, Check, Hourglass, Landmark, Layers, Loader2, MailCheck, RotateCcw, Rocket, X,
  Pencil, Plus, RefreshCw, Search, ShieldCheck, User, Users,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import OrganizationDetailsFields, { FormSectionBar } from "@shared/components/OrganizationDetailsFields";
import { ROUTES } from "@shared/constants/routeConstants";
import {
  EMPTY_ORGANIZATION, lifecycleError, ORGANIZATION_STATUSES, ORGANIZATION_TYPES, organizationToForm, superAdminOrganizationsApi, validateOrganization,
} from "@shared/services/organizationLifecycleApi";
import {
  ACTION_DONE, formatDate, ORGANIZATION_ACTIONS, runOrganizationAction, STATUS_TONE, statusMeta,
} from "../components/organizationActions";
import OrganizationActionModal from "../components/OrganizationActionModal";
import { ColumnHeader, HeaderButton, ListPage, ListPageHeader, ListPager, ListTable, ListTabs } from "../components/ListPageKit";

const PAGE_SIZE = 20;

const SORTS = [
  { value: "", label: "Pending first, newest" },
  { value: "createdDate:desc", label: "Newest first" },
  { value: "createdDate:asc", label: "Oldest first" },
  { value: "name:asc", label: "Name A–Z" },
  { value: "name:desc", label: "Name Z–A" },
  { value: "students:desc", label: "Most students" },
  { value: "courses:desc", label: "Most courses" },
  { value: "planExpiresAt:asc", label: "Plan expiring soonest" },
];

const control = "h-11 rounded-xl border border-slate-300 bg-white px-3 text-[15px] outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950";
const filterLabel = "text-sm font-semibold text-slate-700 dark:text-slate-300";
const iconButton = "grid h-9 w-9 place-items-center rounded-full border border-slate-200 bg-white transition hover:border-slate-400 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:hover:bg-slate-800";
const plainIcon = "text-slate-600 dark:text-slate-300";

export default function SuperAdminOrganizations({
  initialStatus = "",
  title = "Organizations",
  subtitle = "Every institute on the platform: review, edit, suspend, archive or export.",
}) {
  const navigate = useNavigate();
  const [status, setStatus] = useState(initialStatus);
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState("");
  const [filters, setFilters] = useState({ type: "", city: "", createdFrom: "", createdTo: "", sort: "" });
  const [cityInput, setCityInput] = useState("");
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", rows: [], total: 0, counts: {} });
  const [action, setAction] = useState(null); // { kind, org }
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [actionError, setActionError] = useState("");
  const [editor, setEditor] = useState(null); // { mode: "add" | "edit", org? }
  const [form, setForm] = useState(EMPTY_ORGANIZATION);
  const [initialStatusChoice, setInitialStatusChoice] = useState("Active");
  const [formErrors, setFormErrors] = useState({});

  useEffect(() => {
    const timer = window.setTimeout(() => { setSearch(query.trim()); setPage(1); }, 350);
    return () => window.clearTimeout(timer);
  }, [query]);

  useEffect(() => {
    const timer = window.setTimeout(() => { setFilters((f) => ({ ...f, city: cityInput.trim() })); setPage(1); }, 350);
    return () => window.clearTimeout(timer);
  }, [cityInput]);

  const params = useCallback((extra = {}) => {
    const [sortBy, sortDir] = filters.sort ? filters.sort.split(":") : [];
    const all = {
      status: status || undefined, search: search || undefined, type: filters.type || undefined, city: filters.city || undefined,
      createdFrom: filters.createdFrom || undefined, createdTo: filters.createdTo || undefined, sortBy, sortDir, ...extra,
    };
    return Object.fromEntries(Object.entries(all).filter(([, v]) => v !== undefined));
  }, [status, search, filters]);

  const load = useCallback(async () => {
    setState((value) => ({ ...value, loading: true, error: "" }));
    try {
      const result = await superAdminOrganizationsApi.list(params({ page, pageSize: PAGE_SIZE }));
      setState({ loading: false, error: "", rows: result?.data ?? [], total: Number(result?.totalRecords) || 0, counts: result?.statusCounts ?? {} });
    } catch (error) {
      setState((value) => ({ ...value, loading: false, error: lifecycleError(error, "Organizations could not be loaded.").message }));
    }
  }, [params, page]);

  useEffect(() => {
    // Fetch on filter, search or page change.
    load();
  }, [load]);

  const counts = state.counts;
  const totalVisible = Object.entries(counts).filter(([k]) => k !== "Archived").reduce((sum, [, n]) => sum + Number(n || 0), 0);
  const setFilter = (key, value) => { setFilters((f) => ({ ...f, [key]: value })); setPage(1); };
  const hasFilters = Boolean(search || filters.type || filters.city || filters.createdFrom || filters.createdTo);

  const openAction = (kind, org) => { setAction({ kind, org }); setReason(""); setActionError(""); };

  const runAction = async () => {
    if (!action || busy) return;
    const { kind, org } = action;
    if (ORGANIZATION_ACTIONS[kind].needsReason && reason.trim().length < 5) { setActionError("Give a reason of at least 5 characters."); return; }
    setBusy(true);
    setActionError("");
    try {
      await runOrganizationAction(kind, org.organizationId, reason.trim());
      toast.success(ACTION_DONE[kind](org.organizationName));
      setAction(null);
      load();
    } catch (error) {
      setActionError(lifecycleError(error).message);
    } finally {
      setBusy(false);
    }
  };

  const openEditor = (mode, org) => {
    setEditor({ mode, org });
    setForm(mode === "edit" ? organizationToForm(org) : EMPTY_ORGANIZATION);
    setInitialStatusChoice("Active");
    setFormErrors({});
    setActionError("");
  };

  const resetEditor = () => {
    if (!editor) return;
    setForm(editor.mode === "edit" ? organizationToForm(editor.org) : EMPTY_ORGANIZATION);
    setInitialStatusChoice("Active");
    setFormErrors({});
    setActionError("");
  };

  const submitEditor = async () => {
    const found = validateOrganization(form);
    setFormErrors(found);
    if (Object.keys(found).length || busy) return;
    setBusy(true);
    setActionError("");
    try {
      if (editor.mode === "edit") {
        await superAdminOrganizationsApi.update(editor.org.organizationId, form);
        toast.success(`${form.organizationName} updated`);
      } else {
        await superAdminOrganizationsApi.create({ ...form, initialStatus: initialStatusChoice });
        toast.success(initialStatusChoice === "Active"
          ? `${form.organizationName} added. Activation link sent to ${form.email}.`
          : `${form.organizationName} added and waiting for approval.`);
      }
      setEditor(null);
      load();
    } catch (error) {
      const { message, fieldErrors } = lifecycleError(error, "The organization could not be saved.");
      setFormErrors(fieldErrors);
      setActionError(message);
    } finally {
      setBusy(false);
    }
  };

  const exportCsv = async () => {
    setExporting(true);
    try {
      await superAdminOrganizationsApi.exportCsv(params());
      toast.success("Export downloaded");
    } catch (error) {
      toast.error(lifecycleError(error, "The export could not be created.").message);
    } finally {
      setExporting(false);
    }
  };

  const showStatus = (value) => { setStatus(value); setPage(1); };
  const tabs = [{ value: "", label: "All", count: totalVisible },
    ...ORGANIZATION_STATUSES.map((s) => ({ ...s, count: counts[s.value] ?? 0, highlight: s.value === "PendingApproval" }))];

  return (
    <ListPage>
      <ListPageHeader
        title={title}
        subtitle={subtitle}
        actions={<>
          <HeaderButton onClick={load} disabled={state.loading}>
            <RefreshCw className={`h-4 w-4 ${state.loading ? "animate-spin" : ""}`} aria-hidden="true" /> Refresh
          </HeaderButton>
          <HeaderButton onClick={exportCsv} disabled={exporting || !state.total}>
            {exporting ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Download className="h-4 w-4" aria-hidden="true" />} Export CSV
          </HeaderButton>
          <HeaderButton primary onClick={() => openEditor("add")}>
            <Plus className="h-4 w-4" aria-hidden="true" /> Add Organization
          </HeaderButton>
        </>}
      />

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-5">
        <KPI label="Organizations" value={totalVisible} icon={Building2} accent="blue" description="Excluding archived" onClick={() => showStatus("")} />
        <KPI label="Active" value={counts.Active ?? 0} icon={ShieldCheck} accent="green" onClick={() => showStatus("Active")} />
        <KPI label="Pending approval" value={counts.PendingApproval ?? 0} icon={Clock3} accent="orange" onClick={() => showStatus("PendingApproval")} />
        <KPI label="Suspended" value={counts.Suspended ?? 0} icon={Ban} accent="red" onClick={() => showStatus("Suspended")} />
        <KPI label="Archived" value={counts.Archived ?? 0} icon={Archive} accent="navy" onClick={() => showStatus("Archived")} />
      </div>

      <section className="overflow-hidden rounded-2xl border border-slate-200/70 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <ListTabs label="Filter by status" tabs={tabs} value={status} onChange={showStatus} className="border-b border-slate-100 px-4 pt-3 dark:border-slate-800" />
        <div className="space-y-4 p-4">
          <label className="relative block">
            <span className="sr-only">Search organizations</span>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-500" aria-hidden="true" />
            <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="Search name, code, email, phone, owner or city…"
              className={`${control} w-full pl-10`} />
          </label>
          <div className="flex flex-wrap items-end gap-3">
            <label className={filterLabel}>Type
              <select value={filters.type} onChange={(e) => setFilter("type", e.target.value)} className={`${control} mt-1 block`}>
                <option value="">All types</option>
                {ORGANIZATION_TYPES.map((t) => <option key={t} value={t}>{t}</option>)}
              </select>
            </label>
            <label className={filterLabel}>City
              <input value={cityInput} onChange={(e) => setCityInput(e.target.value)} placeholder="Any city" className={`${control} mt-1 block w-36`} />
            </label>
            <label className={filterLabel}>Registered from
              <input type="date" value={filters.createdFrom} onChange={(e) => setFilter("createdFrom", e.target.value)} className={`${control} mt-1 block`} />
            </label>
            <label className={filterLabel}>to
              <input type="date" value={filters.createdTo} min={filters.createdFrom || undefined} onChange={(e) => setFilter("createdTo", e.target.value)} className={`${control} mt-1 block`} />
            </label>
            <label className={filterLabel}>Sort by
              <select value={filters.sort} onChange={(e) => setFilter("sort", e.target.value)} className={`${control} mt-1 block`}>
                {SORTS.map((s) => <option key={s.value || "default"} value={s.value}>{s.label}</option>)}
              </select>
            </label>
            {hasFilters && (
              <button type="button" onClick={() => { setQuery(""); setCityInput(""); setFilters({ type: "", city: "", createdFrom: "", createdTo: "", sort: filters.sort }); setPage(1); }}
                className="h-11 rounded-xl px-3 text-[15px] font-semibold text-blue-600 hover:bg-blue-50 dark:hover:bg-blue-500/10">Clear filters</button>
            )}
          </div>
        </div>

        {state.error ? (
          <div role="alert" className="flex flex-col items-center gap-3 px-5 py-12 text-center">
            <AlertTriangle className="h-6 w-6 text-rose-500" />
            <p className="text-sm text-slate-600 dark:text-slate-300">{state.error}</p>
            <button type="button" onClick={load} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Try again</button>
          </div>
        ) : state.loading && !state.rows.length ? (
          <div className="flex items-center justify-center gap-2 px-5 py-12 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading organizations…</div>
        ) : !state.rows.length ? (
          <div className="flex flex-col items-center gap-2 px-5 py-12 text-center text-sm text-slate-500">
            <Building2 className="h-6 w-6 text-slate-400" />
            {hasFilters || status ? "No organizations match these filters." : "No organizations yet."}
          </div>
        ) : (
          <ListTable minWidth={1280} head={<>
            <ColumnHeader label="Institute" Icon={Building2} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="Type" Icon={FileText} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Owner" Icon={User} tone="text-blue-600 dark:text-blue-300" />
            <ColumnHeader label="Plan" Icon={Layers} tone="text-orange-500 dark:text-orange-300" />
            <ColumnHeader label="Students" Icon={GraduationCap} tone="text-emerald-600 dark:text-emerald-300" align="right" />
            <ColumnHeader label="Mentors" Icon={Users} tone="text-rose-600 dark:text-rose-300" align="right" />
            <ColumnHeader label="Courses" Icon={BookOpen} tone="text-blue-600 dark:text-blue-300" align="right" />
            <ColumnHeader label="Status" Icon={Activity} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="Registered" Icon={CalendarDays} tone="text-violet-600 dark:text-violet-300" />
            <ColumnHeader label="Actions" align="center" tone="text-[#0B1F4D] dark:text-slate-200" />
          </>}>
                {state.rows.map((org) => {
                  const meta = statusMeta(org.status);
                  const available = Object.entries(ORGANIZATION_ACTIONS).filter(([, a]) => a.from.includes(org.status) && !(a.onlyIfNotActivated && org.ownerActivated));
                  const detailsUrl = ROUTES.SUPER_ADMIN.ORGANIZATION_DETAILS.replace(":organizationId", String(org.organizationId));
                  return (
                    <tr key={org.organizationId} className="align-top text-slate-800 transition hover:bg-slate-50/70 dark:text-slate-100 dark:hover:bg-slate-800/30">
                      <td className="px-5 py-4">
                        <div className="flex items-start gap-3">
                          {org.logoUrl
                            ? <img src={org.logoUrl} alt="" loading="lazy" width={40} height={40} className="h-10 w-10 rounded-xl border object-cover dark:border-slate-700" />
                            : <span className="grid h-10 w-10 shrink-0 place-items-center rounded-xl bg-blue-50 text-sm font-bold text-blue-700 dark:bg-blue-500/10 dark:text-blue-300">{org.organizationName.slice(0, 2).toUpperCase()}</span>}
                          <div>
                            <button type="button" onClick={() => navigate(detailsUrl)} className="text-left font-bold text-[#0B1F4D] hover:text-blue-600 dark:text-white">{org.organizationName}</button>
                            <p className="mt-0.5 text-[13px] text-slate-500 dark:text-slate-400">
                              {org.organizationCode && <span className="font-mono">{org.organizationCode} · </span>}{org.email}{org.city ? ` · ${org.city}` : ""}
                            </p>
                          </div>
                        </div>
                      </td>
                      <td className="px-5 py-4">{org.organizationType || <span className="text-slate-400">—</span>}</td>
                      <td className="px-5 py-4">
                        {org.ownerName || "—"}
                        {org.phone && <p className="mt-0.5 text-[13px] text-slate-500 dark:text-slate-400">{org.phone}</p>}
                      </td>
                      <td className="px-5 py-4">
                        {org.planName || <span className="text-slate-400">No plan</span>}
                        {org.planExpiresAt && <p className="mt-0.5 whitespace-nowrap text-[13px] text-slate-500 dark:text-slate-400">until {formatDate(org.planExpiresAt)}</p>}
                      </td>
                      <td className="px-5 py-4 text-right tabular-nums">{org.students}</td>
                      <td className="px-5 py-4 text-right tabular-nums">{org.mentors}</td>
                      <td className="px-5 py-4 text-right tabular-nums">{org.courses}</td>
                      <td className="px-5 py-4">
                        <span className={`inline-flex whitespace-nowrap rounded-full px-3 py-1 text-[13px] font-bold ring-1 ${STATUS_TONE[meta.tone]}`} title={org.statusReason || undefined}>{meta.label}</span>
                        {org.statusReason && <p className="mt-1 max-w-[220px] text-xs leading-4 text-slate-500">{org.statusReason}</p>}
                        {org.status === "Active" && !org.ownerActivated && <p className="mt-1 text-xs text-amber-600">Owner hasn't set a password yet</p>}
                      </td>
                      <td className="whitespace-nowrap px-5 py-4">
                        <span className="inline-flex items-center gap-2"><CalendarDays className="h-4 w-4 text-slate-500" aria-hidden="true" />{formatDate(org.createdDate)}</span>
                      </td>
                      <td className="px-5 py-4">
                        <div className="flex flex-nowrap justify-center gap-1.5">
                          <button type="button" title="View" aria-label={`View ${org.organizationName}`} onClick={() => navigate(detailsUrl)}
                            className={`${iconButton} ${plainIcon}`}><Eye className="h-4 w-4" /></button>
                          {org.status !== "Archived" && (
                            <button type="button" title="Edit" aria-label={`Edit ${org.organizationName}`} onClick={() => openEditor("edit", org)}
                              className={`${iconButton} ${plainIcon}`}><Pencil className="h-4 w-4" /></button>
                          )}
                          {available.map(([kind, a]) => {
                            const Icon = a.icon;
                            const label = kind === "reactivate" && org.status === "Archived" ? "Restore" : a.label;
                            return (
                              <button key={kind} type="button" title={label} aria-label={`${label} ${org.organizationName}`} onClick={() => openAction(kind, org)}
                                className={`${iconButton} ${a.tone}`}><Icon className="h-4 w-4" /></button>
                            );
                          })}
                        </div>
                      </td>
                    </tr>
                  );
                })}
          </ListTable>
        )}

        <ListPager page={page} pageSize={PAGE_SIZE} total={state.total} loading={state.loading} onPage={setPage} noun="organizations" />
      </section>

      <OrganizationActionModal action={action} reason={reason} setReason={setReason} busy={busy} error={actionError}
        onCancel={() => !busy && setAction(null)} onConfirm={runAction} />

      <Modal
        open={Boolean(editor)}
        onClose={() => !busy && setEditor(null)}
        size="lg"
        bodyClassName="sm:!px-6 sm:!py-5"
        trapFocus
        ariaLabelledBy="org-editor-title"
        hero={
          <div className="flex shrink-0 items-start gap-4 border-b border-slate-200 px-5 py-4 dark:border-slate-700 sm:px-6">
            <span className="grid h-12 w-12 shrink-0 place-items-center rounded-full bg-blue-50 text-[#1E3A8A] dark:bg-blue-500/10 dark:text-blue-200" aria-hidden="true">
              <Landmark className="h-6 w-6" />
            </span>
            <div className="min-w-0 flex-1 pt-0.5">
              <h2 id="org-editor-title" className="truncate text-xl font-bold text-slate-900 dark:text-white">
                {editor?.mode === "edit" ? `Edit ${editor.org.organizationName}` : "Add Organization"}
              </h2>
              <p className="mt-0.5 text-sm text-slate-500 dark:text-slate-400">
                {editor?.mode === "edit"
                  ? "Changes are saved to the institute's profile and recorded in the audit log."
                  : "Fill in the details to register a new organization."}
              </p>
            </div>
            <button type="button" onClick={() => !busy && setEditor(null)} aria-label="Close" className="grid h-9 w-9 shrink-0 place-items-center rounded-full text-slate-500 transition hover:bg-slate-100 hover:text-slate-800 dark:hover:bg-slate-800">
              <X className="h-5 w-5" />
            </button>
          </div>
        }
        footer={
          <div className="flex flex-wrap items-center gap-2">
            <button type="button" onClick={resetEditor} disabled={busy}
              className="inline-flex h-10 items-center gap-2 rounded-lg bg-blue-50 px-4 text-sm font-bold text-[#1E3A8A] transition hover:bg-blue-100 disabled:opacity-60 dark:bg-blue-500/10 dark:text-blue-200">
              <RotateCcw className="h-4 w-4" aria-hidden="true" /> Reset
            </button>
            <span className="ml-auto flex gap-2">
              <button type="button" onClick={() => setEditor(null)} disabled={busy} className="h-10 rounded-lg border border-slate-300 px-5 text-sm font-bold text-slate-700 transition hover:bg-slate-50 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800">Cancel</button>
              <button type="button" onClick={submitEditor} disabled={busy} className="inline-flex h-10 items-center gap-2 rounded-lg bg-[#1E3A8A] px-5 text-sm font-bold text-white transition hover:bg-[#172f70] disabled:opacity-60">
                {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Check className="h-4 w-4" aria-hidden="true" />}{editor?.mode === "edit" ? "Save Changes" : "Create Organization"}
              </button>
            </span>
          </div>
        }
      >
        <OrganizationDetailsFields idPrefix="org-editor" value={form} onChange={setForm} errors={formErrors} extended />
        {editor?.mode === "add" && (
          <fieldset className="mt-5 space-y-3.5">
            <legend className="sr-only">Start as</legend>
            <FormSectionBar icon={Rocket} title="Start As" />
            <div className="grid gap-3 px-0.5 sm:grid-cols-2">
              {[
                ["Active", "Active", "The owner gets an email now to set a password and sign in.", MailCheck],
                ["PendingApproval", "Pending approval", "Saved to Approvals. No email is sent until you approve it.", Hourglass],
              ].map(([value, label, hint, Icon]) => {
                const on = initialStatusChoice === value;
                return (
                  <label key={value} className={`flex cursor-pointer items-start gap-3 rounded-lg border p-3.5 transition ${on ? "border-blue-500 bg-blue-50/70 ring-1 ring-blue-500 dark:bg-blue-500/10" : "border-slate-300 hover:border-slate-400 dark:border-slate-700"}`}>
                    <input type="radio" name="initial-status" value={value} checked={on} onChange={() => setInitialStatusChoice(value)} className="mt-1 h-4 w-4 accent-[#1E3A8A]" />
                    <span className="min-w-0">
                      <span className="flex items-center gap-1.5 text-sm font-bold text-slate-900 dark:text-white"><Icon className={`h-4 w-4 ${on ? "text-[#1E3A8A] dark:text-blue-300" : "text-slate-400"}`} aria-hidden="true" />{label}</span>
                      <span className="mt-0.5 block text-[13px] leading-snug text-slate-600 dark:text-slate-400">{hint}</span>
                    </span>
                  </label>
                );
              })}
            </div>
          </fieldset>
        )}
        {actionError && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{actionError}</p>}
      </Modal>
    </ListPage>
  );
}
