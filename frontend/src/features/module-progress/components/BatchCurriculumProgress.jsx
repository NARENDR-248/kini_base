import { useCallback, useContext, useEffect, useState } from "react";
import PropTypes from "prop-types";
import toast from "react-hot-toast";
import { AlertTriangle, CheckCircle2, Lock, RefreshCw } from "lucide-react";
import Modal from "@shared/components/Modal";
import { AuthContext } from "@shared/context/AuthContextValue";
import { ROLES } from "@shared/constants/roles";
import { mentorService } from "@shared/services/mentorService";
import ProgressBar from "./ProgressBar";
import { moduleProgressApi, formatPercent, MODULE_STATUS_LABELS } from "../services/moduleProgressApi";

const STATUS_CLASS = {
  Completed: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300",
  InProgress: "bg-orange-50 text-orange-700 dark:bg-orange-500/10 dark:text-orange-300",
  Pending: "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300",
};
const CLOSED = ["Completed", "Cancelled"];
const toRows = (payload) => (Array.isArray(payload) ? payload : Array.isArray(payload?.data) ? payload.data : Array.isArray(payload?.items) ? payload.items : []);
const avg = (value) => (value == null ? "—" : formatPercent(value));

function Section({ title, children, action }) {
  return (
    <section className="rounded-xl border bg-white shadow-sm dark:border-slate-700 dark:bg-slate-900">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b px-4 py-3 dark:border-slate-700">
        <h2 className="text-sm font-semibold">{title}</h2>
        {action}
      </div>
      <div className="p-4">{children}</div>
    </section>
  );
}
Section.propTypes = { title: PropTypes.string.isRequired, children: PropTypes.node, action: PropTypes.node };

// Curriculum progress for one batch, from GET /api/v1/progress/batches/{id}. Every
// number is computed by the server from the batch's approved syllabus version, class
// completion reports and attendance. Org admins can also pin the syllabus version,
// reassign a module's mentor and close the batch; the server checks those rights again.
export default function BatchCurriculumProgress({ batchId }) {
  // Without an auth context (e.g. embedded in a test) nothing admin-only is shown.
  const user = useContext(AuthContext)?.user;
  const isOrgAdmin = user?.role === ROLES.ORG_ADMIN;
  const [state, setState] = useState({ status: "loading", data: null, error: null });
  const [attempt, setAttempt] = useState(0);
  const [versions, setVersions] = useState([]);
  const [mentors, setMentors] = useState([]);
  const [busy, setBusy] = useState("");
  const [closeOpen, setCloseOpen] = useState(false);
  const [closeReason, setCloseReason] = useState("");
  const [closeError, setCloseError] = useState("");

  const reload = useCallback(() => setAttempt((value) => value + 1), []);

  useEffect(() => {
    let active = true;
    moduleProgressApi.batch(batchId)
      .then((data) => { if (active) setState({ status: "ready", data, error: null }); })
      .catch((error) => { if (active) setState({ status: "error", data: null, error }); });
    return () => { active = false; };
  }, [batchId, attempt]);

  const courseId = state.data?.courseId;
  useEffect(() => {
    if (!isOrgAdmin || !courseId) return undefined;
    let active = true;
    moduleProgressApi.syllabusVersions(courseId)
      .then((rows) => { if (active) setVersions((Array.isArray(rows) ? rows : []).filter((version) => version.status === "Published" || version.status === "Superseded")); })
      .catch(() => { if (active) setVersions([]); });
    mentorService.getMentors({ PageNumber: 1, PageSize: 1000, SortBy: "MentorName", IsDescending: false })
      .then((result) => { if (active) setMentors(toRows(result?.data ?? result).map((row) => ({ id: row.mentorId ?? row.id, name: row.mentorName ?? row.name ?? `${row.firstName ?? ""} ${row.lastName ?? ""}`.trim() })).filter((row) => row.id != null)); })
      .catch(() => { if (active) setMentors([]); });
    return () => { active = false; };
  }, [isOrgAdmin, courseId]);

  const run = async (key, action, success) => {
    setBusy(key);
    try {
      const result = await action();
      if (result && result.batchId) setState({ status: "ready", data: result, error: null });
      else reload();
      toast.success(success);
      return true;
    } catch (error) {
      toast.error(error?.message || "Something went wrong.");
      return false;
    } finally {
      setBusy("");
    }
  };

  if (state.status === "loading") return <div className="h-40 animate-pulse rounded-xl bg-slate-100 dark:bg-slate-800" role="status" aria-label="Loading curriculum progress" />;
  if (state.status === "error") {
    return (
      <div role="alert" className="flex items-center justify-between gap-3 rounded-xl border border-rose-200 bg-rose-50/70 px-4 py-3 text-sm text-rose-700">
        <span className="flex items-center gap-2"><AlertTriangle className="h-4 w-4 shrink-0" />{state.error?.message || "Curriculum progress is unavailable."}</span>
        <button type="button" onClick={() => { setState({ status: "loading", data: null, error: null }); reload(); }} className="inline-flex items-center gap-1 rounded-lg border border-rose-200 bg-white px-3 py-1.5 text-xs font-bold hover:bg-rose-100"><RefreshCw className="h-3.5 w-3.5" />Retry</button>
      </div>
    );
  }

  const data = state.data;
  const modules = data.modules ?? [];
  const students = data.students ?? [];
  const mentorRows = data.mentors ?? [];
  const closed = CLOSED.includes(data.batchStatus);
  const curriculum = data.curriculumProgress;

  const submitClose = async () => {
    setCloseError("");
    const force = !data.isCurriculumComplete;
    setBusy("close");
    try {
      const result = await moduleProgressApi.closeBatch(batchId, { force, reason: closeReason.trim() });
      setState({ status: "ready", data: result, error: null });
      setCloseOpen(false);
      setCloseReason("");
      toast.success("Batch closed");
    } catch (error) {
      setCloseError(error?.message || "The batch could not be closed.");
    } finally {
      setBusy("");
    }
  };

  return (
    <div className="space-y-4 lg:space-y-3">
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {[
          ["Curriculum", curriculum?.hasModules ? formatPercent(curriculum.percentage) : "—", curriculum?.hasModules ? `${curriculum.completed} of ${curriculum.total} modules delivered` : "No approved syllabus modules"],
          ["Average student progress", avg(data.averageStudentProgress), `${students.length} active student${students.length === 1 ? "" : "s"}`],
          ["Average mentor progress", avg(data.averageMentorProgress), `${mentorRows.length} mentor${mentorRows.length === 1 ? "" : "s"} with modules`],
          ["Syllabus", data.syllabusVersionNumber ? `v${data.syllabusVersionNumber}` : "—", data.batchStatus || ""],
        ].map(([label, value, sub]) => (
          <div key={label} className="rounded-xl border bg-white px-4 py-3 shadow-sm dark:border-slate-700 dark:bg-slate-900">
            <p className="text-xs font-medium text-slate-500 dark:text-slate-400">{label}</p>
            <p className="mt-1 text-xl font-extrabold tabular-nums text-slate-900 dark:text-white">{value}</p>
            <p className="text-xs text-slate-500 dark:text-slate-400">{sub}</p>
          </div>
        ))}
      </div>

      <Section
        title="Modules"
        action={isOrgAdmin && !closed ? (
          <div className="flex flex-wrap items-center gap-2">
            {versions.length > 0 && (
              <label className="flex items-center gap-2 text-xs text-slate-600 dark:text-slate-300">
                Syllabus version
                <select
                  aria-label="Syllabus version"
                  value={data.syllabusVersionId ?? ""}
                  disabled={busy === "version"}
                  onChange={(event) => run("version", () => moduleProgressApi.assignBatchVersion(batchId, Number(event.target.value)), "Syllabus version updated")}
                  className="rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs dark:border-slate-700 dark:bg-slate-900"
                >
                  {data.syllabusVersionId == null && <option value="">Latest approved</option>}
                  {versions.filter((version) => version.status === "Published" || version.syllabusVersionId === data.syllabusVersionId).map((version) => (
                    <option key={version.syllabusVersionId} value={version.syllabusVersionId}>v{version.versionNumber} ({version.status === "Published" ? "approved" : "superseded"})</option>
                  ))}
                </select>
              </label>
            )}
            <button type="button" onClick={() => { setCloseError(""); setCloseOpen(true); }} className="inline-flex items-center gap-1 rounded-lg border border-slate-200 px-3 py-1.5 text-xs font-bold text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800">
              <Lock className="h-3.5 w-3.5" />Close batch
            </button>
          </div>
        ) : closed ? <span className="text-xs font-semibold text-slate-500">Batch {data.batchStatus.toLowerCase()}</span> : null}
      >
        <div className="mb-3"><ProgressBar value={curriculum} label="Curriculum progress" /></div>
        {modules.length ? (
          <div className="overflow-x-auto">
            <table className="min-w-full border-collapse text-sm">
              <thead>
                <tr className="border-b text-left text-[10px] font-bold uppercase tracking-wider text-slate-500 dark:border-slate-700">
                  <th className="px-2 py-2">Module</th>
                  <th className="px-2 py-2">Status</th>
                  <th className="hidden px-2 py-2 sm:table-cell">Topics</th>
                  <th className="hidden px-2 py-2 md:table-cell">Classes</th>
                  <th className="px-2 py-2">Mentor</th>
                </tr>
              </thead>
              <tbody>
                {modules.map((module) => (
                  <tr key={module.moduleId} className="border-b last:border-0 dark:border-slate-800">
                    <td className="px-2 py-2 font-medium text-slate-800 dark:text-slate-100">{module.sequenceNumber}. {module.moduleName}</td>
                    <td className="px-2 py-2"><span className={`rounded-full px-2 py-0.5 text-xs font-semibold ${STATUS_CLASS[module.status] ?? STATUS_CLASS.Pending}`}>{MODULE_STATUS_LABELS[module.status] ?? module.status}</span></td>
                    <td className="hidden px-2 py-2 tabular-nums text-slate-600 dark:text-slate-300 sm:table-cell">{module.requiredTopics ? `${module.coveredTopics}/${module.requiredTopics}` : "—"}</td>
                    <td className="hidden px-2 py-2 tabular-nums text-slate-600 dark:text-slate-300 md:table-cell">{module.classesHeld}</td>
                    <td className="px-2 py-2">
                      {isOrgAdmin && !closed && module.status !== "Completed" && mentors.length ? (
                        <select
                          aria-label={`Mentor for module ${module.sequenceNumber}`}
                          value={module.assignedMentorId || ""}
                          disabled={busy === `mentor-${module.moduleId}`}
                          onChange={(event) => run(`mentor-${module.moduleId}`, () => moduleProgressApi.assignModuleMentor(batchId, module.moduleId, Number(event.target.value)), "Module mentor updated")}
                          className="w-full max-w-[12rem] rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs dark:border-slate-700 dark:bg-slate-900"
                        >
                          {!module.assignedMentorId && <option value="">Unassigned</option>}
                          {mentors.map((mentor) => <option key={mentor.id} value={mentor.id}>{mentor.name}</option>)}
                        </select>
                      ) : <span className="text-xs text-slate-600 dark:text-slate-300">{module.assignedMentorName || "Unassigned"}</span>}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : <p className="text-sm text-slate-500">This batch has no approved syllabus modules yet. Approve a syllabus version for the course first.</p>}
      </Section>

      <div className="grid gap-4 lg:grid-cols-2 lg:gap-3">
        <Section title="Student progress">
          {students.length ? (
            <ul className="space-y-2">
              {students.map((student) => (
                <li key={student.id} className="grid grid-cols-[minmax(0,10rem)_1fr] items-center gap-3">
                  <span className="truncate text-sm text-slate-700 dark:text-slate-200">{student.name}</span>
                  <ProgressBar value={student.progress} label={`${student.name} progress`} tone="green" />
                </li>
              ))}
            </ul>
          ) : <p className="text-sm text-slate-500">No active students in this batch.</p>}
        </Section>
        <Section title="Mentor progress">
          {mentorRows.length ? (
            <ul className="space-y-2">
              {mentorRows.map((mentor) => (
                <li key={mentor.id} className="grid grid-cols-[minmax(0,10rem)_1fr] items-center gap-3">
                  <span className="truncate text-sm text-slate-700 dark:text-slate-200">{mentor.name}</span>
                  <ProgressBar value={mentor.progress} label={`${mentor.name} progress`} tone="orange" />
                </li>
              ))}
            </ul>
          ) : <p className="text-sm text-slate-500">No modules are assigned to a mentor yet.</p>}
        </Section>
      </div>

      <Modal
        open={closeOpen}
        onClose={() => setCloseOpen(false)}
        trapFocus
        ariaLabelledBy="close-batch-title"
        title={<span id="close-batch-title">Close batch</span>}
        description={data.isCurriculumComplete ? "Every module has been delivered. Closing marks the batch completed." : `Only ${curriculum?.completed ?? 0} of ${curriculum?.total ?? 0} modules have been delivered.`}
        footer={(
          <div className="flex justify-end gap-2">
            <button type="button" onClick={() => setCloseOpen(false)} className="rounded-lg border px-4 py-2 text-sm font-semibold">Cancel</button>
            <button type="button" onClick={submitClose} disabled={busy === "close" || (!data.isCurriculumComplete && closeReason.trim().length < 10)} className="rounded-lg bg-[#f97316] px-4 py-2 text-sm font-bold text-white disabled:opacity-50">
              {busy === "close" ? "Closing…" : data.isCurriculumComplete ? "Close batch" : "Close anyway"}
            </button>
          </div>
        )}
      >
        {data.isCurriculumComplete ? (
          <p className="flex items-center gap-2 text-sm text-emerald-700"><CheckCircle2 className="h-4 w-4" />Curriculum complete.</p>
        ) : (
          <label className="block space-y-1.5 text-sm font-medium">
            <span>Reason for closing early *</span>
            <textarea value={closeReason} onChange={(event) => setCloseReason(event.target.value)} rows={3} maxLength={500} className="w-full rounded-lg border border-slate-200 px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-900" placeholder="At least 10 characters" />
          </label>
        )}
        {closeError && <p role="alert" className="mt-2 text-sm text-rose-600">{closeError}</p>}
      </Modal>
    </div>
  );
}

BatchCurriculumProgress.propTypes = { batchId: PropTypes.oneOfType([PropTypes.string, PropTypes.number]).isRequired };
