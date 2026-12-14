import { useCallback, useContext, useEffect, useState } from "react";
import PropTypes from "prop-types";
import toast from "react-hot-toast";
import { ChevronDown, ChevronUp, GitBranch, RefreshCw } from "lucide-react";
import { AuthContext } from "@shared/context/AuthContextValue";
import { ROLES } from "@shared/constants/roles";
import { moduleProgressApi } from "../services/moduleProgressApi";

const STATUS = {
  Draft: { label: "Draft", className: "bg-slate-100 text-slate-700" },
  PendingApproval: { label: "Waiting for approval", className: "bg-amber-50 text-amber-700" },
  Published: { label: "Approved", className: "bg-emerald-50 text-emerald-700" },
  Superseded: { label: "Superseded", className: "bg-slate-100 text-slate-500" },
};
const formatDate = (value) => {
  if (!value) return "";
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? "" : date.toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" });
};

// Syllabus versions for one course. A batch delivers the version it is pinned to
// (or the latest approved one), so editing the syllabus never changes what a running
// batch is measured against until a new version is approved. Course editors create and
// submit drafts; only organization admins approve. The server enforces both.
export default function SyllabusVersionsPanel({ courseId, courseModules }) {
  // Without an auth context (e.g. embedded in a test) nothing admin-only is shown.
  const user = useContext(AuthContext)?.user;
  const isOrgAdmin = user?.role === ROLES.ORG_ADMIN;
  const [state, setState] = useState({ status: "loading", versions: [], error: null });
  const [attempt, setAttempt] = useState(0);
  const [busy, setBusy] = useState("");
  const [draftIds, setDraftIds] = useState(null);

  useEffect(() => {
    let active = true;
    moduleProgressApi.syllabusVersions(courseId)
      .then((rows) => { if (active) setState({ status: "ready", versions: Array.isArray(rows) ? rows : [], error: null }); })
      .catch((error) => { if (active) setState({ status: "error", versions: [], error }); });
    return () => { active = false; };
  }, [courseId, attempt]);

  const reload = useCallback(() => setAttempt((value) => value + 1), []);
  const run = async (key, action, success) => {
    setBusy(key);
    try {
      await action();
      toast.success(success);
      setDraftIds(null);
      reload();
    } catch (error) {
      toast.error(error?.message || "Something went wrong.");
    } finally {
      setBusy("");
    }
  };

  if (state.status === "loading") return <div className="h-16 animate-pulse rounded-xl bg-slate-100" role="status" aria-label="Loading syllabus versions" />;
  if (state.status === "error") {
    if (state.error?.status === 403) return null;
    return (
      <div role="alert" className="flex items-center justify-between gap-2 rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs text-rose-700">
        <span>{state.error?.message || "Syllabus versions are unavailable."}</span>
        <button type="button" onClick={reload} className="inline-flex items-center gap-1 font-bold"><RefreshCw className="h-3.5 w-3.5" />Retry</button>
      </div>
    );
  }

  const versions = state.versions;
  const open = versions.find((version) => version.status === "Draft" || version.status === "PendingApproval");
  const savedModules = courseModules.filter((module) => module.id != null);
  const nameOf = (id) => savedModules.find((module) => String(module.id) === String(id))?.name ?? `Module #${id}`;

  const startEdit = (version) => setDraftIds(version.modules.filter((module) => !module.isArchived).map((module) => module.moduleId));
  const toggle = (id) => setDraftIds((ids) => (ids.includes(id) ? ids.filter((value) => value !== id) : [...ids, id]));
  const move = (index, direction) => setDraftIds((ids) => {
    const next = [...ids];
    const target = index + direction;
    if (target < 0 || target >= next.length) return ids;
    [next[index], next[target]] = [next[target], next[index]];
    return next;
  });

  return (
    <section className="rounded-xl border border-slate-200 bg-white" aria-label="Syllabus versions">
      <header className="flex flex-wrap items-center justify-between gap-2 border-b px-4 py-3">
        <div>
          <h3 className="flex items-center gap-2 text-sm font-bold text-slate-800"><GitBranch className="h-4 w-4 text-blue-600" />Syllabus versions</h3>
          <p className="text-xs text-slate-500">Batches are measured against an approved version. Save syllabus changes, then create a draft to publish them.</p>
        </div>
        {!open && savedModules.length > 0 && (
          <button type="button" disabled={busy === "create"} onClick={() => run("create", () => moduleProgressApi.createSyllabusVersion(courseId, ""), "Draft version created")} className="rounded-lg border border-blue-200 px-3 py-2 text-xs font-bold text-blue-600 disabled:opacity-60">
            New draft from current syllabus
          </button>
        )}
      </header>
      {versions.length ? (
        <ul className="divide-y">
          {versions.map((version) => {
            const status = STATUS[version.status] ?? { label: version.status, className: "bg-slate-100 text-slate-700" };
            const editing = draftIds && version.status === "Draft" && open?.syllabusVersionId === version.syllabusVersionId;
            return (
              <li key={version.syllabusVersionId} className="px-4 py-3">
                <div className="flex flex-wrap items-center gap-2">
                  <strong className="text-sm text-slate-800">Version {version.versionNumber}</strong>
                  <span className={`rounded-full px-2 py-0.5 text-[11px] font-bold ${status.className}`}>{status.label}</span>
                  <span className="text-xs text-slate-500">
                    {version.modules.length} module{version.modules.length === 1 ? "" : "s"} · {version.batchCount} batch{version.batchCount === 1 ? "" : "es"} pinned
                    {version.approvedAtUtc ? ` · approved ${formatDate(version.approvedAtUtc)}` : version.submittedAtUtc ? ` · submitted ${formatDate(version.submittedAtUtc)}` : ` · created ${formatDate(version.createdAtUtc)}`}
                  </span>
                  <span className="ml-auto flex flex-wrap gap-2">
                    {version.status === "Draft" && !editing && <button type="button" onClick={() => startEdit(version)} className="rounded-lg border px-2.5 py-1 text-xs font-semibold">Edit modules</button>}
                    {version.status === "Draft" && !editing && <button type="button" disabled={busy === `submit-${version.syllabusVersionId}`} onClick={() => run(`submit-${version.syllabusVersionId}`, () => moduleProgressApi.submitSyllabusVersion(courseId, version.syllabusVersionId), "Submitted for approval")} className="rounded-lg border border-blue-200 px-2.5 py-1 text-xs font-bold text-blue-600 disabled:opacity-60">Submit for approval</button>}
                    {isOrgAdmin && (version.status === "PendingApproval" || version.status === "Draft") && !editing && (
                      <button type="button" disabled={busy === `approve-${version.syllabusVersionId}`} onClick={() => run(`approve-${version.syllabusVersionId}`, () => moduleProgressApi.approveSyllabusVersion(courseId, version.syllabusVersionId), "Version approved")} className="rounded-lg bg-emerald-600 px-2.5 py-1 text-xs font-bold text-white disabled:opacity-60">Approve</button>
                    )}
                  </span>
                </div>
                {editing ? (
                  <div className="mt-2 space-y-2 rounded-lg border border-blue-100 bg-blue-50/40 p-2">
                    <p className="text-[11px] font-semibold text-slate-600">Included modules, in delivery order</p>
                    <ol className="space-y-1">
                      {draftIds.map((id, index) => (
                        <li key={id} className="flex items-center gap-2 rounded-md bg-white px-2 py-1 text-xs">
                          <span className="w-5 text-right font-bold text-slate-400">{index + 1}</span>
                          <span className="mr-auto truncate">{nameOf(id)}</span>
                          <button type="button" aria-label={`Move ${nameOf(id)} up`} disabled={!index} onClick={() => move(index, -1)} className="p-0.5 text-blue-600 disabled:opacity-30"><ChevronUp className="h-4 w-4" /></button>
                          <button type="button" aria-label={`Move ${nameOf(id)} down`} disabled={index === draftIds.length - 1} onClick={() => move(index, 1)} className="p-0.5 text-blue-600 disabled:opacity-30"><ChevronDown className="h-4 w-4" /></button>
                          <button type="button" onClick={() => toggle(id)} className="text-[11px] font-semibold text-rose-600">Remove</button>
                        </li>
                      ))}
                    </ol>
                    {savedModules.some((module) => !draftIds.includes(module.id)) && (
                      <div className="flex flex-wrap gap-1.5">
                        {savedModules.filter((module) => !draftIds.includes(module.id)).map((module) => (
                          <button key={module.id} type="button" onClick={() => toggle(module.id)} className="rounded-full border border-dashed border-blue-300 px-2 py-0.5 text-[11px] font-semibold text-blue-700">+ {module.name}</button>
                        ))}
                      </div>
                    )}
                    <div className="flex justify-end gap-2">
                      <button type="button" onClick={() => setDraftIds(null)} className="rounded-lg border px-3 py-1.5 text-xs font-semibold">Cancel</button>
                      <button type="button" disabled={!draftIds.length || busy === "save"} onClick={() => run("save", () => moduleProgressApi.updateSyllabusVersion(courseId, version.syllabusVersionId, draftIds), "Draft saved")} className="rounded-lg bg-blue-600 px-3 py-1.5 text-xs font-bold text-white disabled:opacity-60">Save draft</button>
                    </div>
                  </div>
                ) : (
                  <p className="mt-1 truncate text-xs text-slate-500">{version.modules.map((module) => `${module.sequenceNumber}. ${module.moduleName}${module.isArchived ? " (removed)" : ""}`).join(" · ")}</p>
                )}
              </li>
            );
          })}
        </ul>
      ) : <p className="px-4 py-3 text-xs text-slate-500">No versions yet. Saving the syllabus creates the first one.</p>}
    </section>
  );
}

SyllabusVersionsPanel.propTypes = {
  courseId: PropTypes.oneOfType([PropTypes.string, PropTypes.number]).isRequired,
  courseModules: PropTypes.arrayOf(PropTypes.shape({ id: PropTypes.oneOfType([PropTypes.string, PropTypes.number]), name: PropTypes.string })).isRequired,
};
