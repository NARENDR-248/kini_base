import { useState } from "react";
import { AlertTriangle, CalendarOff, Clock, Copy, Loader2, Plus, Save, Trash2, X } from "lucide-react";
import { WEEK_DAYS, formatTime, newKey, toMinutes } from "../utils/planning";
import { Card, CardHeader, EmptyState } from "./PlanningUi";

const EXCEPTION_KINDS = [
  { value: "Unavailable", label: "Mark unavailable" },
  { value: "Leave", label: "Temporary leave" },
  { value: "ExtraAvailability", label: "Extra availability" },
];
const KIND_LABEL = Object.fromEntries(EXCEPTION_KINDS.map((k) => [k.value, k.label]));

const slotInvalid = (s) => !s.start || !s.end || toMinutes(s.end) - toMinutes(s.start) < 15;

/**
 * Weekly availability ("free time") editor plus date exceptions. Availability decides when classes can be
 * scheduled. It is not attendance, and changing it never cancels a class: the server reports classes that would
 * fall outside it, and the mentor reschedules them.
 */
export default function AvailabilityPanel({
  compact, draft, onDraft, availability, loading, error, canEdit, saving, onSave, onEdit, onAddException, onRemoveException,
}) {
  if (compact) return <CompactAvailability draft={draft} availability={availability} loading={loading} error={error} onEdit={onEdit} />;

  const setDay = (day, slots) => onDraft(draft.map((d) => (d.day === day ? { ...d, slots } : d)));
  const copyDay = (fromDay, target) => {
    const source = draft.find((d) => d.day === fromDay)?.slots ?? [];
    const targets = target === "weekdays" ? [1, 2, 3, 4, 5] : target === "all" ? [0, 1, 2, 3, 4, 5, 6] : [Number(target)];
    onDraft(draft.map((d) => (targets.includes(d.day) && d.day !== fromDay ? { ...d, slots: source.map((s) => ({ ...s, key: newKey() })) } : d)));
  };
  const invalid = draft.some((d) => d.slots.some(slotInvalid));

  return (
    <div className="grid gap-4 xl:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
      <Card>
        <CardHeader Icon={Clock} title="My Free Time" subtitle="When you can take classes each week. Breaks sit inside a time slot."
          action={canEdit && (
            <button type="button" onClick={onSave} disabled={saving || invalid}
              className="inline-flex h-8 items-center gap-1.5 rounded-lg bg-[#08788B] px-3 text-[13px] font-semibold text-white hover:bg-[#066575] disabled:opacity-50">
              {saving ? <Loader2 className="h-3.5 w-3.5 animate-spin" aria-hidden="true" /> : <Save className="h-3.5 w-3.5" aria-hidden="true" />}Save availability
            </button>
          )} />
        <div className="px-4 pb-4">
          {loading ? (
            <div className="space-y-2">{[0, 1, 2, 3, 4].map((i) => <div key={i} className="h-10 animate-pulse rounded-lg bg-slate-100" />)}</div>
          ) : error ? (
            <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{error}</p>
          ) : (
            <>
              {canEdit && (
                <div className="mb-3 flex flex-wrap gap-2">
                  <button type="button" onClick={() => copyDay(1, "weekdays")} className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] px-2.5 text-[12px] font-semibold text-slate-700 hover:bg-slate-50">
                    <Copy className="h-3.5 w-3.5" aria-hidden="true" />Apply Monday to weekdays
                  </button>
                  <button type="button" onClick={() => onDraft(draft.map((d) => ({ ...d, slots: [] })))} className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] px-2.5 text-[12px] font-semibold text-slate-700 hover:bg-slate-50">
                    <CalendarOff className="h-3.5 w-3.5" aria-hidden="true" />Clear the week
                  </button>
                </div>
              )}
              <ul className="divide-y divide-[#E2E8F0] rounded-xl border border-[#E2E8F0]">
                {WEEK_DAYS.map(({ day, label }) => (
                  <DayRow key={day} label={label} day={day} slots={draft.find((d) => d.day === day)?.slots ?? []} canEdit={canEdit}
                    onChange={(slots) => setDay(day, slots)} onCopy={(target) => copyDay(day, target)} />
                ))}
              </ul>
              {invalid && <p role="alert" className="mt-2 text-[12px] font-medium text-rose-600">Each slot needs an end at least 15 minutes after its start.</p>}
            </>
          )}
        </div>
      </Card>

      <div className="space-y-4">
        <Conflicts conflicts={availability?.conflicts ?? []} />
        <Exceptions exceptions={availability?.exceptions ?? []} canEdit={canEdit} onAdd={onAddException} onRemove={onRemoveException} />
      </div>
    </div>
  );
}

function DayRow({ label, day, slots, canEdit, onChange, onCopy }) {
  const available = slots.some((s) => s.kind === "Available");
  const [remembered, setRemembered] = useState(null);
  const toggle = () => {
    if (available) { setRemembered(slots); onChange([]); }
    else onChange(remembered?.length ? remembered : [{ key: newKey(), start: "09:00", end: "12:00", kind: "Available" }]);
  };
  const set = (key, patch) => onChange(slots.map((s) => (s.key === key ? { ...s, ...patch } : s)));
  const add = (kind) => {
    const last = [...slots].filter((s) => s.kind === "Available").sort((a, b) => toMinutes(a.end) - toMinutes(b.end)).pop();
    if (kind === "Break") {
      const start = last ? last.start : "12:00";
      const startMin = toMinutes(start) + 60;
      const hh = (m) => `${String(Math.floor(m / 60) % 24).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;
      onChange([...slots, { key: newKey(), start: hh(startMin), end: hh(startMin + 15), kind }]);
    } else {
      const startMin = last ? Math.min(toMinutes(last.end) + 60, 22 * 60) : 9 * 60;
      const hh = (m) => `${String(Math.floor(m / 60)).padStart(2, "0")}:${String(m % 60).padStart(2, "0")}`;
      onChange([...slots, { key: newKey(), start: hh(startMin), end: hh(Math.min(startMin + 180, 23 * 60 + 45)), kind }]);
    }
  };
  const sorted = [...slots].sort((a, b) => toMinutes(a.start) - toMinutes(b.start) || (a.kind === "Break") - (b.kind === "Break"));
  const timeInput = (invalid) => `h-8 w-[6.75rem] rounded-lg border px-2 text-[13px] outline-none focus:border-[#08788B] ${invalid ? "border-rose-400" : "border-[#E2E8F0]"}`;

  return (
    <li className="flex flex-col gap-2 px-3 py-2.5 sm:flex-row sm:items-start">
      <div className="flex w-36 shrink-0 items-center gap-2.5 pt-1">
        <button type="button" role="switch" aria-checked={available} aria-label={`${label} available`} disabled={!canEdit} onClick={toggle}
          className={`relative h-5 w-9 shrink-0 rounded-full transition disabled:opacity-60 ${available ? "bg-[#08788B]" : "bg-slate-300"}`}>
          <span className={`absolute top-0.5 h-4 w-4 rounded-full bg-white shadow transition-all ${available ? "left-[1.125rem]" : "left-0.5"}`} />
        </button>
        <span className="text-[13px] font-semibold text-[#0F172A]">{label}</span>
      </div>
      <div className="min-w-0 flex-1 space-y-1.5">
        {sorted.length === 0 && <p className="pt-1 text-[13px] text-[#64748B]">Not available</p>}
        {sorted.map((s) => (
          <div key={s.key} className={`flex flex-wrap items-center gap-1.5 ${s.kind === "Break" ? "pl-4" : ""}`}>
            <span className={`w-14 text-[11px] font-semibold uppercase ${s.kind === "Break" ? "text-amber-700" : "text-[#08788B]"}`}>{s.kind === "Break" ? "Break" : "Free"}</span>
            {canEdit ? (
              <>
                <input type="time" step="900" value={s.start} aria-label={`${label} ${s.kind} start`} onChange={(e) => set(s.key, { start: e.target.value })} className={timeInput(slotInvalid(s))} />
                <span className="text-slate-400">–</span>
                <input type="time" step="900" value={s.end} aria-label={`${label} ${s.kind} end`} onChange={(e) => set(s.key, { end: e.target.value })} className={timeInput(slotInvalid(s))} />
                <button type="button" aria-label={`Remove ${label} ${formatTime(s.start)} slot`} onClick={() => onChange(slots.filter((x) => x.key !== s.key))}
                  className="grid h-7 w-7 place-items-center rounded-lg text-slate-400 hover:bg-rose-50 hover:text-rose-600"><X className="h-3.5 w-3.5" /></button>
              </>
            ) : (
              <span className="text-[13px] text-slate-700">{formatTime(s.start)} – {formatTime(s.end)}</span>
            )}
          </div>
        ))}
        {canEdit && (
          <div className="flex flex-wrap items-center gap-1.5 pt-0.5">
            <button type="button" onClick={() => add("Available")} className="inline-flex h-7 items-center gap-1 rounded-lg px-2 text-[12px] font-semibold text-[#08788B] hover:bg-[#E6F4F6]"><Plus className="h-3 w-3" aria-hidden="true" />Time slot</button>
            {available && <button type="button" onClick={() => add("Break")} className="inline-flex h-7 items-center gap-1 rounded-lg px-2 text-[12px] font-semibold text-amber-700 hover:bg-amber-50"><Plus className="h-3 w-3" aria-hidden="true" />Break</button>}
            {slots.length > 0 && (
              <label className="ml-auto inline-flex items-center gap-1 text-[12px] text-slate-500">
                <Copy className="h-3 w-3" aria-hidden="true" />
                <select value="" onChange={(e) => e.target.value && onCopy(e.target.value)} aria-label={`Copy ${label} to`}
                  className="h-7 rounded-lg border border-[#E2E8F0] bg-white px-1.5 text-[12px] outline-none">
                  <option value="">Copy to…</option>
                  <option value="weekdays">Weekdays</option>
                  <option value="all">Every day</option>
                  {WEEK_DAYS.filter((d) => d.day !== day).map((d) => <option key={d.day} value={d.day}>{d.label}</option>)}
                </select>
              </label>
            )}
          </div>
        )}
      </div>
    </li>
  );
}

function Conflicts({ conflicts }) {
  if (!conflicts.length) return null;
  return (
    <Card className="border-amber-200 bg-amber-50/60">
      <div className="flex items-start gap-2.5 p-4">
        <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-amber-600" aria-hidden="true" />
        <div className="min-w-0">
          <p className="text-[13px] font-semibold text-amber-900">
            {conflicts.length} upcoming class{conflicts.length === 1 ? "" : "es"} outside your availability
          </p>
          <p className="mt-0.5 text-[12px] text-amber-800">They were kept, not cancelled. Reschedule them or widen your availability.</p>
          <ul className="mt-2 space-y-1 text-[12px] text-amber-900">
            {conflicts.slice(0, 6).map((c) => (
              <li key={c.liveClassId} className="truncate">{c.date} · {formatTime(c.start)}–{formatTime(c.end)} · {c.classTitle} <span className="text-amber-700">({c.batchName})</span></li>
            ))}
            {conflicts.length > 6 && <li className="text-amber-700">and {conflicts.length - 6} more</li>}
          </ul>
        </div>
      </div>
    </Card>
  );
}

function Exceptions({ exceptions, canEdit, onAdd, onRemove }) {
  const today = new Date().toISOString().slice(0, 10);
  const [form, setForm] = useState({ kind: "Unavailable", startDate: today, endDate: today, wholeDay: true, start: "09:00", end: "13:00", reason: "" });
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const set = (patch) => setForm((f) => ({ ...f, ...patch }));
  const wholeDayAllowed = form.kind !== "ExtraAvailability";
  const timed = form.kind === "ExtraAvailability" || (form.kind === "Unavailable" && !form.wholeDay);

  const submit = async (e) => {
    e.preventDefault();
    setError("");
    if (form.endDate < form.startDate) return setError("The end date can't be before the start date.");
    if (timed && toMinutes(form.end) - toMinutes(form.start) < 15) return setError("The end time must be at least 15 minutes after the start.");
    setBusy(true);
    try {
      await onAdd({
        kind: form.kind, startDate: form.startDate, endDate: form.endDate,
        start: timed ? form.start : null, end: timed ? form.end : null, reason: form.reason.trim() || null,
      });
      set({ reason: "" });
    } catch (err) {
      setError(err?.message || "The exception could not be added.");
    } finally {
      setBusy(false);
    }
  };

  const input = "h-8 w-full rounded-lg border border-[#E2E8F0] px-2 text-[13px] outline-none focus:border-[#08788B]";
  return (
    <Card>
      <CardHeader Icon={CalendarOff} title="Leave & exceptions" subtitle="Date-specific changes to your weekly free time" />
      <div className="space-y-3 px-4 pb-4">
        {exceptions.length === 0 ? (
          <EmptyState title="No upcoming exceptions" />
        ) : (
          <ul className="divide-y divide-[#E2E8F0] rounded-xl border border-[#E2E8F0]">
            {exceptions.map((x) => (
              <li key={x.exceptionId} className="flex items-start gap-2 px-3 py-2">
                <div className="min-w-0 flex-1">
                  <p className="text-[13px] font-semibold text-[#0F172A]">{KIND_LABEL[x.kind] ?? x.kind}</p>
                  <p className="text-[12px] text-[#64748B]">
                    {x.startDate === x.endDate ? x.startDate : `${x.startDate} → ${x.endDate}`}
                    {x.start ? ` · ${formatTime(x.start)}–${formatTime(x.end)}` : " · whole day"}
                  </p>
                  {x.reason && <p className="truncate text-[12px] text-slate-500">{x.reason}</p>}
                </div>
                {canEdit && (
                  <button type="button" aria-label="Remove exception" onClick={() => onRemove(x.exceptionId)}
                    className="grid h-7 w-7 shrink-0 place-items-center rounded-lg text-slate-400 hover:bg-rose-50 hover:text-rose-600"><Trash2 className="h-3.5 w-3.5" /></button>
                )}
              </li>
            ))}
          </ul>
        )}

        {canEdit && (
          <form onSubmit={submit} className="space-y-2 rounded-xl bg-slate-50 p-3">
            <div className="grid grid-cols-2 gap-2">
              <label className="col-span-2 block text-[12px] font-semibold text-[#64748B]">Type
                <select value={form.kind} onChange={(e) => set({ kind: e.target.value })} className={`${input} mt-1 bg-white`}>
                  {EXCEPTION_KINDS.map((k) => <option key={k.value} value={k.value}>{k.label}</option>)}
                </select>
              </label>
              <label className="block text-[12px] font-semibold text-[#64748B]">From
                <input type="date" min={today} value={form.startDate} onChange={(e) => set({ startDate: e.target.value, endDate: e.target.value > form.endDate ? e.target.value : form.endDate })} className={`${input} mt-1 bg-white`} />
              </label>
              <label className="block text-[12px] font-semibold text-[#64748B]">To
                <input type="date" min={form.startDate} value={form.endDate} onChange={(e) => set({ endDate: e.target.value })} className={`${input} mt-1 bg-white`} />
              </label>
            </div>
            {wholeDayAllowed && form.kind === "Unavailable" && (
              <label className="flex items-center gap-2 text-[12px] text-slate-700">
                <input type="checkbox" checked={form.wholeDay} onChange={(e) => set({ wholeDay: e.target.checked })} className="accent-[#08788B]" />Whole day
              </label>
            )}
            {timed && (
              <div className="grid grid-cols-2 gap-2">
                <label className="block text-[12px] font-semibold text-[#64748B]">Start
                  <input type="time" step="900" value={form.start} onChange={(e) => set({ start: e.target.value })} className={`${input} mt-1 bg-white`} />
                </label>
                <label className="block text-[12px] font-semibold text-[#64748B]">End
                  <input type="time" step="900" value={form.end} onChange={(e) => set({ end: e.target.value })} className={`${input} mt-1 bg-white`} />
                </label>
              </div>
            )}
            <input value={form.reason} maxLength={300} onChange={(e) => set({ reason: e.target.value })} placeholder="Reason (optional)" aria-label="Reason" className={`${input} bg-white`} />
            {error && <p role="alert" className="text-[12px] font-medium text-rose-600">{error}</p>}
            <button type="submit" disabled={busy}
              className="inline-flex h-8 w-full items-center justify-center gap-1.5 rounded-lg border border-[#08788B] bg-white text-[13px] font-semibold text-[#08788B] hover:bg-[#E6F4F6] disabled:opacity-50">
              {busy ? <Loader2 className="h-3.5 w-3.5 animate-spin" aria-hidden="true" /> : <Plus className="h-3.5 w-3.5" aria-hidden="true" />}Add exception
            </button>
          </form>
        )}
      </div>
    </Card>
  );
}

function CompactAvailability({ draft, availability, loading, error, onEdit }) {
  const upcoming = availability?.exceptions ?? [];
  return (
    <Card>
      <CardHeader Icon={Clock} title="My Free Time" subtitle="Weekly availability"
        action={<button type="button" onClick={onEdit} className="h-8 rounded-lg border border-[#E2E8F0] px-3 text-[12px] font-semibold text-[#08788B] hover:bg-[#E6F4F6]">Edit</button>} />
      <div className="px-4 pb-4">
        {loading ? (
          <div className="space-y-1.5">{[0, 1, 2, 3].map((i) => <div key={i} className="h-6 animate-pulse rounded bg-slate-100" />)}</div>
        ) : error ? (
          <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{error}</p>
        ) : (
          <>
            <ul className="space-y-1.5">
              {WEEK_DAYS.map(({ day, short }) => {
                const slots = (draft.find((d) => d.day === day)?.slots ?? []).filter((s) => s.kind === "Available")
                  .sort((a, b) => toMinutes(a.start) - toMinutes(b.start));
                return (
                  <li key={day} className="flex items-start gap-2 text-[12px]">
                    <span className="w-8 shrink-0 pt-0.5 font-semibold text-[#0F172A]">{short}</span>
                    <span className="flex min-w-0 flex-1 flex-wrap gap-1">
                      {slots.length === 0
                        ? <span className="pt-0.5 text-slate-400">Not available</span>
                        : slots.map((s) => <span key={s.key} className="rounded-md bg-[#E6F4F6] px-1.5 py-0.5 font-medium text-[#065F6E]">{formatTime(s.start)}–{formatTime(s.end)}</span>)}
                    </span>
                  </li>
                );
              })}
            </ul>
            {upcoming.length > 0 && (
              <p className="mt-2.5 rounded-lg bg-slate-50 px-2.5 py-1.5 text-[12px] text-slate-600">
                {upcoming.length} upcoming exception{upcoming.length === 1 ? "" : "s"} (leave or changed hours)
              </p>
            )}
            {(availability?.conflicts?.length ?? 0) > 0 && (
              <p className="mt-2 flex items-start gap-1.5 rounded-lg bg-amber-50 px-2.5 py-1.5 text-[12px] text-amber-800">
                <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                {availability.conflicts.length} class{availability.conflicts.length === 1 ? "" : "es"} outside your availability
              </p>
            )}
          </>
        )}
      </div>
    </Card>
  );
}
