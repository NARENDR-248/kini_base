import { useCallback, useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import toast from "react-hot-toast";
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { CheckCircle2, ExternalLink, Pencil, Plus, ShieldAlert, Trash2, X } from "lucide-react";
import PageHeader from "@shared/components/PageHeader";
import { Card, EmptyPanel, ErrorPanel, LoadingPanel, Pager } from "@shared/components/billing/BillingUi";
import { ROUTES } from "@shared/constants/routeConstants";
import { assistantError, organizationAssistantApi } from "@shared/services/publicAssistantApi";
import AssistantPanel from "../components/AssistantPanel";
import { formatDate, previewConfig, safeHex } from "../assistantFormat";

const input = "mt-1 w-full rounded-xl border border-slate-300 bg-white px-3 py-2 text-sm text-slate-900 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100";
const btn = "inline-flex items-center gap-2 rounded-xl border bg-white px-3 py-2.5 text-sm font-bold disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900";
const primaryBtn = "inline-flex items-center gap-2 rounded-xl bg-[#F59E0B] px-4 py-2.5 text-sm font-bold text-white disabled:opacity-50";
const TABS = [["settings", "Settings"], ["faqs", "FAQs"], ["conversations", "Conversations"], ["leads", "Leads"], ["analytics", "Analytics"]];
const TOPICS = {
  courses: "Courses", fees: "Fees & duration", syllabus: "Syllabus", mentors: "Mentors", batches: "Batches", counselor: "Counselor request",
  compare: "Course comparison", recommend: "Choosing a course", admission: "Admission", contact: "Contact details", general: "Other questions", blocked: "Blocked (off-topic or unsafe)",
};
const dateTime = (value) => (value ? new Date(value).toLocaleString("en-IN", { day: "numeric", month: "short", hour: "numeric", minute: "2-digit" }) : "");

/**
 * Runs `load` (a stable function, see useCallback at the call sites) and again on reload().
 * While a newer request is in flight the previous data stays, so lists don't blank out between pages.
 */
function useLoad(load) {
  const [tick, setTick] = useState(0);
  const [result, setResult] = useState({ request: null, error: "", data: null });
  const request = useMemo(() => ({ load, tick }), [load, tick]);
  useEffect(() => {
    let current = true;
    request.load().then(
      (data) => { if (current) setResult({ request, error: "", data }); },
      (e) => { if (current) setResult({ request, error: assistantError(e, "This couldn't be loaded.").message, data: null }); });
    return () => { current = false; };
  }, [request]);
  const reload = useCallback(() => setTick((t) => t + 1), []);
  const settled = result.request === request;
  return { loading: !settled, error: settled ? result.error : "", data: result.data, reload };
}

function Problem({ text }) {
  return text ? <p className="mt-1 text-xs font-medium text-rose-600">{text}</p> : null;
}

function TextField({ label, hint, value, onChange, placeholder, max, error, rows }) {
  const Tag = rows ? "textarea" : "input";
  return (
    <label className="block text-sm font-semibold text-slate-800 dark:text-slate-200">
      <span className="flex justify-between gap-2"><span>{label}</span><span className="font-mono text-xs font-normal text-slate-500">{value.length}/{max}</span></span>
      <Tag {...(rows ? { rows } : { type: "text" })} value={value} maxLength={max} placeholder={placeholder} onChange={(e) => onChange(e.target.value)} aria-invalid={Boolean(error)} className={input} />
      {hint ? <span className="mt-1 block text-xs font-normal text-slate-500">{hint}</span> : null}
      <Problem text={error} />
    </label>
  );
}

function ColorField({ label, value, fallback, onChange, error }) {
  const shown = safeHex(value, fallback);
  return (
    <div className="text-sm font-semibold text-slate-800 dark:text-slate-200">
      <span>{label}</span>
      <div className="mt-1 flex items-center gap-2">
        <label className="relative h-10 w-10 shrink-0 cursor-pointer overflow-hidden rounded-xl border border-black/10" style={{ background: shown }}>
          <input type="color" value={shown} onChange={(e) => onChange(e.target.value.toUpperCase())} aria-label={`${label} picker`} className="absolute inset-0 cursor-pointer opacity-0" />
        </label>
        <input type="text" value={value} maxLength={7} placeholder={fallback} onChange={(e) => onChange(e.target.value.trim())} aria-label={`${label} hex`} aria-invalid={Boolean(error)} className={`${input} mt-0 font-mono uppercase`} />
        {value ? <button type="button" onClick={() => onChange("")} className="shrink-0 text-xs font-bold text-slate-500 underline underline-offset-2">Use default</button> : null}
      </div>
      <Problem text={error} />
    </div>
  );
}

function Toggle({ label, hint, checked, onChange }) {
  return (
    <label className="flex items-start gap-3 rounded-xl border border-slate-200 p-3 text-sm dark:border-slate-700">
      <input type="checkbox" checked={checked} onChange={(e) => onChange(e.target.checked)} className="mt-0.5 h-4 w-4 shrink-0 accent-[#F59E0B]" />
      <span><span className="block font-semibold text-slate-800 dark:text-slate-200">{label}</span><span className="text-slate-500">{hint}</span></span>
    </label>
  );
}

const toForm = (saved) => ({
  isEnabled: saved.isEnabled, assistantName: saved.assistantName || "", subtitle: saved.subtitle || "", welcomeMessage: saved.welcomeMessage || "",
  placeholder: saved.placeholder || "", primaryColor: saved.primaryColor || "", accentColor: saved.accentColor || "",
  suggestedQuestions: [...(saved.suggestedQuestions || [])], admissionInfo: saved.admissionInfo || "",
  leadCaptureEnabled: saved.leadCaptureEnabled, showSyllabus: saved.showSyllabus,
});

function SettingsTab() {
  const { loading, error, data, reload } = useLoad(organizationAssistantApi.settings);
  const [form, setForm] = useState(null);
  const [saved, setSaved] = useState(null);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);

  // A fresh load replaces the form (adjusted during render, as React recommends, not in an effect).
  const [loaded, setLoaded] = useState(null);
  if (data && data !== loaded) {
    setLoaded(data);
    setSaved(data);
    setForm(toForm(data.saved));
  }
  const set = (name) => (value) => setForm((f) => ({ ...f, [name]: value }));
  const dirty = useMemo(() => form && saved && JSON.stringify(form) !== JSON.stringify(toForm(saved.saved)), [form, saved]);

  if (loading && !form) return <LoadingPanel text="Loading assistant settings…" />;
  if (error) return <ErrorPanel message={error} onRetry={reload} />;
  if (!form || !saved) return null;

  const save = async () => {
    setBusy(true);
    setErrors({});
    try {
      const result = await organizationAssistantApi.saveSettings({
        ...form, primaryColor: form.primaryColor || null, accentColor: form.accentColor || null,
        suggestedQuestions: form.suggestedQuestions.map((q) => q.trim()).filter(Boolean),
      });
      setSaved(result);
      setForm(toForm(result.saved));
      toast.success("Assistant settings saved.");
    } catch (e) {
      const failure = assistantError(e, "The settings couldn't be saved.");
      setErrors(failure.fields);
      toast.error(failure.message);
    } finally {
      setBusy(false);
    }
  };

  const questions = form.suggestedQuestions;
  const usage = saved.usage;
  const siteUrl = saved.websiteSlug ? `/institute/${saved.websiteSlug}` : null;

  return (
    <div className="space-y-3">
      <div className={`flex flex-wrap items-start gap-2 rounded-2xl px-4 py-3 text-sm ${saved.live ? "bg-emerald-50 text-emerald-800 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-amber-50 text-amber-900 dark:bg-amber-500/10 dark:text-amber-200"}`}>
        {saved.live ? <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" /> : <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />}
        <span className="flex-1">{saved.live ? "Visitors can use the assistant on your website." : saved.notLiveReason}</span>
        {saved.live && siteUrl ? <a href={siteUrl} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1 font-bold underline underline-offset-2">Open website <ExternalLink className="h-3.5 w-3.5" /></a> : null}
      </div>

      <div className="grid gap-3 xl:grid-cols-[minmax(0,1fr)_26rem]">
        <div className="min-w-0 space-y-3">
          <Card title="Assistant" description="Leave a field empty to use the default built from your institute's name.">
            <div className="space-y-4">
              <Toggle label="Show the assistant on my website" hint="When off, visitors see no chat button and the assistant answers nothing." checked={form.isEnabled} onChange={set("isEnabled")} />
              <div className="grid gap-4 sm:grid-cols-2">
                <TextField label="Assistant name" value={form.assistantName} onChange={set("assistantName")} placeholder={saved.defaults.assistantName} max={60} error={errors.assistantName} />
                <TextField label="Subtitle" value={form.subtitle} onChange={set("subtitle")} placeholder={saved.defaults.subtitle} max={80} error={errors.subtitle} />
              </div>
              <TextField label="Welcome message" rows={3} value={form.welcomeMessage} onChange={set("welcomeMessage")} placeholder={saved.defaults.welcomeMessage} max={400} error={errors.welcomeMessage} />
              <TextField label="Input placeholder" value={form.placeholder} onChange={set("placeholder")} placeholder={saved.defaults.placeholder} max={80} error={errors.placeholder} />
            </div>
          </Card>

          <Card title="Colours and logo" description="The logo is your institute logo. Default colours come from your published website theme.">
            <div className="grid gap-4 sm:grid-cols-2">
              <ColorField label="Primary colour" value={form.primaryColor} fallback={saved.defaults.primaryColor} onChange={set("primaryColor")} error={errors.primaryColor} />
              <ColorField label="Accent colour" value={form.accentColor} fallback={saved.defaults.accentColor} onChange={set("accentColor")} error={errors.accentColor} />
            </div>
          </Card>

          <Card title="Suggested questions" description="Up to six short questions shown on the welcome screen."
            action={<button type="button" className={btn} disabled={questions.length >= 6} onClick={() => set("suggestedQuestions")([...questions, ""])}><Plus className="h-4 w-4" /> Add question</button>}>
            {questions.length === 0 ? <p className="text-sm text-slate-500">No suggested questions yet.</p> : (
              <ul className="space-y-2">
                {questions.map((q, i) => (
                  <li key={i} className="flex items-center gap-2">
                    <input type="text" value={q} maxLength={80} aria-label={`Suggested question ${i + 1}`} onChange={(e) => set("suggestedQuestions")(questions.map((x, j) => (j === i ? e.target.value : x)))} className={`${input} mt-0`} />
                    <button type="button" aria-label={`Remove question ${i + 1}`} onClick={() => set("suggestedQuestions")(questions.filter((_, j) => j !== i))} className="grid h-9 w-9 shrink-0 place-items-center rounded-lg text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800"><X className="h-4 w-4" /></button>
                  </li>
                ))}
              </ul>
            )}
            <Problem text={errors.suggestedQuestions} />
          </Card>

          <Card title="What the assistant can share" description="The assistant only uses what you already publish: public courses, fees, open batches and the mentors shown on your website.">
            <div className="space-y-4">
              <TextField label="Admission information" rows={5} value={form.admissionInfo} onChange={set("admissionInfo")} max={3000} error={errors.admissionInfo}
                placeholder="Eligibility, documents needed, how fees are paid, refund policy…" hint="Used to answer questions about how to apply. The assistant never makes up fees, dates or placement claims." />
              <Toggle label="Share course syllabus" hint="Module and topic names of your public courses." checked={form.showSyllabus} onChange={set("showSyllabus")} />
              <Toggle label="Counselor callback form" hint="Visitors can leave their name and contact for a call back. Requests appear under Leads and Website Enquiries." checked={form.leadCaptureEnabled} onChange={set("leadCaptureEnabled")} />
            </div>
          </Card>

          <Card title="Usage today" description="Limits are set by Kini EduHub. They reset every day (UTC).">
            <dl className="grid gap-3 sm:grid-cols-2">
              <Usage label="Questions answered" used={usage.requestsToday} limit={usage.dailyRequestLimit} />
              <Usage label="AI tokens" used={usage.tokensToday} limit={usage.dailyTokenLimit} />
            </dl>
          </Card>
        </div>

        <aside className="min-w-0 xl:sticky xl:top-4 xl:self-start" aria-label="Live preview">
          <p className="mb-2 text-xs font-bold uppercase tracking-wide text-slate-500">Live preview</p>
          <div className="mx-auto h-[640px] max-h-[75vh] w-full max-w-[430px] overflow-hidden rounded-3xl border border-slate-200 shadow-lg dark:border-slate-700">
            <AssistantPanel config={previewConfig(form, saved.defaults)} />
          </div>
          <p className="mt-2 text-center text-xs text-slate-500">This is how the welcome screen looks to visitors. Save to make it live.</p>
        </aside>
      </div>

      <div className="sticky bottom-0 z-10 -mx-2 flex flex-wrap items-center justify-end gap-2 border-t border-slate-200 bg-white/95 px-4 py-3 backdrop-blur dark:border-slate-800 dark:bg-slate-950/95">
        {dirty ? <span className="mr-auto text-sm text-slate-500">You have unsaved changes.</span> : null}
        <button type="button" className={btn} disabled={!dirty || busy} onClick={() => { setForm(toForm(saved.saved)); setErrors({}); }}>Discard</button>
        <button type="button" className={primaryBtn} disabled={!dirty || busy} onClick={save}>{busy ? "Saving…" : "Save settings"}</button>
      </div>
    </div>
  );
}

function Usage({ label, used, limit }) {
  const percent = limit > 0 ? Math.min(100, Math.round((used / limit) * 100)) : 0;
  return (
    <div className="rounded-xl bg-slate-50 px-4 py-3 dark:bg-slate-800/50">
      <dt className="text-[11px] font-bold uppercase tracking-wide text-slate-500">{label}</dt>
      <dd className="mt-1 text-sm font-semibold text-slate-900 dark:text-white">{used.toLocaleString("en-IN")} {limit > 0 ? `of ${limit.toLocaleString("en-IN")}` : "(no limit)"}</dd>
      {limit > 0 ? <div className="mt-2 h-1.5 overflow-hidden rounded-full bg-slate-200 dark:bg-slate-700" role="progressbar" aria-valuenow={percent} aria-valuemin={0} aria-valuemax={100} aria-label={`${label} used`}><div className="h-full rounded-full bg-[#F59E0B]" style={{ width: `${percent}%` }} /></div> : null}
    </div>
  );
}

const EMPTY_FAQ = { question: "", answer: "", isPublished: true, sortOrder: 0 };

function FaqsTab() {
  const { loading, error, data, reload } = useLoad(organizationAssistantApi.faqs);
  const [editing, setEditing] = useState(null);   // null | { id?, ...fields }
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);

  const save = async (event) => {
    event.preventDefault();
    setBusy(true);
    setErrors({});
    try {
      const payload = { question: editing.question, answer: editing.answer, isPublished: editing.isPublished, sortOrder: Number(editing.sortOrder) || 0 };
      if (editing.id) await organizationAssistantApi.updateFaq(editing.id, payload);
      else await organizationAssistantApi.addFaq(payload);
      toast.success(editing.id ? "Question updated." : "Question added.");
      setEditing(null);
      reload();
    } catch (e) {
      const failure = assistantError(e, "The question couldn't be saved.");
      setErrors(failure.fields);
      toast.error(failure.message);
    } finally {
      setBusy(false);
    }
  };

  const remove = async (faq) => {
    if (!window.confirm(`Delete "${faq.question}"? This can't be undone.`)) return;
    try {
      await organizationAssistantApi.deleteFaq(faq.id);
      toast.success("Question deleted.");
      reload();
    } catch (e) {
      toast.error(assistantError(e, "The question couldn't be deleted.").message);
    }
  };

  if (loading && !data) return <LoadingPanel text="Loading questions…" />;
  if (error) return <ErrorPanel message={error} onRetry={reload} />;
  const faqs = data || [];

  return (
    <Card title="Frequently asked questions" description="Answers you write here are used by the assistant word for word. Only published ones are used."
      action={!editing ? <button type="button" className={primaryBtn} onClick={() => { setErrors({}); setEditing({ ...EMPTY_FAQ, sortOrder: faqs.length }); }}><Plus className="h-4 w-4" /> Add question</button> : null}>
      {editing ? (
        <form onSubmit={save} className="mb-4 space-y-3 rounded-2xl border border-slate-200 p-4 dark:border-slate-700">
          <TextField label="Question" value={editing.question} onChange={(v) => setEditing((f) => ({ ...f, question: v }))} max={200} error={errors.question} />
          <TextField label="Answer" rows={4} value={editing.answer} onChange={(v) => setEditing((f) => ({ ...f, answer: v }))} max={1500} error={errors.answer} />
          <label className="flex items-center gap-2 text-sm font-semibold text-slate-800 dark:text-slate-200">
            <input type="checkbox" checked={editing.isPublished} onChange={(e) => setEditing((f) => ({ ...f, isPublished: e.target.checked }))} className="h-4 w-4 accent-[#F59E0B]" /> Published
          </label>
          <div className="flex justify-end gap-2">
            <button type="button" className={btn} onClick={() => setEditing(null)} disabled={busy}>Cancel</button>
            <button type="submit" className={primaryBtn} disabled={busy}>{busy ? "Saving…" : editing.id ? "Save question" : "Add question"}</button>
          </div>
        </form>
      ) : null}
      {faqs.length === 0 && !editing ? <EmptyPanel title="No questions yet" text="Add the questions visitors ask most, such as placement support, timings or refund policy." /> : (
        <ul className="divide-y divide-slate-100 dark:divide-slate-800">
          {faqs.map((faq) => (
            <li key={faq.id} className="flex items-start gap-3 py-3">
              <div className="min-w-0 flex-1">
                <p className="text-sm font-bold text-slate-900 dark:text-white">{faq.question} {!faq.isPublished ? <span className="ml-1 rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">Draft</span> : null}</p>
                <p className="mt-0.5 whitespace-pre-wrap text-sm text-slate-600 dark:text-slate-400">{faq.answer}</p>
              </div>
              <button type="button" aria-label={`Edit "${faq.question}"`} onClick={() => { setErrors({}); setEditing({ ...faq }); }} className="grid h-9 w-9 shrink-0 place-items-center rounded-lg text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800"><Pencil className="h-4 w-4" /></button>
              <button type="button" aria-label={`Delete "${faq.question}"`} onClick={() => remove(faq)} className="grid h-9 w-9 shrink-0 place-items-center rounded-lg text-rose-600 hover:bg-rose-50 dark:hover:bg-rose-500/10"><Trash2 className="h-4 w-4" /></button>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}

function ConversationsTab() {
  const [page, setPage] = useState(1);
  const { loading, error, data, reload } = useLoad(useCallback(() => organizationAssistantApi.conversations({ page, pageSize: 20 }), [page]));
  const [open, setOpen] = useState(null);
  const [detail, setDetail] = useState({ loading: false, error: "", data: null });

  const show = (id) => {
    setOpen(id);
    setDetail({ loading: true, error: "", data: null });
    organizationAssistantApi.conversation(id).then(
      (result) => setDetail({ loading: false, error: "", data: result }),
      (e) => setDetail({ loading: false, error: assistantError(e, "The conversation couldn't be loaded.").message, data: null }));
  };

  if (loading && !data) return <LoadingPanel text="Loading conversations…" />;
  if (error) return <ErrorPanel message={error} onRetry={reload} />;

  return (
    <div className="grid gap-3 lg:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)]">
      <Card title="Conversations" description="Chats visitors had with your assistant. Visitors are anonymous unless they ask for a call back." className="p-0 [&>div:first-child]:px-5 [&>div:first-child]:pt-5">
        {data.total === 0 ? <EmptyPanel title="No conversations yet" text="When visitors use the assistant on your website, their chats appear here." /> : (
          <ul className="divide-y divide-slate-100 dark:divide-slate-800">
            {data.items.map((c) => (
              <li key={c.id}>
                <button type="button" onClick={() => show(c.id)} aria-current={open === c.id ? "true" : undefined}
                  className={`flex w-full items-start gap-3 px-5 py-3 text-left hover:bg-slate-50 dark:hover:bg-slate-800/50 ${open === c.id ? "bg-slate-50 dark:bg-slate-800/50" : ""}`}>
                  <span className="min-w-0 flex-1">
                    <span className="block truncate text-sm font-semibold text-slate-900 dark:text-white">{c.firstQuestion || "Conversation"}</span>
                    <span className="text-xs text-slate-500">{dateTime(c.lastActiveAt)} · {c.questions} question{c.questions === 1 ? "" : "s"}</span>
                  </span>
                  {c.hasLead ? <span className="shrink-0 rounded-full bg-emerald-50 px-2 py-0.5 text-[11px] font-bold text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300">Lead</span> : null}
                </button>
              </li>
            ))}
          </ul>
        )}
        <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={setPage} loading={loading} />
      </Card>
      <Card title="Transcript">
        {!open ? <p className="text-sm text-slate-500">Choose a conversation to read it.</p>
          : detail.loading ? <LoadingPanel text="Loading…" />
          : detail.error ? <ErrorPanel message={detail.error} onRetry={() => show(open)} />
          : (
            <ol className="space-y-3">
              {detail.data.messages.map((m) => (
                <li key={m.id} className={m.sender === "visitor" ? "flex justify-end" : ""}>
                  <div className={`max-w-[88%] rounded-2xl px-3.5 py-2.5 text-sm ${m.sender === "visitor" ? "bg-slate-900 text-white dark:bg-slate-700" : "border border-slate-200 bg-white text-slate-800 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-100"}`}>
                    <p className="whitespace-pre-wrap">{m.content}</p>
                    {m.sender === "assistant" ? (
                      <p className="mt-1.5 flex flex-wrap gap-x-2 text-[11px] text-slate-500">
                        {m.cardTypes.length ? <span>Cards: {m.cardTypes.join(", ")}</span> : null}
                        {m.failureCode === "BLOCKED" ? <span>Blocked</span> : m.failureCode ? <span>Answered from your data, without AI</span> : null}
                        {m.feedback === 1 ? <span className="text-emerald-700">Marked helpful</span> : m.feedback === -1 ? <span className="text-rose-700">Marked not helpful</span> : null}
                      </p>
                    ) : null}
                  </div>
                </li>
              ))}
            </ol>
          )}
      </Card>
    </div>
  );
}

function LeadsTab() {
  const [page, setPage] = useState(1);
  const { loading, error, data, reload } = useLoad(useCallback(() => organizationAssistantApi.leads({ page, pageSize: 20 }), [page]));
  if (loading && !data) return <LoadingPanel text="Loading leads…" />;
  if (error) return <ErrorPanel message={error} onRetry={reload} />;
  return (
    <Card title="Counselor requests" description="Visitors who asked for a call back through the assistant."
      action={<Link to={ROUTES.ORG_ADMIN.WEBSITE_ENQUIRIES} className={btn}>Work on them in Website Enquiries</Link>} className="p-0 [&>div:first-child]:px-5 [&>div:first-child]:pt-5">
      {data.total === 0 ? <EmptyPanel title="No requests yet" text="Call-back requests from the assistant will appear here and in Website Enquiries." /> : (
        <div className="overflow-x-auto">
          <table className="w-full min-w-[40rem] text-left text-sm">
            <thead className="border-y border-slate-100 text-xs uppercase tracking-wide text-slate-500 dark:border-slate-800">
              <tr><th scope="col" className="px-5 py-2.5">Name</th><th scope="col" className="px-3 py-2.5">Contact</th><th scope="col" className="px-3 py-2.5">Request</th><th scope="col" className="px-3 py-2.5">Status</th><th scope="col" className="px-5 py-2.5">Received</th></tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {data.items.map((lead) => (
                <tr key={lead.id} className="align-top">
                  <th scope="row" className="px-5 py-3 font-semibold text-slate-900 dark:text-white">{lead.name}</th>
                  <td className="px-3 py-3 text-slate-700 dark:text-slate-300">{lead.phone ? <span className="block">{lead.phone}</span> : null}{lead.email ? <span className="block break-all">{lead.email}</span> : null}</td>
                  <td className="px-3 py-3 text-slate-700 dark:text-slate-300"><span className="block font-medium">{lead.subject}</span><span className="whitespace-pre-wrap text-xs text-slate-500">{lead.message}</span></td>
                  <td className="px-3 py-3"><span className="rounded-full bg-slate-100 px-2 py-0.5 text-xs font-semibold text-slate-700 dark:bg-slate-800 dark:text-slate-200">{lead.status === "InProgress" ? "In progress" : lead.status}</span></td>
                  <td className="whitespace-nowrap px-5 py-3 text-slate-600 dark:text-slate-400">{dateTime(lead.createdAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      <Pager page={data.page} pageSize={data.pageSize} total={data.total} onPage={setPage} loading={loading} />
    </Card>
  );
}

function Kpi({ label, value, hint }) {
  return (
    <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <p className="text-[11px] font-bold uppercase tracking-wide text-slate-500">{label}</p>
      <p className="mt-1 text-2xl font-bold text-slate-900 dark:text-white">{value}</p>
      {hint ? <p className="mt-0.5 text-xs text-slate-500">{hint}</p> : null}
    </div>
  );
}

function AnalyticsTab() {
  const [range, setRange] = useState("30d");
  const { loading, error, data, reload } = useLoad(useCallback(() => organizationAssistantApi.analytics(range), [range]));
  if (loading && !data) return <LoadingPanel text="Loading analytics…" />;
  if (error) return <ErrorPanel message={error} onRetry={reload} />;
  const votes = data.helpfulVotes + data.notHelpfulVotes;
  const days = data.days.map((d) => ({ ...d, label: formatDate(d.date).replace(/ \d{4}$/, "") }));
  const topTopic = Math.max(1, ...data.topics.map((t) => t.count));
  return (
    <div className="space-y-3">
      <div className="flex flex-wrap items-center gap-2" role="group" aria-label="Period">
        {[["7d", "7 days"], ["30d", "30 days"], ["90d", "90 days"]].map(([key, label]) => (
          <button key={key} type="button" aria-pressed={range === key} onClick={() => setRange(key)}
            className={`rounded-full px-3 py-1.5 text-sm font-bold ${range === key ? "bg-slate-900 text-white dark:bg-white dark:text-slate-900" : "border border-slate-300 bg-white text-slate-700 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200"}`}>{label}</button>
        ))}
      </div>
      <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <Kpi label="Conversations" value={data.conversations.toLocaleString("en-IN")} />
        <Kpi label="Questions" value={data.questions.toLocaleString("en-IN")} hint={data.answersWithoutAi ? `${data.answersWithoutAi} answered from your data without AI` : null} />
        <Kpi label="Counselor requests" value={data.leads.toLocaleString("en-IN")} hint={data.leadRate != null ? `${data.leadRate} per 100 conversations` : null} />
        <Kpi label="Marked helpful" value={votes ? `${Math.round((data.helpfulVotes / votes) * 100)}%` : "—"} hint={votes ? `${votes} rating${votes === 1 ? "" : "s"}` : "No ratings yet"} />
      </div>
      <div className="grid gap-3 xl:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
        <Card title="Questions per day">
          {data.questions === 0 ? <EmptyPanel title="No questions in this period" /> : (
            <div className="h-64" role="img" aria-label={`Questions per day over the last ${range.replace("d", " days")}; ${data.questions} in total.`}>
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={days} margin={{ top: 8, right: 8, bottom: 0, left: -16 }}>
                  <CartesianGrid vertical={false} stroke="#E2E8F0" />
                  <XAxis dataKey="label" tickLine={false} axisLine={false} fontSize={11} minTickGap={24} />
                  <YAxis allowDecimals={false} tickLine={false} axisLine={false} fontSize={11} />
                  <Tooltip cursor={{ fill: "rgba(148,163,184,0.15)" }} />
                  <Bar dataKey="questions" name="Questions" fill="#133B5D" radius={[4, 4, 0, 0]} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          )}
        </Card>
        <Card title="What visitors ask about">
          {data.topics.length === 0 ? <EmptyPanel title="Nothing yet" /> : (
            <ul className="space-y-2.5">
              {data.topics.map((t) => (
                <li key={t.label} className="text-sm">
                  <span className="flex justify-between gap-2"><span className="font-medium text-slate-800 dark:text-slate-200">{TOPICS[t.label] || t.label}</span><span className="font-mono text-slate-600 dark:text-slate-400">{t.count}</span></span>
                  <span className="mt-1 block h-1.5 overflow-hidden rounded-full bg-slate-100 dark:bg-slate-800"><span className="block h-full rounded-full bg-[#133B5D] dark:bg-sky-400" style={{ width: `${(t.count / topTopic) * 100}%` }} /></span>
                </li>
              ))}
            </ul>
          )}
        </Card>
      </div>
      <Card title="AI usage in this period">
        <dl className="grid gap-3 sm:grid-cols-3">
          <div><dt className="text-xs text-slate-500">AI tokens used</dt><dd className="text-sm font-semibold text-slate-900 dark:text-white">{data.tokens.toLocaleString("en-IN")}</dd></div>
          <div><dt className="text-xs text-slate-500">Questions blocked</dt><dd className="text-sm font-semibold text-slate-900 dark:text-white">{data.blockedQuestions}</dd></div>
          <div><dt className="text-xs text-slate-500">Today</dt><dd className="text-sm font-semibold text-slate-900 dark:text-white">{data.usage.requestsToday} question{data.usage.requestsToday === 1 ? "" : "s"}{data.usage.dailyRequestLimit > 0 ? ` of ${data.usage.dailyRequestLimit.toLocaleString("en-IN")}` : ""}</dd></div>
        </dl>
      </Card>
    </div>
  );
}

const PANELS = { settings: SettingsTab, faqs: FaqsTab, conversations: ConversationsTab, leads: LeadsTab, analytics: AnalyticsTab };

/**
 * Organization → Settings → AI Assistant: the institute's public admission assistant. The server returns and
 * changes only the signed-in institute's settings, questions, conversations, leads and numbers.
 */
export default function OrganizationAiAssistant() {
  const [tab, setTab] = useState("settings");
  const Panel = PANELS[tab];
  return (
    <div className="space-y-3 p-2 sm:p-3 lg:p-4">
      <PageHeader title="AI Assistant" subtitle="The admission assistant visitors see on your website. It answers from your published courses, fees, batches, mentors and the questions you add here." />
      <div role="tablist" aria-label="AI Assistant sections" className="flex gap-1 overflow-x-auto border-b border-slate-200 dark:border-slate-800">
        {TABS.map(([key, label]) => (
          <button key={key} type="button" role="tab" id={`ai-assistant-tab-${key}`} aria-selected={tab === key} aria-controls="ai-assistant-panel" onClick={() => setTab(key)}
            className={`-mb-px whitespace-nowrap border-b-2 px-4 py-2.5 text-sm font-bold ${tab === key ? "border-[#F59E0B] text-slate-900 dark:text-white" : "border-transparent text-slate-500 hover:text-slate-800 dark:hover:text-slate-200"}`}>{label}</button>
        ))}
      </div>
      <div role="tabpanel" id="ai-assistant-panel" aria-labelledby={`ai-assistant-tab-${tab}`}><Panel /></div>
    </div>
  );
}
