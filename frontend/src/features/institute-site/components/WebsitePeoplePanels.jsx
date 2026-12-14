import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Eye, EyeOff, Pencil, Plus, Quote, Trash2, UserRound } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel } from "@shared/components/billing/BillingUi";
import { lifecycleError } from "@shared/services/organizationLifecycleApi";
import { organizationWebsiteApi } from "@shared/services/instituteSiteApi";

const input = "w-full rounded-xl border border-slate-300 px-3 py-2.5 text-sm dark:border-slate-700 dark:bg-slate-950";
const LIVE_NOTE = "Saved straight away, like your courses: no need to publish again.";

function Count({ value, max }) {
  return <span className={`text-xs font-normal ${value.length > max ? "text-rose-600" : "text-slate-400"}`}>{value.length}/{max}</span>;
}

function FieldError({ errors, name }) {
  return errors[name] ? <span className="mt-1 block text-xs font-medium text-rose-600">{errors[name]}</span> : null;
}

/** Loads a list once and keeps loading/error state; `reload` fetches it again. */
function useList(fetcher, fallback) {
  const [state, setState] = useState({ loading: true, error: "", items: [] });
  const reload = useCallback(() => fetcher().then(
    (items) => setState({ loading: false, error: "", items: items || [] }),
    (e) => setState({ loading: false, error: lifecycleError(e, fallback).message, items: [] })), [fetcher, fallback]);
  useEffect(() => { reload(); }, [reload]);
  return [state, setState, reload];
}

const EMPTY = { authorName: "", authorDetail: "", quote: "", isPublished: true, sortOrder: 0 };

function TestimonialForm({ initial, busy, errors, onCancel, onSave }) {
  const [f, setF] = useState(initial);
  const set = (k) => (e) => setF((x) => ({ ...x, [k]: e.target.type === "checkbox" ? e.target.checked : e.target.value }));
  return (
    <form className="space-y-3 rounded-xl border border-slate-200 bg-slate-50 p-4 dark:border-slate-700 dark:bg-slate-950"
      onSubmit={(e) => { e.preventDefault(); onSave({ ...f, sortOrder: Number(f.sortOrder) || 0 }); }}>
      <div className="grid gap-3 sm:grid-cols-2">
        <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">Name <Count value={f.authorName} max={100} /></span>
          <input value={f.authorName} onChange={set("authorName")} className={input} placeholder="As the person wants it shown" required />
          <FieldError errors={errors} name="authorName" /></label>
        <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">Course or batch <span className="font-normal text-slate-400">optional</span></span>
          <input value={f.authorDetail} onChange={set("authorDetail")} maxLength={100} className={input} placeholder="e.g. Full Stack .NET, 2025 batch" />
          <FieldError errors={errors} name="authorDetail" /></label>
      </div>
      <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">What they said <Count value={f.quote} max={600} /></span>
        <textarea value={f.quote} onChange={set("quote")} rows={3} className={input} required />
        <FieldError errors={errors} name="quote" /></label>
      <div className="flex flex-wrap items-center gap-4">
        <label className="flex items-center gap-2 text-sm font-medium"><input type="checkbox" checked={f.isPublished} onChange={set("isPublished")} className="h-4 w-4 accent-[#0B1F4D]" /> Show on website</label>
        <label className="flex items-center gap-2 text-sm font-medium">Order
          <input type="number" min={0} max={1000} value={f.sortOrder} onChange={set("sortOrder")} className="w-20 rounded-lg border border-slate-300 px-2 py-1.5 text-sm dark:border-slate-700 dark:bg-slate-900" /></label>
        <span className="ml-auto flex gap-2">
          <button type="button" onClick={onCancel} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
          <button type="submit" disabled={busy} className="rounded-xl bg-[#0B1F4D] px-4 py-2 text-sm font-bold text-white disabled:opacity-50">{busy ? "Saving…" : "Save testimonial"}</button>
        </span>
      </div>
      <p className="text-xs text-slate-500">Only add what a real student or parent said, with their permission to show it.</p>
    </form>
  );
}

/** Phase 6C.2: testimonials the institute adds. Only those marked "Show on website" appear, in order. */
export function TestimonialsCard() {
  const [state, setState, reload] = useList(organizationWebsiteApi.testimonials, "Testimonials could not be loaded.");
  const [editing, setEditing] = useState(null); // null | "new" | id
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);

  const act = async (action, success, after) => {
    setBusy(true);
    try {
      const result = await action();
      toast.success(success);
      setErrors({});
      after?.(result);
      return true;
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The testimonial could not be saved.");
      setErrors(fieldErrors || {});
      toast.error(message);
      if (e?.response?.status === 409 || e?.status === 409) reload();
      return false;
    } finally {
      setBusy(false);
    }
  };

  const upsert = (t) => setState((s) => {
    const items = s.items.some((x) => x.id === t.id) ? s.items.map((x) => (x.id === t.id ? t : x)) : [...s.items, t];
    return { ...s, items: items.sort((a, b) => a.sortOrder - b.sortOrder || a.id - b.id) };
  });
  const save = (t, values) => act(
    () => (t ? organizationWebsiteApi.updateTestimonial(t.id, { ...values, concurrencyStamp: t.concurrencyStamp }) : organizationWebsiteApi.addTestimonial(values)),
    t ? "Testimonial updated." : "Testimonial added.", (saved) => { upsert(saved); setEditing(null); });
  const togglePublished = (t) => act(
    () => organizationWebsiteApi.updateTestimonial(t.id, { ...t, isPublished: !t.isPublished }),
    t.isPublished ? "Hidden from your website." : "Shown on your website.", upsert);
  const remove = (t) => {
    if (!window.confirm(`Delete the testimonial from ${t.authorName}? This can't be undone.`)) return;
    act(() => organizationWebsiteApi.deleteTestimonial(t.id), "Testimonial deleted.",
      () => setState((s) => ({ ...s, items: s.items.filter((x) => x.id !== t.id) })));
  };
  const open = (key) => { setErrors({}); setEditing(key); };

  return (
    <Card title="Testimonials" description={`What your students say, shown on your website when you choose. ${LIVE_NOTE}`}
      action={!state.loading && !state.error && editing !== "new" && state.items.length < 30 &&
        <button type="button" onClick={() => open("new")} className="inline-flex items-center gap-1.5 rounded-xl border px-3 py-2 text-sm font-bold dark:border-slate-700"><Plus className="h-4 w-4" /> Add testimonial</button>}>
      {state.loading ? <LoadingPanel text="Loading testimonials…" /> : state.error ? <ErrorPanel message={state.error} onRetry={reload} /> : (
        <div className="space-y-3">
          {editing === "new" && <TestimonialForm initial={EMPTY} busy={busy} errors={errors} onCancel={() => setEditing(null)} onSave={(v) => save(null, v)} />}
          {state.items.length === 0 && editing !== "new" && (
            <p className="flex items-center gap-2 rounded-xl border border-dashed border-slate-300 px-4 py-6 text-sm text-slate-500 dark:border-slate-700">
              <Quote className="h-4 w-4 shrink-0" /> No testimonials yet. Your website leaves this section out until you add one.
            </p>
          )}
          {state.items.map((t) => editing === t.id ? (
            <TestimonialForm key={t.id} initial={{ authorName: t.authorName, authorDetail: t.authorDetail ?? "", quote: t.quote, isPublished: t.isPublished, sortOrder: t.sortOrder }}
              busy={busy} errors={errors} onCancel={() => setEditing(null)} onSave={(v) => save(t, v)} />
          ) : (
            <div key={t.id} className={`flex flex-wrap items-start gap-3 rounded-xl border border-slate-200 p-4 dark:border-slate-700 ${t.isPublished ? "" : "bg-slate-50 dark:bg-slate-950"}`}>
              <div className="min-w-0 flex-1">
                <p className={`text-sm ${t.isPublished ? "text-slate-800 dark:text-slate-100" : "text-slate-500"}`}>“{t.quote}”</p>
                <p className="mt-1.5 text-xs text-slate-500"><span className="font-bold text-slate-700 dark:text-slate-300">{t.authorName}</span>{t.authorDetail ? ` · ${t.authorDetail}` : ""} · Order {t.sortOrder}</p>
              </div>
              <span className={`rounded-full px-2.5 py-1 text-xs font-bold ${t.isPublished ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300" : "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300"}`}>{t.isPublished ? "Shown" : "Hidden"}</span>
              <span className="flex gap-1">
                <button type="button" disabled={busy} onClick={() => togglePublished(t)} title={t.isPublished ? "Hide from website" : "Show on website"} aria-label={t.isPublished ? "Hide from website" : "Show on website"} className="rounded-lg p-2 text-slate-600 hover:bg-slate-100 disabled:opacity-50 dark:text-slate-300 dark:hover:bg-slate-800">{t.isPublished ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}</button>
                <button type="button" disabled={busy} onClick={() => open(t.id)} title="Edit" aria-label="Edit testimonial" className="rounded-lg p-2 text-slate-600 hover:bg-slate-100 disabled:opacity-50 dark:text-slate-300 dark:hover:bg-slate-800"><Pencil className="h-4 w-4" /></button>
                <button type="button" disabled={busy} onClick={() => remove(t)} title="Delete" aria-label="Delete testimonial" className="rounded-lg p-2 text-rose-600 hover:bg-rose-50 disabled:opacity-50 dark:hover:bg-rose-500/10"><Trash2 className="h-4 w-4" /></button>
              </span>
            </div>
          ))}
          {state.items.length >= 30 && <p className="text-xs text-slate-500">You can keep up to 30 testimonials. Delete one to add another.</p>}
        </div>
      )}
    </Card>
  );
}

function MentorRow({ mentor, onSaved }) {
  const initial = { showOnWebsite: mentor.showOnWebsite, publicTitle: mentor.publicTitle ?? "", publicBio: mentor.publicBio ?? "" };
  const [f, setF] = useState(initial);
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);
  const dirty = JSON.stringify(f) !== JSON.stringify(initial);

  const save = async () => {
    setBusy(true);
    try {
      const saved = await organizationWebsiteApi.updateMentor(mentor.mentorId, f);
      setErrors({});
      onSaved(saved);
      toast.success(saved.showOnWebsite ? (saved.active ? `${saved.name} is shown on your website.` : `Saved. ${saved.name} is inactive, so isn't shown.`) : `${saved.name} is not shown on your website.`);
    } catch (e) {
      const { message, fieldErrors } = lifecycleError(e, "The mentor's profile could not be saved.");
      setErrors(fieldErrors || {});
      toast.error(message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="rounded-xl border border-slate-200 p-4 dark:border-slate-700">
      <div className="flex flex-wrap items-center gap-3">
        <span className="grid h-9 w-9 shrink-0 place-items-center rounded-full bg-slate-100 text-slate-500 dark:bg-slate-800"><UserRound className="h-4 w-4" /></span>
        <span className="min-w-0 flex-1">
          <span className="block text-sm font-bold">{mentor.name}</span>
          {!mentor.active && <span className="block text-xs text-amber-700 dark:text-amber-300">Inactive: not shown even if switched on.</span>}
        </span>
        <label className="flex cursor-pointer items-center gap-2 text-sm font-medium">
          <input type="checkbox" checked={f.showOnWebsite} onChange={(e) => setF((x) => ({ ...x, showOnWebsite: e.target.checked }))} className="h-5 w-5 accent-[#0B1F4D]" /> Show on website
        </label>
      </div>
      {(f.showOnWebsite || f.publicTitle || f.publicBio) && (
        <div className="mt-3 grid gap-3 md:grid-cols-[1fr_2fr]">
          <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">Title <Count value={f.publicTitle} max={100} /></span>
            <input value={f.publicTitle} onChange={(e) => setF((x) => ({ ...x, publicTitle: e.target.value }))} className={input} placeholder="e.g. .NET & Azure" />
            <FieldError errors={errors} name="publicTitle" /></label>
          <label className="block text-sm"><span className="mb-1 flex justify-between font-bold">Short bio <Count value={f.publicBio} max={500} /></span>
            <input value={f.publicBio} onChange={(e) => setF((x) => ({ ...x, publicBio: e.target.value }))} className={input} placeholder="e.g. 11 years building banking systems" />
            <FieldError errors={errors} name="publicBio" /></label>
        </div>
      )}
      {dirty && (
        <div className="mt-3 flex justify-end gap-2">
          <button type="button" disabled={busy} onClick={() => { setF(initial); setErrors({}); }} className="rounded-xl border px-3 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
          <button type="button" disabled={busy} onClick={save} className="rounded-xl bg-[#0B1F4D] px-3 py-2 text-sm font-bold text-white disabled:opacity-50">{busy ? "Saving…" : "Save"}</button>
        </div>
      )}
    </div>
  );
}

/** Phase 6C.2: mentors are hidden until the institute switches them on. Visitors see name, title and bio only. */
export function MentorsCard() {
  const [state, setState, reload] = useList(organizationWebsiteApi.mentors, "Mentors could not be loaded.");
  const onSaved = (m) => setState((s) => ({ ...s, items: s.items.map((x) => (x.mentorId === m.mentorId ? m : x)) }));
  const shown = state.items.filter((m) => m.showOnWebsite && m.active).length;
  return (
    <Card title="Mentors on your website"
      description={`Choose who appears. Visitors see the name, title and bio only, never email or phone. ${LIVE_NOTE}`}
      action={!state.loading && !state.error && state.items.length > 0 && <span className="rounded-full bg-slate-100 px-3 py-1 text-xs font-bold text-slate-600 dark:bg-slate-800 dark:text-slate-300">{shown} shown</span>}>
      {state.loading ? <LoadingPanel text="Loading mentors…" /> : state.error ? <ErrorPanel message={state.error} onRetry={reload} /> : state.items.length === 0 ? (
        <p className="rounded-xl border border-dashed border-slate-300 px-4 py-6 text-sm text-slate-500 dark:border-slate-700">No mentors yet. Mentors you add to your institute will be listed here.</p>
      ) : (
        <div className="space-y-2">
          {state.items.map((m) => <MentorRow key={`${m.mentorId}-${m.showOnWebsite}-${m.publicTitle}-${m.publicBio}`} mentor={m} onSaved={onSaved} />)}
        </div>
      )}
    </Card>
  );
}
