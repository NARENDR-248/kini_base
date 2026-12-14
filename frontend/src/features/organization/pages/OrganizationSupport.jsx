import { useCallback, useEffect, useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import toast from "react-hot-toast";
import { FileText, LifeBuoy, Loader2, Paperclip, Plus, RefreshCw, X } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import Modal from "@shared/components/Modal";
import { Card, EmptyPanel, ErrorPanel, LoadingPanel, Pager, StatusPill } from "@shared/components/billing/BillingUi";
import { operationsError, organizationSupportApi } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { ALLOWED_UPLOAD, bytes, MODULES, TICKET_PRIORITY, TICKET_STATUS, uploadError } from "@shared/utils/operationsFormat";

const PAGE_SIZE = 20;

/** The institute's own help requests to Kini EduHub. Works even if the subscription has lapsed. */
export default function OrganizationSupport() {
  const [page, setPage] = useState(1);
  const [status, setStatus] = useState("");
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [options, setOptions] = useState(null);
  const [creating, setCreating] = useState(false);
  const navigate = useNavigate();

  const load = useCallback(() => organizationSupportApi.list({ page, pageSize: PAGE_SIZE, status }).then(
    (data) => setState({ loading: false, error: "", data }),
    (e) => setState({ loading: false, error: operationsError(e, "Your tickets could not be loaded.").message, data: null })), [page, status]);

  useEffect(() => {
    // Reload when the page or filter changes.
    load();
  }, [load]);

  useEffect(() => {
    organizationSupportApi.options().then(setOptions, () => setOptions(null));
  }, []);

  const rows = state.data?.data ?? [];
  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="Support" subtitle="Ask the Kini EduHub team for help. You'll get replies here and by email."
        actions={<div className="flex gap-2">
          <button type="button" onClick={load} className="inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold dark:border-slate-700 dark:bg-slate-900"><RefreshCw className="h-4 w-4" /> Refresh</button>
          <button type="button" onClick={() => setCreating(true)} disabled={!options} className="inline-flex items-center gap-2 rounded-xl bg-orange-500 px-4 py-2.5 text-sm font-bold text-white disabled:opacity-60"><Plus className="h-4 w-4" /> New ticket</button>
        </div>} />
      <Card className="!p-0">
        <div className="flex flex-wrap items-center gap-2 border-b border-slate-100 p-4 dark:border-slate-800">
          <label className="text-sm">
            <span className="sr-only">Status</span>
            <select value={status} onChange={(e) => { setPage(1); setStatus(e.target.value); }} aria-label="Status"
              className="h-10 rounded-xl border border-slate-300 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950">
              <option value="">All tickets</option>
              <option value="open">Open tickets</option>
              {Object.entries(TICKET_STATUS).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
            </select>
          </label>
        </div>
        {state.error ? <ErrorPanel message={state.error} onRetry={load} /> : state.loading ? <LoadingPanel /> : rows.length === 0 ? (
          <EmptyPanel title="No tickets yet" text="Create a ticket if something isn't working or you need help with Kini EduHub."
            action={<button type="button" onClick={() => setCreating(true)} disabled={!options} className="mt-2 inline-flex items-center gap-2 rounded-xl bg-orange-500 px-4 py-2 text-sm font-bold text-white"><LifeBuoy className="h-4 w-4" /> Create a ticket</button>} />
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full min-w-[760px] text-left text-sm">
              <thead className="bg-slate-50 text-[11px] font-bold uppercase tracking-wide text-slate-500 dark:bg-slate-800/60">
                <tr>{["Ticket", "Subject", "Category", "Priority", "Created", "Last updated", "Status"].map((h) => <th key={h} className="px-4 py-3">{h}</th>)}</tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                {rows.map((t) => (
                  <tr key={t.ticketId} className="cursor-pointer hover:bg-slate-50/60 dark:hover:bg-slate-800/30" onClick={() => navigate(`/organization/support/${t.ticketId}`)}>
                    <td className="px-4 py-3 font-mono text-xs font-semibold"><Link to={`/organization/support/${t.ticketId}`} className="text-blue-600 hover:underline" onClick={(e) => e.stopPropagation()}>{t.ticketNumber}</Link></td>
                    <td className="max-w-[280px] truncate px-4 py-3">{t.subject}</td>
                    <td className="px-4 py-3">{t.category}</td>
                    <td className="px-4 py-3"><StatusPill value={t.priority} map={TICKET_PRIORITY} /></td>
                    <td className="whitespace-nowrap px-4 py-3">{formatDateTime(t.createdAt)}</td>
                    <td className="whitespace-nowrap px-4 py-3">{formatDateTime(t.updatedAt)}</td>
                    <td className="px-4 py-3"><StatusPill value={t.status} map={TICKET_STATUS} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        <Pager page={page} pageSize={PAGE_SIZE} total={state.data?.totalRecords ?? 0} onPage={setPage} />
      </Card>
      {creating && options && <CreateTicketDialog options={options} onClose={() => setCreating(false)}
        onCreated={(t) => { setCreating(false); toast.success(`Ticket ${t.ticketNumber} created. We'll reply here and by email.`); navigate(`/organization/support/${t.ticketId}`); }} />}
    </div>
  );
}

function CreateTicketDialog({ options, onClose, onCreated }) {
  const [form, setForm] = useState({ subject: "", category: "", priority: options.defaultPriority || "Medium", relatedModule: "", contactEmail: "", description: "" });
  const [files, setFiles] = useState([]);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const set = (k, v) => setForm((f) => ({ ...f, [k]: v }));

  const validate = () => {
    const e = {};
    if (form.subject.trim().length < 5) e.subject = "Write a subject of at least 5 characters.";
    if (!form.category) e.category = "Choose a category.";
    if (!form.relatedModule) e.relatedModule = "Choose the related module.";
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.contactEmail.trim())) e.contactEmail = "Enter a valid email address.";
    if (form.description.trim().length < 10) e.description = "Describe the problem in at least 10 characters.";
    return e;
  };

  const submit = async () => {
    const e = validate();
    setErrors(e);
    if (Object.keys(e).length) return;
    setBusy(true);
    try {
      onCreated(await organizationSupportApi.create(form, files));
    } catch (err) {
      const d = operationsError(err, "The ticket could not be created.");
      setErrors({ ...(d.fieldErrors || {}), form: d.message });
    } finally {
      setBusy(false);
    }
  };

  const addFiles = (list) => {
    const picked = Array.from(list || []);
    const problem = picked.map((f) => uploadError(f, options.maxAttachmentMb)).find(Boolean);
    if (problem) { setErrors((x) => ({ ...x, attachments: problem })); return; }
    if (files.length + picked.length > options.maxFiles) { setErrors((x) => ({ ...x, attachments: `Attach at most ${options.maxFiles} files.` })); return; }
    setErrors((x) => ({ ...x, attachments: undefined }));
    setFiles((f) => [...f, ...picked]);
  };

  const input = "h-10 w-full rounded-xl border border-slate-300 px-3 text-sm dark:border-slate-700 dark:bg-slate-950";
  const err = (k) => (errors[k] ? <span className="mt-1 block text-xs text-rose-600">{errors[k]}</span> : null);
  return (
    <Modal open onClose={() => !busy && onClose()} title="New support ticket" description="Tell us what's wrong. Don't include passwords or card numbers."
      footer={<div className="flex justify-end gap-2">
        <button type="button" onClick={onClose} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
        <button type="button" onClick={submit} disabled={busy} className="inline-flex items-center gap-2 rounded-xl bg-orange-500 px-4 py-2 text-sm font-bold text-white disabled:opacity-60">{busy && <Loader2 className="h-4 w-4 animate-spin" />}Create ticket</button>
      </div>}>
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="block text-sm sm:col-span-2"><span className="mb-1 block text-xs font-bold">Subject *</span>
          <input value={form.subject} maxLength={200} onChange={(e) => set("subject", e.target.value)} className={input} />{err("subject")}</label>
        <label className="block text-sm"><span className="mb-1 block text-xs font-bold">Category *</span>
          <select value={form.category} onChange={(e) => set("category", e.target.value)} className={input}>
            <option value="">Choose…</option>{options.categories.map((c) => <option key={c} value={c}>{c}</option>)}
          </select>{err("category")}</label>
        <label className="block text-sm"><span className="mb-1 block text-xs font-bold">Priority *</span>
          <select value={form.priority} onChange={(e) => set("priority", e.target.value)} className={input}>
            {options.priorities.map((p) => <option key={p} value={p}>{p}</option>)}
          </select>{err("priority")}</label>
        <label className="block text-sm"><span className="mb-1 block text-xs font-bold">Related module *</span>
          <select value={form.relatedModule} onChange={(e) => set("relatedModule", e.target.value)} className={input}>
            <option value="">Choose…</option>{MODULES.map((m) => <option key={m} value={m}>{m}</option>)}
          </select>{err("relatedModule")}</label>
        <label className="block text-sm"><span className="mb-1 block text-xs font-bold">Contact email *</span>
          <input type="email" value={form.contactEmail} maxLength={150} onChange={(e) => set("contactEmail", e.target.value)} className={input} />{err("contactEmail")}</label>
        <label className="block text-sm sm:col-span-2"><span className="mb-1 block text-xs font-bold">Description *</span>
          <textarea rows={5} maxLength={8000} value={form.description} onChange={(e) => set("description", e.target.value)}
            placeholder="What happened, what you expected, and the steps to see the problem."
            className="w-full rounded-xl border border-slate-300 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950" />{err("description")}</label>
        <div className="sm:col-span-2">
          <span className="mb-1 block text-xs font-bold">Attachments (optional)</span>
          <label className="inline-flex cursor-pointer items-center gap-2 rounded-xl border border-dashed border-slate-300 px-3 py-2 text-sm font-semibold text-slate-600 dark:border-slate-700 dark:text-slate-300">
            <Paperclip className="h-4 w-4" /> Add files (PDF, PNG, JPG · up to {options.maxAttachmentMb} MB each)
            <input type="file" multiple accept={ALLOWED_UPLOAD} className="hidden" onChange={(e) => { addFiles(e.target.files); e.target.value = ""; }} />
          </label>
          {files.length > 0 && <ul className="mt-2 flex flex-wrap gap-2">{files.map((f, i) => (
            <li key={`${f.name}-${i}`} className="inline-flex items-center gap-1.5 rounded-lg bg-slate-100 px-2 py-1 text-xs dark:bg-slate-800"><FileText className="h-3.5 w-3.5" />{f.name} <span className="text-slate-400">{bytes(f.size)}</span>
              <button type="button" aria-label={`Remove ${f.name}`} onClick={() => setFiles((x) => x.filter((_, j) => j !== i))}><X className="h-3.5 w-3.5" /></button></li>))}</ul>}
          {err("attachments")}
        </div>
      </div>
      {errors.form && <p role="alert" className="mt-3 text-sm font-medium text-rose-600">{errors.form}</p>}
    </Modal>
  );
}
