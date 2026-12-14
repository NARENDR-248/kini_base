import { useRef, useState } from "react";
import toast from "react-hot-toast";
import {
  Building2, CalendarClock, CalendarDays, CloudUpload, FileText, Flag, Laptop, Layers, Link2, List, ListOrdered, Loader2, Megaphone,
  Newspaper, Paperclip, Save, Send, Users, X,
} from "lucide-react";
import { announcementsApi, operationsError } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";
import { ANNOUNCEMENT_TYPE_LABEL, AUDIENCE_LABEL, uploadError } from "@shared/utils/operationsFormat";
import { ErrorText, Field, FormDialog, IconInput, IconSelect, Section } from "./FormDialogKit";
import { ghostButton, outlineTealButton, primaryTealButton } from "./formDialogStyles";

/**
 * New / edit announcement. Same payload, API calls and rules as before; only the layout changed.
 * The message is plain text (the server stores and shows it as typed), so the toolbar only
 * inserts plain-text list markers and links rather than formatting that readers would see as tags.
 */

const BODY_MAX = 5000;
const SCOPES = [["All", "All organizations"], ["Organizations", "Selected organizations"], ["Plans", "Organizations on selected plans"]];

const toLocalInput = (iso) => {
  if (!iso) return "";
  const d = new Date(iso);
  return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
};
const fromLocalInput = (value) => (value ? new Date(value).toISOString() : null);

const check = "h-4 w-4 shrink-0 rounded border-slate-300 accent-teal-600";

export default function AnnouncementEditorDialog({ options, existing, onClose, onSaved }) {
  const [form, setForm] = useState(() => ({
    title: existing?.title ?? "", body: existing?.body ?? "", type: existing?.type ?? "GeneralInformation", priority: existing?.priority ?? "Normal",
    targetScope: existing?.targetScope ?? "All", audience: new Set(existing?.audience ?? ["OrganizationAdmins"]),
    organizationIds: new Set(existing?.targets.filter((t) => t.targetType === "Organization").map((t) => t.targetId) ?? []),
    planIds: new Set(existing?.targets.filter((t) => t.targetType === "Plan").map((t) => t.targetId) ?? []),
    publishAt: toLocalInput(existing?.publishAt), expiresAt: toLocalInput(existing?.expiresAt),
  }));
  const [schedule, setSchedule] = useState(() => (existing?.publishAt ? "later" : "now"));
  const [file, setFile] = useState(null);
  const [removeFile, setRemoveFile] = useState(false);
  const [dragging, setDragging] = useState(false);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState("");
  const bodyRef = useRef(null);
  const fileRef = useRef(null);
  const set = (k, v) => setForm((f) => ({ ...f, [k]: v }));
  const toggle = (k, v) => setForm((f) => { const s = new Set(f[k]); if (s.has(v)) s.delete(v); else s.add(v); return { ...f, [k]: s }; });

  const save = async (publish) => {
    setBusy(publish ? "publish" : "save");
    setErrors({});
    const payload = {
      title: form.title, body: form.body, type: form.type, priority: form.priority, targetScope: form.targetScope, audience: [...form.audience],
      organizationIds: [...form.organizationIds], planIds: [...form.planIds],
      publishAt: schedule === "later" ? fromLocalInput(form.publishAt) : null, expiresAt: fromLocalInput(form.expiresAt),
      concurrencyStamp: existing?.concurrencyStamp,
    };
    try {
      let a = existing ? await announcementsApi.update(existing.announcementId, payload) : await announcementsApi.create(payload);
      if (file) a = await announcementsApi.attach(a.announcementId, file);
      else if (removeFile && existing?.attachmentName) a = await announcementsApi.detach(a.announcementId);
      if (publish) a = await announcementsApi.publish(a.announcementId);
      toast.success(publish ? (a.status === "Scheduled" ? `Scheduled for ${formatDateTime(a.publishAt)}` : "Published") : "Saved as draft");
      onSaved();
    } catch (e) {
      const d = operationsError(e, "The announcement could not be saved.");
      setErrors({ ...(d.fieldErrors || {}), form: d.message });
    } finally {
      setBusy("");
    }
  };

  const pickFile = (f) => {
    if (!f) return;
    const problem = uploadError(f, 10);
    if (problem) setErrors((x) => ({ ...x, attachment: problem }));
    else { setErrors((x) => ({ ...x, attachment: undefined })); setFile(f); setRemoveFile(false); }
  };

  // Plain-text helpers: prefix the selected lines (toggling the marker off when every line has it), or insert a link.
  const editLines = (marker, strip) => {
    const ta = bodyRef.current;
    if (!ta) return;
    const text = form.body;
    const start = text.lastIndexOf("\n", ta.selectionStart - 1) + 1;
    let end = text.indexOf("\n", ta.selectionEnd);
    if (end < 0) end = text.length;
    const lines = text.slice(start, end).split("\n");
    const all = lines.every((l) => strip.test(l));
    const next = lines.map((l, i) => (all ? l.replace(strip, "") : marker(i) + l.replace(strip, ""))).join("\n");
    const out = text.slice(0, start) + next + text.slice(end);
    if (out.length > BODY_MAX) return;
    set("body", out);
    requestAnimationFrame(() => { ta.focus(); ta.setSelectionRange(start, start + next.length); });
  };
  const insertLink = () => {
    const ta = bodyRef.current;
    if (!ta) return;
    const { selectionStart: s, selectionEnd: e } = ta;
    const out = form.body.slice(0, s) + "https://" + form.body.slice(e);
    if (out.length > BODY_MAX) return;
    set("body", out);
    requestAnimationFrame(() => { ta.focus(); ta.setSelectionRange(s + 8, s + 8); });
  };

  const editable = !existing || ["Draft", "Unpublished", "Scheduled"].includes(existing.status);
  const scheduled = schedule === "later" && form.publishAt && new Date(form.publishAt) > new Date();
  const title = existing ? "Edit Announcement" : "New Announcement";
  const tool = "grid h-8 w-8 place-items-center rounded-lg text-slate-700 transition hover:bg-slate-200/70 dark:text-slate-200 dark:hover:bg-slate-700";

  const rail = (
    <div aria-hidden="true" className="relative mt-auto flex flex-1 flex-col items-center justify-center">
      <div className="relative hidden h-28 w-36 place-items-center [@media(min-height:700px)]:grid">
        <Laptop className="h-28 w-28 text-white/90" strokeWidth={1.1} />
        <Megaphone className="absolute top-8 h-8 w-8 text-white" />
      </div>
      <svg viewBox="0 0 240 120" preserveAspectRatio="none" className="pointer-events-none absolute -bottom-5 -left-3 h-32 w-[calc(100%+1.5rem)]">
        <path d="M0 60 C 60 10, 120 110, 240 40 L240 120 L0 120 Z" fill="rgba(255,255,255,0.12)" />
        <path d="M0 90 C 80 50, 150 120, 240 80 L240 120 L0 120 Z" fill="rgba(255,255,255,0.18)" />
      </svg>
    </div>
  );

  return (
    <FormDialog open onClose={onClose} busy={Boolean(busy)} titleId="announcement-editor-title"
      RailIcon={Megaphone} railTitle={title} railText="Create and publish an announcement for your selected audience." rail={rail}
      title={title} description="Create and publish an announcement for your selected audience."
      footer={<>
        <button type="button" onClick={onClose} disabled={Boolean(busy)} className={ghostButton}><X className="h-4 w-4" aria-hidden="true" />Cancel</button>
        <button type="button" onClick={() => save(false)} disabled={Boolean(busy)} className={outlineTealButton}>
          {busy === "save" ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Save className="h-4 w-4" aria-hidden="true" />}
          {existing && existing.status === "Published" ? "Save Changes" : "Save Draft"}
        </button>
        {editable && (
          <button type="button" onClick={() => save(true)} disabled={Boolean(busy)} className={primaryTealButton}>
            {busy === "publish" ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Send className="h-4 w-4" aria-hidden="true" />}
            {scheduled ? "Save & Schedule" : "Save & Publish"}
          </button>
        )}
      </>}>
      <Section Icon={Newspaper} title="Announcement Details" tone="teal">
        <div className="space-y-3">
          <Field label="Title" required error={errors.title}>
            <IconInput Icon={FileText} invalid={Boolean(errors.title)} value={form.title} maxLength={200} onChange={(e) => set("title", e.target.value)} placeholder="Enter announcement title" />
          </Field>
          <Field as="div" label="Message" required error={errors.body}>
            <div className={`overflow-hidden rounded-xl border bg-white focus-within:border-teal-500 focus-within:ring-2 focus-within:ring-teal-500/20 dark:bg-slate-950 ${errors.body ? "border-rose-400" : "border-slate-200 dark:border-slate-700"}`}>
              <div role="toolbar" aria-label="Message tools" className="flex flex-wrap items-center gap-1 border-b border-slate-200 bg-slate-50 px-2 py-1 dark:border-slate-700 dark:bg-slate-900">
                <span className="mr-1 rounded-md bg-white px-2 py-1 text-[11px] font-semibold text-slate-600 ring-1 ring-slate-200 dark:bg-slate-800 dark:text-slate-300 dark:ring-slate-700">Plain text</span>
                <button type="button" title="Bulleted list" aria-label="Bulleted list" className={tool} onClick={() => editLines(() => "• ", /^• /)}><List className="h-4 w-4" /></button>
                <button type="button" title="Numbered list" aria-label="Numbered list" className={tool} onClick={() => editLines((i) => `${i + 1}. `, /^\d+\. /)}><ListOrdered className="h-4 w-4" /></button>
                <button type="button" title="Insert link" aria-label="Insert link" className={tool} onClick={insertLink}><Link2 className="h-4 w-4" /></button>
                <span className="ml-auto hidden text-[11px] text-slate-500 sm:inline">Links and line breaks are shown as typed.</span>
              </div>
              <textarea ref={bodyRef} rows={4} maxLength={BODY_MAX} value={form.body} onChange={(e) => set("body", e.target.value)}
                aria-label="Message" placeholder="Type your announcement message here..."
                className="block w-full resize-y border-0 bg-transparent px-3 py-2 text-sm text-slate-800 outline-none placeholder:text-slate-400 dark:text-slate-100" />
              <p className="px-3 pb-1.5 text-right text-[11px] tabular-nums text-slate-500">{form.body.length} / {BODY_MAX}</p>
            </div>
          </Field>
        </div>
      </Section>

      <div className="grid gap-3 lg:grid-cols-2">
        <Section Icon={Layers} title="Category & Priority" tone="teal">
          <div className="grid gap-3 sm:grid-cols-2">
            <Field label="Type" required error={errors.type}>
              <IconSelect Icon={Layers} invalid={Boolean(errors.type)} value={form.type} onChange={(e) => set("type", e.target.value)}>
                {options.types.map((t) => <option key={t} value={t}>{ANNOUNCEMENT_TYPE_LABEL[t] ?? t}</option>)}
              </IconSelect>
            </Field>
            <Field label="Priority" required error={errors.priority}>
              <IconSelect Icon={Flag} value={form.priority} onChange={(e) => set("priority", e.target.value)}>
                {options.priorities.map((p) => <option key={p} value={p}>{p}</option>)}
              </IconSelect>
            </Field>
          </div>
        </Section>

        <Section Icon={Users} title="Target Audience" tone="violet">
          <fieldset>
            <legend className="mb-1.5 text-[13px] font-bold text-[#0B1F4D] dark:text-slate-100">Audience<span className="ml-0.5 text-rose-500">*</span></legend>
            <div className="grid grid-cols-2 gap-x-4 gap-y-2 sm:grid-cols-3">
              {options.audiences.map((x) => (
                <label key={x} className="flex min-w-0 items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
                  <input type="checkbox" className={check} checked={form.audience.has(x)} onChange={() => toggle("audience", x)} />
                  <span className="truncate">{AUDIENCE_LABEL[x] ?? x}</span>
                </label>
              ))}
            </div>
            <ErrorText>{errors.audience}</ErrorText>
          </fieldset>
        </Section>
      </div>

      <div className="grid gap-3 lg:grid-cols-2">
        <Section Icon={Building2} title="Organizations" tone="sky">
          <fieldset>
            <legend className="sr-only">Organizations</legend>
            <div className="space-y-1.5">
              {SCOPES.map(([v, l]) => (
                <label key={v} className="flex items-center gap-2 text-sm text-slate-700 dark:text-slate-200">
                  <input type="radio" name="announcement-scope" className={check} checked={form.targetScope === v} onChange={() => set("targetScope", v)} />{l}
                </label>
              ))}
            </div>
            <ErrorText>{errors.targetScope}</ErrorText>
            {form.targetScope === "Organizations" && (
              <div className="mt-2 max-h-32 space-y-1 overflow-y-auto rounded-xl border border-slate-200 p-2 dark:border-slate-700">
                {options.organizations.length === 0 && <p className="text-xs text-slate-500">No organizations yet.</p>}
                {options.organizations.map((o) => (
                  <label key={o.id} className="flex min-w-0 items-center gap-2 text-sm">
                    <input type="checkbox" className={check} checked={form.organizationIds.has(o.id)} onChange={() => toggle("organizationIds", o.id)} />
                    <span className="truncate">{o.name}</span><span className="shrink-0 font-mono text-[11px] text-slate-500">{o.code}</span>
                  </label>
                ))}
              </div>
            )}
            {form.targetScope === "Plans" && (
              <div className="mt-2 flex flex-wrap gap-x-4 gap-y-1.5 rounded-xl border border-slate-200 p-2 dark:border-slate-700">
                {options.plans.map((p) => (
                  <label key={p.id} className="inline-flex items-center gap-2 text-sm">
                    <input type="checkbox" className={check} checked={form.planIds.has(p.id)} onChange={() => toggle("planIds", p.id)} />{p.name}
                  </label>
                ))}
              </div>
            )}
            <ErrorText>{errors.organizationIds || errors.planIds}</ErrorText>
          </fieldset>
        </Section>

        <Section Icon={CalendarDays} title="Schedule & Expiry" tone="teal">
          <div className="grid gap-3 sm:grid-cols-2">
            <div className="space-y-2">
              <Field label="Publish at" required>
                <IconSelect Icon={CalendarClock} value={schedule} onChange={(e) => setSchedule(e.target.value)}>
                  <option value="now">Publish now</option>
                  <option value="later">Schedule for later</option>
                </IconSelect>
              </Field>
              {schedule === "later" && (
                <IconInput Icon={CalendarDays} type="datetime-local" aria-label="Publish date and time" invalid={Boolean(errors.publishAt)}
                  value={form.publishAt} onChange={(e) => set("publishAt", e.target.value)} />
              )}
              {errors.publishAt ? <ErrorText>{errors.publishAt}</ErrorText>
                : schedule === "later" && <p className="text-[11px] text-slate-500">Publishes automatically within a minute of this time.</p>}
            </div>
            <Field label="Expires at (optional)" error={errors.expiresAt}>
              <IconInput Icon={CalendarDays} type="datetime-local" invalid={Boolean(errors.expiresAt)} value={form.expiresAt} onChange={(e) => set("expiresAt", e.target.value)} />
            </Field>
          </div>
        </Section>
      </div>

      <div
        onDragOver={(e) => { e.preventDefault(); setDragging(true); }}
        onDragLeave={() => setDragging(false)}
        onDrop={(e) => { e.preventDefault(); setDragging(false); pickFile(e.dataTransfer.files?.[0]); }}
        className={`flex flex-col gap-3 rounded-2xl border-2 border-dashed px-4 py-3 transition sm:flex-row sm:items-center ${dragging ? "border-teal-500 bg-teal-50/60 dark:bg-teal-500/10" : "border-slate-300 bg-white/60 dark:border-slate-700 dark:bg-slate-900/60"}`}>
        <p className="flex items-center gap-2.5 text-base font-extrabold text-[#0B1F4D] sm:w-1/2 dark:text-white">
          <Paperclip className="h-5 w-5 text-teal-600" aria-hidden="true" />Attachment (Optional)
        </p>
        <div className="flex min-w-0 flex-1 items-center gap-3">
          <CloudUpload className="h-8 w-8 shrink-0 text-teal-600" aria-hidden="true" />
          <div className="min-w-0 text-sm">
            {file || (existing?.attachmentName && !removeFile) ? (
              <p className="inline-flex max-w-full items-center gap-2 rounded-lg bg-slate-100 px-2 py-1 text-xs font-semibold dark:bg-slate-800">
                <FileText className="h-3.5 w-3.5 shrink-0" aria-hidden="true" /><span className="truncate">{file ? file.name : existing.attachmentName}</span>
                <button type="button" aria-label="Remove attachment" onClick={() => { if (file) setFile(null); else setRemoveFile(true); }}><X className="h-3.5 w-3.5" /></button>
              </p>
            ) : (
              <p className="text-slate-700 dark:text-slate-200">Drag &amp; drop a file here, or{" "}
                <button type="button" onClick={() => fileRef.current?.click()} className="font-bold text-teal-700 underline underline-offset-2 dark:text-teal-300">browse</button>
              </p>
            )}
            <p className="mt-0.5 text-xs text-slate-500">PDF, PNG, JPG (Max 10 MB)</p>
            <ErrorText>{errors.attachment}</ErrorText>
          </div>
          <input ref={fileRef} type="file" accept=".pdf,.png,.jpg,.jpeg" className="hidden" onChange={(e) => { const f = e.target.files?.[0]; e.target.value = ""; pickFile(f); }} />
        </div>
      </div>

      {errors.form && <p role="alert" className="rounded-xl bg-rose-50 px-3 py-2 text-sm font-medium text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">{errors.form}</p>}
    </FormDialog>
  );
}
