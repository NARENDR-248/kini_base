import { useState } from "react";
import toast from "react-hot-toast";
import { Check, CheckCircle2, ClipboardCheck, Clock3, Flag, Loader2, X } from "lucide-react";
import Modal from "@shared/components/Modal";
import { teachingApi } from "../services/teachingApi";
import { ACTIVITIES, FLAG_TEXT, dayLabel, localTime } from "../utils/teaching";
import { formatHours, formatTime } from "../utils/planning";
import { Card, CardHeader, EmptyState } from "./PlanningUi";

const approveBtn = "inline-flex h-8 items-center gap-1 rounded-lg bg-[#08788B] px-3 text-[12px] font-semibold text-white hover:bg-[#066575]";
const rejectBtn = "inline-flex h-8 items-center gap-1 rounded-lg border border-slate-300 px-3 text-[12px] font-semibold text-slate-700 hover:bg-slate-50";

/** Flagged sessions, time corrections and additional work waiting for a decision. */
export default function InstituteReview({ queue, loading, error, canReview, onDecided }) {
  const [decision, setDecision] = useState(null); // { kind, id, approve, title, summary, maxMinutes }

  if (error) return <p role="alert" className="rounded-xl bg-rose-50 px-4 py-3 text-[13px] text-rose-700">{error.message}</p>;
  if (!queue) return <div className="space-y-3" role="status" aria-label="Loading reviews">{[0, 1, 2].map((i) => <div key={i} className="h-24 animate-pulse rounded-xl bg-slate-100" />)}</div>;

  const { sessions, corrections, workLogs } = queue;
  if (!sessions.length && !corrections.length && !workLogs.length)
    return <EmptyState title="Nothing to review" text="Flagged classes, time corrections and additional work from mentors appear here." />;

  const actions = (item) => canReview && (
    <div className="flex shrink-0 gap-2">
      <button type="button" className={rejectBtn} aria-label={`Reject ${item.title}`} onClick={() => setDecision({ ...item, approve: false })}><X className="h-3.5 w-3.5" aria-hidden="true" />Reject</button>
      <button type="button" className={approveBtn} aria-label={`Approve ${item.title}`} onClick={() => setDecision({ ...item, approve: true })}><Check className="h-3.5 w-3.5" aria-hidden="true" />Approve</button>
    </div>
  );

  return (
    <div className={`space-y-4 ${loading ? "opacity-60" : ""}`} aria-busy={loading}>
      {!canReview && <p className="rounded-xl bg-slate-100 px-4 py-2.5 text-[13px] text-slate-700">You can see these items, but approving them needs permission to edit attendance.</p>}

      {sessions.length > 0 && (
        <Card>
          <CardHeader Icon={Flag} title={`Classes to verify (${sessions.length})`} subtitle="Not counted as teaching hours until approved" />
          <ul className="divide-y divide-[#E2E8F0] border-t border-[#E2E8F0]">
            {sessions.map((s) => (
              <Row key={s.classSessionId} title={s.classTitle} meta={`${s.mentorName} · ${s.batchName} · ${dayLabel(s.date)}`}
                action={actions({ kind: "session", id: s.classSessionId, title: s.classTitle, maxMinutes: s.creditedMinutes,
                  summary: `${s.mentorName} taught for ${formatHours(s.actualMinutes)} of a ${formatHours(s.scheduledMinutes)} class.` })}>
                <p>Scheduled {formatTime(s.start)}–{formatTime(s.end)} · taught {localTime(s.startedAtUtc)}–{localTime(s.endedAtUtc)} ({formatHours(s.actualMinutes)})</p>
                {s.flags.length > 0 && <p className="font-semibold text-amber-800">{s.flags.map((f) => FLAG_TEXT[f] ?? f).join(" · ")}</p>}
              </Row>
            ))}
          </ul>
        </Card>
      )}

      {corrections.length > 0 && (
        <Card>
          <CardHeader Icon={Clock3} title={`Time corrections (${corrections.length})`} subtitle="Approving replaces the recorded times and verifies the class" />
          <ul className="divide-y divide-[#E2E8F0] border-t border-[#E2E8F0]">
            {corrections.map((c) => (
              <Row key={c.correctionId} title={c.classTitle} meta={`${c.mentorName} · ${c.batchName} · ${dayLabel(c.date)}`}
                action={actions({ kind: "correction", id: c.correctionId, title: c.classTitle,
                  summary: `${c.mentorName} asks to record ${localTime(c.requestedStartUtc)}–${localTime(c.requestedEndUtc)} (${formatHours(c.requestedMinutes)}).` })}>
                <p>Recorded {c.recordedStartUtc ? `${localTime(c.recordedStartUtc)}–${localTime(c.recordedEndUtc)}` : "without a check-in"} → <span className="font-semibold">{localTime(c.requestedStartUtc)}–{localTime(c.requestedEndUtc)}</span> · scheduled {formatTime(c.scheduledStart)}–{formatTime(c.scheduledEnd)}</p>
                <p className="break-words">Reason: {c.reason}</p>
              </Row>
            ))}
          </ul>
        </Card>
      )}

      {workLogs.length > 0 && (
        <Card>
          <CardHeader Icon={ClipboardCheck} title={`Additional work (${workLogs.length})`} subtitle="Added to approved academic work, not to teaching hours" />
          <ul className="divide-y divide-[#E2E8F0] border-t border-[#E2E8F0]">
            {workLogs.map((w) => (
              <Row key={w.workLogId} title={`${ACTIVITIES[w.activity] ?? w.activity} · ${formatHours(w.minutes)}`} meta={`${w.mentorName} · ${dayLabel(w.date)}`}
                action={actions({ kind: "work", id: w.workLogId, title: ACTIVITIES[w.activity] ?? w.activity, summary: `${w.mentorName}, ${formatHours(w.minutes)} on ${dayLabel(w.date)}.` })}>
                <p className="break-words">{w.description}</p>
              </Row>
            ))}
          </ul>
        </Card>
      )}

      <Modal open={Boolean(decision)} onClose={() => setDecision(null)} compact size="sm"
        title={decision ? `${decision.approve ? "Approve" : "Reject"}: ${decision.title}` : ""} description={decision?.summary}>
        {decision && <DecisionForm key={`${decision.kind}${decision.id}${decision.approve}`} decision={decision} onClose={() => setDecision(null)} onDecided={onDecided} />}
      </Modal>
    </div>
  );
}

function Row({ title, meta, action, children }) {
  return (
    <li className="flex flex-wrap items-center gap-3 px-4 py-3">
      <div className="min-w-0 flex-1 basis-64">
        <p className="truncate text-[14px] font-semibold text-[#0F172A]" title={title}>{title}</p>
        <p className="text-[12px] text-[#64748B]">{meta}</p>
        <div className="mt-1 space-y-0.5 text-[12px] text-slate-700">{children}</div>
      </div>
      {action}
    </li>
  );
}

function DecisionForm({ decision, onClose, onDecided }) {
  const { kind, id, approve, maxMinutes } = decision;
  const asksMinutes = approve && kind === "session";
  const [note, setNote] = useState("");
  const [minutes, setMinutes] = useState(String(maxMinutes ?? ""));
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState(null);
  const minutesOk = !asksMinutes || (minutes !== "" && Number.isInteger(Number(minutes)) && Number(minutes) >= 0 && Number(minutes) <= maxMinutes);

  const submit = async (event) => {
    event.preventDefault();
    setSaving(true);
    setError(null);
    try {
      await teachingApi.review(kind, id, { approve, note: note.trim() || null, creditedMinutes: asksMinutes ? Number(minutes) : null });
      toast.success(approve ? "Approved." : "Rejected. The mentor can see your note.");
      onDecided();
      onClose();
    } catch (err) {
      setError(err);
      setSaving(false);
      // Someone else decided first: show the current list behind the message.
      if (err.status === 409) onDecided();
    }
  };

  return (
    <form onSubmit={submit} className="space-y-3">
      {asksMinutes && (
        <label className="block text-[12px] font-semibold text-[#64748B]">Minutes that count (at most {maxMinutes})
          <input type="number" min={0} max={maxMinutes} step={1} value={minutes} onChange={(e) => setMinutes(e.target.value)}
            className="mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] px-3 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15" />
        </label>
      )}
      <label className="block text-[12px] font-semibold text-[#64748B]">{approve ? "Note for the mentor (optional)" : <>Why is this rejected?<span className="text-rose-500">*</span></>}
        <textarea value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} rows={3}
          className="mt-1 w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-[13px] text-[#0F172A] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15" />
      </label>
      {error && <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[12px] text-rose-700">{error.message}</p>}
      <div className="flex justify-end gap-2">
        <button type="button" onClick={onClose} className="h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold text-slate-700 hover:bg-slate-50">Back</button>
        <button type="submit" disabled={saving || !minutesOk || (!approve && note.trim().length < 3)}
          className={`inline-flex h-9 items-center gap-1.5 rounded-lg px-4 text-[13px] font-semibold text-white disabled:opacity-50 ${approve ? "bg-[#08788B] hover:bg-[#066575]" : "bg-rose-600 hover:bg-rose-700"}`}>
          {saving ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : approve ? <CheckCircle2 className="h-4 w-4" aria-hidden="true" /> : <X className="h-4 w-4" aria-hidden="true" />}
          {approve ? "Approve" : "Reject"}
        </button>
      </div>
    </form>
  );
}
