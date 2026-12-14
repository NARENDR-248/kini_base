import { useEffect, useMemo, useState } from "react";
import PropTypes from "prop-types";
import { AlertTriangle, CheckCircle2, ClipboardCheck, Loader2, Send, Users, X } from "lucide-react";
import Modal from "@shared/components/Modal";
import { moduleProgressApi, REPORT_STATUSES, MODULE_STATUS_LABELS } from "../services/moduleProgressApi";

const REMARKS_LIMIT = 2000;

function AttendanceSummary({ attendance }) {
  if (!attendance) return null;
  const items = [
    ["Present", attendance.present, "text-emerald-700 bg-emerald-50 dark:bg-emerald-500/10 dark:text-emerald-300"],
    ["Late", attendance.late, "text-amber-700 bg-amber-50 dark:bg-amber-500/10 dark:text-amber-300"],
    ["Absent", attendance.absent, "text-rose-700 bg-rose-50 dark:bg-rose-500/10 dark:text-rose-300"],
    ["Excused", attendance.excused, "text-slate-700 bg-slate-100 dark:bg-slate-800 dark:text-slate-300"],
    ["Left early", attendance.leftEarly, "text-orange-700 bg-orange-50 dark:bg-orange-500/10 dark:text-orange-300"],
    ["Not marked", attendance.pending, "text-slate-600 bg-slate-100 dark:bg-slate-800 dark:text-slate-300"],
  ];
  return (
    <section aria-label="Attendance" className="rounded-2xl border border-slate-200 bg-white p-3 dark:border-slate-800 dark:bg-slate-900">
      <h4 className="mb-2 flex items-center gap-1.5 text-xs font-semibold text-slate-700 dark:text-slate-200">
        <Users className="h-3.5 w-3.5" aria-hidden="true" /> Attendance ({attendance.total ?? 0} students)
      </h4>
      <ul className="flex flex-wrap gap-1.5">
        {items.map(([label, value, tone]) => (
          <li key={label} className={`rounded-full px-2.5 py-1 text-[11px] font-semibold ${tone}`}>{label}: {value ?? 0}</li>
        ))}
      </ul>
      <p className="mt-2 text-[11px] text-slate-500 dark:text-slate-400">
        Students are credited for a topic only when they were present or late in a class that covered it.
      </p>
    </section>
  );
}

AttendanceSummary.propTypes = { attendance: PropTypes.object };

function SubmittedReport({ report }) {
  const status = REPORT_STATUSES.find((s) => s.value === report.status);
  return (
    <div className="space-y-3">
      <div className="flex items-start gap-2 rounded-2xl border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-900 dark:border-emerald-500/30 dark:bg-emerald-500/10 dark:text-emerald-100">
        <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
        <div>
          <p className="font-semibold">Report submitted: {status?.label ?? report.status}</p>
          <p className="text-xs">
            Module status after this class: {MODULE_STATUS_LABELS[report.moduleStatusAfter] ?? report.moduleStatusAfter}
            {report.submittedAtUtc ? ` · ${new Date(report.submittedAtUtc).toLocaleString()}` : ""}
          </p>
        </div>
      </div>
      <section className="rounded-2xl border border-slate-200 bg-white p-3 dark:border-slate-800 dark:bg-slate-900">
        <h4 className="mb-2 text-xs font-semibold text-slate-700 dark:text-slate-200">Topics covered</h4>
        {report.coveredTopics?.length ? (
          <ul className="space-y-1 text-sm text-slate-700 dark:text-slate-200">
            {report.coveredTopics.map((t) => <li key={t.topicId}>{t.topicNumber}. {t.topicName}{t.isMandatory ? "" : " (optional)"}</li>)}
          </ul>
        ) : <p className="text-sm text-slate-500">No topics (class not conducted).</p>}
      </section>
      {report.remarks ? (
        <section className="rounded-2xl border border-slate-200 bg-white p-3 dark:border-slate-800 dark:bg-slate-900">
          <h4 className="mb-1 text-xs font-semibold text-slate-700 dark:text-slate-200">Mentor remarks</h4>
          <p className="whitespace-pre-wrap text-sm text-slate-700 dark:text-slate-200">{report.remarks}</p>
        </section>
      ) : null}
    </div>
  );
}

SubmittedReport.propTypes = { report: PropTypes.object.isRequired };

/**
 * Class completion report (mentor or organization admin). The server decides what the report means for
 * module and student progress; this form only says what happened in the class.
 */
export default function ClassReportDialog({ open, liveClassId, onClose, onSubmitted }) {
  const [state, setState] = useState({ status: "idle", data: null, error: "" });
  const [status, setStatus] = useState("");
  const [topicIds, setTopicIds] = useState([]);
  const [remarks, setRemarks] = useState("");
  const [saving, setSaving] = useState(false);
  const [submitError, setSubmitError] = useState("");
  const [fieldError, setFieldError] = useState("");

  useEffect(() => {
    if (!open || !liveClassId) return undefined;
    let active = true;
    Promise.resolve()
      .then(() => {
        if (!active) return null;
        setState({ status: "loading", data: null, error: "" });
        setStatus(""); setTopicIds([]); setRemarks(""); setSubmitError(""); setFieldError("");
        return moduleProgressApi.reportContext(liveClassId);
      })
      .then((data) => { if (active && data) setState({ status: "ready", data, error: "" }); })
      .catch((error) => { if (active) setState({ status: "error", data: null, error: error.message }); });
    return () => { active = false; };
  }, [open, liveClassId]);

  const context = state.data;
  const topics = useMemo(() => context?.topics ?? [], [context]);
  const notConducted = status === "NotConducted";
  const uncoveredMandatory = useMemo(
    () => topics.filter((t) => t.isMandatory && !t.isCovered && !topicIds.includes(t.topicId)),
    [topics, topicIds],
  );
  const isRevision = context?.classType === "Revision";

  const toggleTopic = (id) => {
    setFieldError("");
    setTopicIds((current) => (current.includes(id) ? current.filter((x) => x !== id) : [...current, id]));
  };

  const submit = async () => {
    setSubmitError("");
    if (!status) return setFieldError("Choose what happened in this class.");
    if (!notConducted && topics.length > 0 && topicIds.length === 0) return setFieldError("Select the topics that were covered.");
    setSaving(true);
    try {
      const report = await moduleProgressApi.submitReport(liveClassId, {
        status,
        topicIds: notConducted ? [] : topicIds,
        remarks: remarks.trim() || null,
      });
      onSubmitted?.(report);
      setState((current) => ({ ...current, data: { ...current.data, canSubmit: false, report, moduleStatus: report?.moduleStatusAfter || current.data?.moduleStatus } }));
    } catch (error) {
      setSubmitError(error.message);
    } finally {
      setSaving(false);
    }
  };

  const canSubmit = state.status === "ready" && context?.canSubmit && !context?.report;

  return (
    <Modal
      open={open}
      onClose={onClose}
      trapFocus
      ariaLabelledBy="class-report-title"
      title={<span id="class-report-title">Class completion report</span>}
      description={context ? `${context.classTitle} · ${context.moduleName}` : "What was taught in this class"}
      size="lg"
      footer={(
        <div className="flex items-center justify-end gap-2">
          <button type="button" onClick={onClose} className="inline-flex h-10 items-center gap-1.5 rounded-xl border border-slate-200 bg-white px-4 text-sm font-semibold text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200">
            <X className="h-4 w-4" aria-hidden="true" /> Close
          </button>
          {canSubmit ? (
            <button type="button" onClick={submit} disabled={saving} className="inline-flex h-10 items-center gap-1.5 rounded-xl bg-[#0f55f7] px-4 text-sm font-semibold text-white hover:bg-[#0b47d1] disabled:cursor-not-allowed disabled:opacity-60">
              {saving ? <Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> : <Send className="h-4 w-4" aria-hidden="true" />}
              {saving ? "Submitting…" : "Submit report"}
            </button>
          ) : null}
        </div>
      )}
    >
      {state.status === "loading" || state.status === "idle" ? (
        <p className="flex items-center gap-2 py-8 text-sm text-slate-500" role="status"><Loader2 className="h-4 w-4 animate-spin" aria-hidden="true" /> Loading class details…</p>
      ) : state.status === "error" ? (
        <p className="flex items-start gap-2 rounded-2xl border border-rose-200 bg-rose-50 p-3 text-sm text-rose-800 dark:border-rose-500/30 dark:bg-rose-500/10 dark:text-rose-200" role="alert">
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" /> {state.error}
        </p>
      ) : (
        <div className="space-y-3">
          <div className="flex flex-wrap items-center gap-2 text-xs">
            <span className={`rounded-full px-2.5 py-1 font-semibold ${isRevision ? "bg-violet-100 text-violet-700 dark:bg-violet-500/15 dark:text-violet-300" : "bg-blue-100 text-blue-700 dark:bg-blue-500/15 dark:text-blue-300"}`}>
              {isRevision ? "Revision class" : "Regular class"}
            </span>
            <span className="rounded-full bg-slate-100 px-2.5 py-1 font-semibold text-slate-700 dark:bg-slate-800 dark:text-slate-200">
              Module: {MODULE_STATUS_LABELS[context.moduleStatus] ?? context.moduleStatus}
            </span>
          </div>
          {isRevision ? (
            <p className="text-xs text-slate-500 dark:text-slate-400">Revision classes count towards students who attend them, but never change the curriculum or mentor progress.</p>
          ) : null}

          {context.report ? <SubmittedReport report={context.report} /> : !context.canSubmit ? (
            <p className="rounded-2xl border border-amber-200 bg-amber-50 p-3 text-sm text-amber-900 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-100" role="status">{context.cannotSubmitReason}</p>
          ) : (
            <>
              <fieldset className="space-y-2">
                <legend className="mb-1 text-sm font-semibold text-slate-800 dark:text-slate-100">What happened in this class? *</legend>
                <div className="grid gap-2 sm:grid-cols-3">
                  {REPORT_STATUSES.map((s) => (
                    <label key={s.value} className={`cursor-pointer rounded-2xl border p-3 text-sm transition ${status === s.value ? "border-[#0f55f7] bg-blue-50 dark:bg-blue-500/10" : "border-slate-200 bg-white hover:border-slate-300 dark:border-slate-700 dark:bg-slate-900"}`}>
                      <span className="flex items-center gap-2 font-semibold text-slate-800 dark:text-slate-100">
                        <input type="radio" name="report-status" value={s.value} checked={status === s.value} onChange={() => { setStatus(s.value); setFieldError(""); }} />
                        {s.label}
                      </span>
                      <span className="mt-1 block text-xs text-slate-500 dark:text-slate-400">{s.hint}</span>
                    </label>
                  ))}
                </div>
              </fieldset>

              <fieldset disabled={notConducted} className="space-y-2 disabled:opacity-50">
                <legend className="mb-1 text-sm font-semibold text-slate-800 dark:text-slate-100">Topics covered{topics.length && !notConducted ? " *" : ""}</legend>
                {topics.length === 0 ? <p className="text-sm text-slate-500">This module has no topics.</p> : (
                  <ul className="grid gap-1.5 sm:grid-cols-2">
                    {topics.map((t) => (
                      <li key={t.topicId}>
                        <label className="flex cursor-pointer items-start gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-900">
                          <input type="checkbox" className="mt-0.5" checked={topicIds.includes(t.topicId)} onChange={() => toggleTopic(t.topicId)} />
                          <span className="min-w-0">
                            <span className="text-slate-800 dark:text-slate-100">{t.topicNumber}. {t.topicName}</span>
                            <span className="ml-1 text-[11px] text-slate-500">{t.isMandatory ? "mandatory" : "optional"}{t.isCovered ? " · covered earlier" : ""}</span>
                          </span>
                        </label>
                      </li>
                    ))}
                  </ul>
                )}
                {status === "FullyCompleted" && !isRevision && uncoveredMandatory.length > 0 ? (
                  <p className="flex items-start gap-1.5 text-xs font-medium text-amber-700 dark:text-amber-300" role="status">
                    <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden="true" />
                    Still not covered: {uncoveredMandatory.map((t) => t.topicName).join(", ")}. The module can only be marked fully completed once every mandatory topic has been taught.
                  </p>
                ) : null}
              </fieldset>

              <label className="block space-y-1.5 text-sm font-semibold text-slate-800 dark:text-slate-100">
                <span>Remarks</span>
                <textarea rows={3} maxLength={REMARKS_LIMIT} value={remarks} onChange={(e) => setRemarks(e.target.value)} placeholder="What went well, what to pick up next time…" className="w-full resize-none rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm font-normal outline-none focus:border-[#0f55f7] dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100" />
                <span className="block text-right text-[11px] font-normal text-slate-400">{remarks.length}/{REMARKS_LIMIT}</span>
              </label>

              {fieldError ? <p className="text-sm font-medium text-rose-600" role="alert">{fieldError}</p> : null}
              {submitError ? (
                <p className="flex items-start gap-2 rounded-2xl border border-rose-200 bg-rose-50 p-3 text-sm text-rose-800 dark:border-rose-500/30 dark:bg-rose-500/10 dark:text-rose-200" role="alert">
                  <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" /> {submitError}
                </p>
              ) : null}
            </>
          )}

          <AttendanceSummary attendance={context.attendance} />
          <p className="flex items-center gap-1.5 text-[11px] text-slate-500 dark:text-slate-400">
            <ClipboardCheck className="h-3.5 w-3.5" aria-hidden="true" /> One report per class. Progress is calculated by Kini from reports and attendance.
          </p>
        </div>
      )}
    </Modal>
  );
}

ClassReportDialog.propTypes = {
  open: PropTypes.bool.isRequired,
  liveClassId: PropTypes.oneOfType([PropTypes.number, PropTypes.string]),
  onClose: PropTypes.func.isRequired,
  onSubmitted: PropTypes.func,
};
