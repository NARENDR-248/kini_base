import { useCallback, useEffect, useRef, useState } from "react";
import { useParams } from "react-router-dom";
import toast from "react-hot-toast";
import {
  AlertTriangle, BookOpen, CalendarClock, ChevronLeft, ChevronRight, GitBranch, GraduationCap, ImagePlus, Layers3, Loader2,
  Pencil, RefreshCw, Search, Trash2, UserCog, Users,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import KPI from "@/components/common/KPI";
import OrganizationDetailsFields from "@shared/components/OrganizationDetailsFields";
import { ROUTES } from "@shared/constants/routeConstants";
import { lifecycleError, organizationToForm, superAdminOrganizationsApi, validateOrganization } from "@shared/services/organizationLifecycleApi";
import SuperAdminBackButton from "../components/SuperAdminBackButton";
import OrganizationActionModal from "../components/OrganizationActionModal";
import OrganizationYoupiCard from "../components/OrganizationYoupiCard";
import OrganizationWebsiteCard from "../components/OrganizationWebsiteCard";
import { ACTION_DONE, formatDate, ORGANIZATION_ACTIONS, runOrganizationAction, STATUS_TONE, statusMeta } from "../components/organizationActions";

const TABS = ["Overview", "Branches", "Students", "Mentors", "Employees", "Courses", "Batches", "Subscription", "Online UPI", "Website", "Activity"];
const TAB_PAGE_SIZE = 15;
const dash = "—";

const yesNo = (value, yes = "Active", no = "Inactive") => (
  <span className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${value ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>
    {value ? yes : no}
  </span>
);
const pill = (text) => <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-bold text-slate-700 dark:bg-slate-800 dark:text-slate-200">{text || dash}</span>;
const money = (value) => (value == null ? dash : `₹${Number(value).toLocaleString("en-IN")}`);

/** Columns per tab; fields match the backend's tab projections (no secrets are ever returned). */
const COLUMNS = {
  branches: [
    { label: "Branch", render: (r) => <span className="font-semibold">{r.branchName}</span> },
    { label: "Location", render: (r) => r.location || dash },
    { label: "Status", render: (r) => yesNo(r.status) },
    { label: "Created", render: (r) => formatDate(r.createdDate) },
  ],
  students: [
    { label: "Student", render: (r) => <><p className="font-semibold">{r.name}</p><p className="text-xs text-slate-500">{r.email}</p></> },
    { label: "Phone", render: (r) => r.phone || dash },
    { label: "Course", render: (r) => r.courseName || dash },
    { label: "Batch", render: (r) => r.batchName || dash },
    { label: "Attendance", align: "right", render: (r) => `${Number(r.attendance || 0).toFixed(0)}%` },
    { label: "Status", render: (r) => pill(r.status) },
  ],
  mentors: [
    { label: "Mentor", render: (r) => <><p className="font-semibold">{r.name}</p><p className="text-xs text-slate-500">{r.email}</p></> },
    { label: "Phone", render: (r) => r.phone || dash },
    { label: "Batches", align: "right", render: (r) => r.batches },
    { label: "Status", render: (r) => yesNo(r.active) },
    { label: "Joined", render: (r) => formatDate(r.createdDate) },
  ],
  employees: [
    { label: "Employee", render: (r) => <><p className="font-semibold">{r.name}</p><p className="text-xs text-slate-500">{r.email}</p></> },
    { label: "Role", render: (r) => r.role || dash },
    { label: "Type", render: (r) => r.employeeType || dash },
    { label: "Phone", render: (r) => r.phone || dash },
    { label: "Status", render: (r) => pill(r.status) },
  ],
  courses: [
    { label: "Course", render: (r) => <><p className="font-semibold">{r.courseName}</p><p className="font-mono text-xs text-slate-500">{r.courseCode}</p></> },
    { label: "Level", render: (r) => r.level || dash },
    { label: "Duration", render: (r) => r.duration || dash },
    { label: "Price", align: "right", render: (r) => money(r.price) },
    { label: "Batches", align: "right", render: (r) => r.batches },
    { label: "Students", align: "right", render: (r) => r.students },
    { label: "Visibility", render: (r) => (r.isArchived ? pill("Archived") : yesNo(r.isPublic, "Public", "Private")) },
  ],
  batches: [
    { label: "Batch", render: (r) => <><p className="font-semibold">{r.batchName}</p><p className="text-xs text-slate-500">{r.courseName}</p></> },
    { label: "Mentor", render: (r) => r.mentorName?.trim() || dash },
    { label: "Type", render: (r) => r.batchType },
    { label: "Dates", render: (r) => `${formatDate(r.startDate)} – ${formatDate(r.endDate)}` },
    { label: "Students", align: "right", render: (r) => `${r.students} / ${r.capacity}` },
    { label: "Status", render: (r) => pill(r.status) },
  ],
};

const ACTION_LABEL = {
  "Organization.Applied": "Applied to join", "Organization.Created": "Added by Super Admin", "Organization.Approved": "Approved",
  "Organization.Rejected": "Rejected", "Organization.Suspended": "Suspended", "Organization.Reactivated": "Reactivated",
  "Organization.Restored": "Restored from archive", "Organization.Archived": "Archived", "Organization.Updated": "Profile edited",
  "Organization.ActivationResent": "Activation link resent", "Organization.OwnerActivated": "Owner set password",
  "Organization.LogoChanged": "Logo changed", "Organization.LogoRemoved": "Logo removed",
};

const Card = ({ title, action, children }) => (
  <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
    <div className="mb-4 flex items-center justify-between gap-3">
      <h2 className="text-base font-bold text-slate-900 dark:text-white">{title}</h2>
      {action}
    </div>
    {children}
  </section>
);

const Field = ({ label, children }) => (
  <div className="rounded-xl bg-slate-50 px-4 py-3 dark:bg-slate-800/50">
    <p className="text-[11px] font-bold uppercase tracking-wide text-slate-500">{label}</p>
    <div className="mt-1 break-words text-sm font-medium text-slate-900 dark:text-slate-100">{children || dash}</div>
  </div>
);

const ErrorBox = ({ message, onRetry }) => (
  <div role="alert" className="flex flex-col items-center gap-3 px-5 py-12 text-center">
    <AlertTriangle className="h-6 w-6 text-rose-500" />
    <p className="text-sm text-slate-600 dark:text-slate-300">{message}</p>
    {onRetry && <button type="button" onClick={onRetry} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Try again</button>}
  </div>
);

/** Paged, searchable table for one details tab. */
function TabTable({ organizationId, tab }) {
  const [query, setQuery] = useState("");
  const [search, setSearch] = useState("");
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", rows: [], total: 0 });

  useEffect(() => {
    const timer = window.setTimeout(() => { setSearch(query.trim()); setPage(1); }, 350);
    return () => window.clearTimeout(timer);
  }, [query]);

  const load = useCallback(async () => {
    setState((s) => ({ ...s, loading: true, error: "" }));
    try {
      const result = await superAdminOrganizationsApi.tab(organizationId, tab, { search: search || undefined, page, pageSize: TAB_PAGE_SIZE });
      setState({ loading: false, error: "", rows: result?.data ?? [], total: Number(result?.totalRecords) || 0 });
    } catch (error) {
      setState((s) => ({ ...s, loading: false, error: lifecycleError(error, `The ${tab} could not be loaded.`).message }));
    }
  }, [organizationId, tab, search, page]);

  useEffect(() => {
    // Fetch on tab, search or page change.
    load();
  }, [load]);

  const columns = COLUMNS[tab];
  const pages = Math.max(1, Math.ceil(state.total / TAB_PAGE_SIZE));

  return (
    <section className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-slate-100 p-4 dark:border-slate-800">
        <p className="text-sm font-semibold text-slate-700 dark:text-slate-200">{state.total} {tab}</p>
        <div className="flex min-w-[220px] items-center gap-2 rounded-xl border px-3 py-2 dark:border-slate-700">
          <Search className="h-4 w-4 text-slate-400" />
          <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder={`Search ${tab}…`} aria-label={`Search ${tab}`} className="w-full bg-transparent text-sm outline-none" />
        </div>
      </div>
      {state.error ? <ErrorBox message={state.error} onRetry={load} /> : state.loading && !state.rows.length ? (
        <div className="flex items-center justify-center gap-2 px-5 py-12 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading…</div>
      ) : !state.rows.length ? (
        <p className="px-5 py-12 text-center text-sm text-slate-500">{search ? `No ${tab} match “${search}”.` : `This organization has no ${tab} yet.`}</p>
      ) : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[720px] text-left text-sm">
            <thead className="bg-slate-50 text-[11px] font-bold uppercase tracking-wide text-slate-500 dark:bg-slate-800/60">
              <tr>{columns.map((c) => <th key={c.label} className={`px-4 py-3 ${c.align === "right" ? "text-right" : ""}`}>{c.label}</th>)}</tr>
            </thead>
            <tbody className="divide-y divide-slate-100 text-slate-700 dark:divide-slate-800 dark:text-slate-300">
              {state.rows.map((row, i) => (
                <tr key={i}>{columns.map((c) => <td key={c.label} className={`px-4 py-3 ${c.align === "right" ? "text-right tabular-nums" : ""}`}>{c.render(row)}</td>)}</tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {state.total > TAB_PAGE_SIZE && (
        <footer className="flex items-center justify-between border-t border-slate-100 px-5 py-3 text-sm dark:border-slate-800">
          <span className="text-slate-500">Page {page} of {pages}</span>
          <div className="flex gap-2">
            <button type="button" onClick={() => setPage((p) => Math.max(1, p - 1))} disabled={page <= 1 || state.loading} className="inline-flex items-center gap-1 rounded-lg border px-3 py-1.5 font-semibold disabled:opacity-40 dark:border-slate-700"><ChevronLeft className="h-4 w-4" /> Previous</button>
            <button type="button" onClick={() => setPage((p) => Math.min(pages, p + 1))} disabled={page >= pages || state.loading} className="inline-flex items-center gap-1 rounded-lg border px-3 py-1.5 font-semibold disabled:opacity-40 dark:border-slate-700">Next <ChevronRight className="h-4 w-4" /></button>
          </div>
        </footer>
      )}
    </section>
  );
}

/** Lifecycle history from the platform audit log; doubles as the approval history. */
function ActivityTimeline({ organizationId, refreshKey }) {
  const [page, setPage] = useState(1);
  const [state, setState] = useState({ loading: true, error: "", rows: [], total: 0 });

  const load = useCallback(async () => {
    setState((s) => ({ ...s, loading: true, error: "" }));
    try {
      const result = await superAdminOrganizationsApi.activity(organizationId, { page, pageSize: 20 });
      setState({ loading: false, error: "", rows: result?.data ?? [], total: Number(result?.totalRecords) || 0 });
    } catch (error) {
      setState((s) => ({ ...s, loading: false, error: lifecycleError(error, "Activity could not be loaded.").message }));
    }
  }, [organizationId, page]);

  useEffect(() => {
    // Reload after an action on this page (refreshKey) or a page change.
    load();
  }, [load, refreshKey]);

  if (state.error) return <Card title="Activity"><ErrorBox message={state.error} onRetry={load} /></Card>;
  return (
    <Card title="Activity & approval history">
      {state.loading && !state.rows.length ? (
        <div className="flex items-center gap-2 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading…</div>
      ) : !state.rows.length ? (
        <p className="text-sm text-slate-500">No recorded activity yet.</p>
      ) : (
        <ol className="relative space-y-4 border-l border-slate-200 pl-5 dark:border-slate-700">
          {state.rows.map((item) => (
            <li key={item.id}>
              <span className="absolute -left-[5px] mt-1.5 h-2.5 w-2.5 rounded-full bg-blue-500 ring-4 ring-white dark:ring-slate-900" />
              <p className="text-sm font-semibold text-slate-900 dark:text-white">{ACTION_LABEL[item.action] ?? item.action}</p>
              {item.details && <p className="text-sm text-slate-600 dark:text-slate-300">{item.details}</p>}
              <p className="text-xs text-slate-500">
                {new Date(String(item.createdAt).endsWith("Z") ? item.createdAt : `${item.createdAt}Z`).toLocaleString("en-IN")}
                {" · "}{item.actorType === "SuperAdmin" ? "Super Admin" : item.actorType}{item.actorEmail ? ` (${item.actorEmail})` : ""}
              </p>
            </li>
          ))}
        </ol>
      )}
      {state.total > 20 && (
        <div className="mt-4 flex justify-end gap-2 text-sm">
          <button type="button" onClick={() => setPage((p) => Math.max(1, p - 1))} disabled={page <= 1} className="rounded-lg border px-3 py-1.5 font-semibold disabled:opacity-40 dark:border-slate-700">Newer</button>
          <button type="button" onClick={() => setPage((p) => p + 1)} disabled={page * 20 >= state.total} className="rounded-lg border px-3 py-1.5 font-semibold disabled:opacity-40 dark:border-slate-700">Older</button>
        </div>
      )}
    </Card>
  );
}

export default function SuperAdminOrganizationDetails() {
  const { organizationId } = useParams();
  const [tab, setTab] = useState("Overview");
  const [org, setOrg] = useState(null);
  const [stats, setStats] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [refreshKey, setRefreshKey] = useState(0);
  const [action, setAction] = useState(null);
  const [reason, setReason] = useState("");
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState("");
  const [editing, setEditing] = useState(false);
  const [form, setForm] = useState(null);
  const [formErrors, setFormErrors] = useState({});
  const [logoBusy, setLogoBusy] = useState(false);
  const fileInput = useRef(null);

  // Loading starts true; reload() sets it again for later refreshes.
  const load = useCallback(() => Promise.all([
    superAdminOrganizationsApi.get(organizationId),
    superAdminOrganizationsApi.statistics(organizationId),
  ]).then(([profile, statistics]) => {
    setOrg(profile);
    setStats(statistics);
    setError("");
    setLoading(false);
  }, (e) => {
    setError(e?.response?.status === 404 ? "This organization doesn't exist." : lifecycleError(e, "The organization could not be loaded.").message);
    setLoading(false);
  }), [organizationId]);

  useEffect(() => {
    // Fetch when the organization id changes.
    load();
  }, [load]);

  const reload = () => { setLoading(true); load(); };
  const afterChange = () => { setRefreshKey((k) => k + 1); reload(); };

  const runAction = async () => {
    if (!action || busy) return;
    if (ORGANIZATION_ACTIONS[action.kind].needsReason && reason.trim().length < 5) { setActionError("Give a reason of at least 5 characters."); return; }
    setBusy(true);
    setActionError("");
    try {
      await runOrganizationAction(action.kind, org.organizationId, reason.trim());
      toast.success(ACTION_DONE[action.kind](org.organizationName));
      setAction(null);
      afterChange();
    } catch (e) {
      setActionError(lifecycleError(e).message);
    } finally {
      setBusy(false);
    }
  };

  const saveEdit = async () => {
    const found = validateOrganization(form);
    setFormErrors(found);
    if (Object.keys(found).length || busy) return;
    setBusy(true);
    setActionError("");
    try {
      await superAdminOrganizationsApi.update(org.organizationId, form);
      toast.success("Organization updated");
      setEditing(false);
      afterChange();
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The changes could not be saved.");
      setFormErrors(fieldErrors);
      setActionError(message);
    } finally {
      setBusy(false);
    }
  };

  const uploadLogo = async (file) => {
    if (!file) return;
    if (!["image/png", "image/jpeg", "image/webp"].includes(file.type)) { toast.error("Only PNG, JPG or WebP images are allowed."); return; }
    if (file.size > 2 * 1024 * 1024) { toast.error("Logo must be 2 MB or smaller."); return; }
    setLogoBusy(true);
    try {
      await superAdminOrganizationsApi.uploadLogo(org.organizationId, file);
      toast.success("Logo updated");
      afterChange();
    } catch (e) {
      toast.error(lifecycleError(e, "The logo could not be uploaded.").message);
    } finally {
      setLogoBusy(false);
      if (fileInput.current) fileInput.current.value = "";
    }
  };

  const removeLogo = async () => {
    setLogoBusy(true);
    try {
      await superAdminOrganizationsApi.removeLogo(org.organizationId);
      toast.success("Logo removed");
      afterChange();
    } catch (e) {
      toast.error(lifecycleError(e, "The logo could not be removed.").message);
    } finally {
      setLogoBusy(false);
    }
  };

  if (loading && !org) {
    return <div className="flex items-center justify-center gap-2 p-16 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Loading organization…</div>;
  }
  if (error && !org) {
    return (
      <div className="space-y-3 p-4">
        <SuperAdminBackButton fallback={ROUTES.SUPER_ADMIN.ORGANIZATIONS} label="Organizations" />
        <section className="rounded-2xl border bg-white dark:border-slate-800 dark:bg-slate-900"><ErrorBox message={error} onRetry={reload} /></section>
      </div>
    );
  }

  const meta = statusMeta(org.status);
  const available = Object.entries(ORGANIZATION_ACTIONS).filter(([, a]) => a.from.includes(org.status) && !(a.onlyIfNotActivated && org.ownerActivated));
  const tabKey = tab.toLowerCase();

  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <div className="flex items-center justify-between gap-2">
        <SuperAdminBackButton fallback={ROUTES.SUPER_ADMIN.ORGANIZATIONS} label="Organizations" />
        <button type="button" onClick={afterChange} disabled={loading} className="inline-flex h-10 items-center gap-2 rounded-xl border bg-white px-3 text-sm font-bold disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900">
          <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} /> Refresh
        </button>
      </div>

      <section className="rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-start gap-4">
          <div className="relative">
            {org.logoUrl
              ? <img src={org.logoUrl} alt={`${org.organizationName} logo`} width={72} height={72} className="h-[72px] w-[72px] rounded-2xl border object-cover dark:border-slate-700" />
              : <span className="grid h-[72px] w-[72px] place-items-center rounded-2xl bg-blue-50 text-xl font-bold text-blue-700 dark:bg-blue-500/10 dark:text-blue-300">{org.organizationName.slice(0, 2).toUpperCase()}</span>}
            {logoBusy && <span className="absolute inset-0 grid place-items-center rounded-2xl bg-white/70 dark:bg-slate-900/70"><Loader2 className="h-5 w-5 animate-spin" /></span>}
          </div>
          <div className="min-w-0 flex-1">
            <div className="flex flex-wrap items-center gap-2">
              <h1 className="text-xl font-bold text-slate-900 dark:text-white">{org.organizationName}</h1>
              <span className={`inline-flex rounded-full px-2.5 py-1 text-[11px] font-bold ring-1 ${STATUS_TONE[meta.tone]}`}>{meta.label}</span>
            </div>
            <p className="mt-1 text-sm text-slate-500">
              {org.organizationCode && <span className="font-mono">{org.organizationCode} · </span>}
              {org.organizationType || org.industry}{org.city ? ` · ${org.city}` : ""}{org.state ? `, ${org.state}` : ""}
            </p>
            {org.statusReason && <p className="mt-2 rounded-lg bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">Reason: {org.statusReason}</p>}
            {org.status === "Active" && !org.ownerActivated && <p className="mt-2 text-sm text-amber-600">The owner hasn't set a password yet.</p>}
            <div className="mt-3 flex flex-wrap gap-2 text-xs">
              <input ref={fileInput} type="file" accept="image/png,image/jpeg,image/webp" className="hidden" onChange={(e) => uploadLogo(e.target.files?.[0])} />
              <button type="button" onClick={() => fileInput.current?.click()} disabled={logoBusy} className="inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1.5 font-semibold disabled:opacity-50 dark:border-slate-700">
                <ImagePlus className="h-3.5 w-3.5" /> {org.logoUrl ? "Change logo" : "Upload logo"}
              </button>
              {org.logoUrl && (
                <button type="button" onClick={removeLogo} disabled={logoBusy} className="inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1.5 font-semibold text-rose-600 disabled:opacity-50 dark:border-slate-700">
                  <Trash2 className="h-3.5 w-3.5" /> Remove
                </button>
              )}
            </div>
          </div>
          <div className="flex flex-wrap gap-2">
            {org.status !== "Archived" && (
              <button type="button" onClick={() => { setForm(organizationToForm(org)); setFormErrors({}); setActionError(""); setEditing(true); }}
                className="inline-flex items-center gap-2 rounded-xl border px-3 py-2 text-sm font-bold dark:border-slate-700"><Pencil className="h-4 w-4" /> Edit</button>
            )}
            {available.map(([kind, a]) => {
              const Icon = a.icon;
              const label = kind === "reactivate" && org.status === "Archived" ? "Restore" : a.label;
              return (
                <button key={kind} type="button" onClick={() => { setAction({ kind, org }); setReason(""); setActionError(""); }}
                  className={`inline-flex items-center gap-2 rounded-xl border px-3 py-2 text-sm font-bold dark:border-slate-700 ${a.tone}`}>
                  <Icon className="h-4 w-4" /> {label}
                </button>
              );
            })}
          </div>
        </div>
      </section>

      <div className="grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6">
        <KPI label="Students" value={stats?.students ?? 0} description={`${stats?.activeStudents ?? 0} active`} icon={GraduationCap} accent="blue" onClick={() => setTab("Students")} />
        <KPI label="Mentors" value={stats?.mentors ?? 0} description={`${stats?.activeMentors ?? 0} active`} icon={UserCog} accent="purple" onClick={() => setTab("Mentors")} />
        <KPI label="Employees" value={stats?.employees ?? 0} description={`${stats?.activeEmployees ?? 0} active`} icon={Users} accent="cyan" onClick={() => setTab("Employees")} />
        <KPI label="Courses" value={stats?.courses ?? 0} description={`${stats?.publicCourses ?? 0} public`} icon={BookOpen} accent="green" onClick={() => setTab("Courses")} />
        <KPI label="Batches" value={stats?.batches ?? 0} description={`${stats?.activeBatches ?? 0} running`} icon={Layers3} accent="orange" onClick={() => setTab("Batches")} />
        <KPI label="Branches" value={stats?.branches ?? 0} description={`${stats?.departments ?? 0} departments`} icon={GitBranch} accent="teal" onClick={() => setTab("Branches")} />
      </div>

      <div role="tablist" aria-label="Organization sections" className="flex gap-1 overflow-x-auto rounded-2xl border border-slate-200 bg-white p-1.5 dark:border-slate-800 dark:bg-slate-900">
        {TABS.map((t) => (
          <button key={t} role="tab" aria-selected={tab === t} type="button" onClick={() => setTab(t)}
            className={`whitespace-nowrap rounded-xl px-3.5 py-2 text-sm font-bold transition ${tab === t ? "bg-slate-900 text-white dark:bg-white dark:text-slate-900" : "text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"}`}>
            {t}
          </button>
        ))}
      </div>

      {tab === "Overview" && (
        <div className="grid gap-3 xl:grid-cols-3">
          <div className="xl:col-span-2">
            <Card title="Profile">
              <div className="grid gap-2 sm:grid-cols-2">
                <Field label="Owner">{org.ownerName}</Field>
                <Field label="Official email">{org.email}</Field>
                <Field label="Phone">{org.phone}</Field>
                <Field label="Alternate phone">{org.alternatePhone}</Field>
                <Field label="Website">{org.website ? <a href={org.website} target="_blank" rel="noopener noreferrer" className="text-blue-600 hover:underline">{org.website}</a> : null}</Field>
                <Field label="GST number">{org.gstNumber}</Field>
                <Field label="Type">{org.organizationType}</Field>
                <Field label="Industry">{org.industry}</Field>
                <div className="sm:col-span-2"><Field label="Address">{[org.address, org.city, org.state, org.pinCode, org.country].filter(Boolean).join(", ")}</Field></div>
                <Field label="Time zone">{org.timeZone}</Field>
                <Field label="Currency">{org.currency}</Field>
                {org.description && <div className="sm:col-span-2"><Field label="Description">{org.description}</Field></div>}
              </div>
            </Card>
          </div>
          <Card title="Lifecycle">
            <div className="grid gap-2">
              <Field label="Registered">{formatDate(org.createdDate)}</Field>
              <Field label="Approved">{org.approvedAt ? formatDate(org.approvedAt) : null}</Field>
              <Field label="Status changed">{org.statusChangedAt ? formatDate(org.statusChangedAt) : null}</Field>
              {org.archivedAt && <Field label="Archived">{formatDate(org.archivedAt)}</Field>}
              <Field label="Owner sign-in">{org.ownerActivated ? "Password set" : "Waiting for activation"}{org.hasGoogleSignIn ? " · Google linked" : ""}</Field>
              <Field label="Last activity">{stats?.lastActivityAt ? formatDate(stats.lastActivityAt) : null}</Field>
            </div>
          </Card>
        </div>
      )}

      {COLUMNS[tabKey] && <TabTable key={tabKey} organizationId={organizationId} tab={tabKey} />}

      {tab === "Subscription" && (
        <Card title="Subscription">
          {stats?.planName ? (
            <div className="grid gap-2 sm:grid-cols-3">
              <Field label="Plan">{stats.planName}</Field>
              <Field label="Expires">{formatDate(stats.planExpiresAt)}</Field>
              <Field label="State">{yesNo(stats.planActive, "Active", "Expired")}</Field>
            </div>
          ) : (
            <div className="flex items-center gap-3 rounded-xl bg-slate-50 p-4 text-sm text-slate-600 dark:bg-slate-800/50 dark:text-slate-300">
              <CalendarClock className="h-5 w-5 text-slate-400" /> This organization has no subscription plan yet.
            </div>
          )}
          <p className="mt-3 text-xs text-slate-500">Plan changes, invoices and platform payments arrive with subscription billing.</p>
        </Card>
      )}

      {tab === "Online UPI" && <OrganizationYoupiCard organizationId={organizationId} />}
      {tab === "Website" && <OrganizationWebsiteCard organizationId={organizationId} />}

      {tab === "Activity" && <ActivityTimeline organizationId={organizationId} refreshKey={refreshKey} />}

      <OrganizationActionModal action={action} reason={reason} setReason={setReason} busy={busy} error={actionError}
        onCancel={() => !busy && setAction(null)} onConfirm={runAction} />

      <Modal
        open={editing}
        onClose={() => !busy && setEditing(false)}
        size="lg"
        title={`Edit ${org.organizationName}`}
        description="Changes are saved to the institute's profile and recorded in the audit log."
        footer={
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => setEditing(false)} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
            <button type="button" onClick={saveEdit} disabled={busy} className="inline-flex items-center gap-2 rounded-xl bg-blue-600 px-4 py-2 text-sm font-bold text-white hover:bg-blue-700 disabled:opacity-60">
              {busy && <Loader2 className="h-4 w-4 animate-spin" />}Save changes
            </button>
          </div>
        }
      >
        {form && <OrganizationDetailsFields idPrefix="org-edit" value={form} onChange={setForm} errors={formErrors} extended />}
        {actionError && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{actionError}</p>}
      </Modal>

    </div>
  );
}
