import { useState } from "react";
import {
  ArrowDown, ArrowUp, BookOpen, CheckCircle2, ChevronDown, ChevronRight, Circle, Clock, Layers, Pencil, Plus, Trash2,
} from "lucide-react";
import Modal from "@shared/components/Modal";
import { MODULE_STATUS, formatHours, moduleColor, newKey } from "../utils/planning";
import { Card, CardHeader, EmptyState, SelectField } from "./PlanningUi";

/**
 * Left panel: course + batch pickers and the module-wise syllabus editor. Edits stay in the page's draft until
 * "Save Changes"; class counts, durations and statuses come from the server summary for the selected batch.
 */
export default function SyllabusPanel({
  courses, courseId, onCourse, batchId, onBatch, draft, onDraft, summaryByModule, readOnly, loading, error, onAddClass,
}) {
  const [open, setOpen] = useState(() => new Set());
  const [editing, setEditing] = useState(null); // module key, or "new"
  const [deleting, setDeleting] = useState(null); // module

  const course = courses.find((c) => c.courseId === courseId);
  const modules = draft?.modules ?? [];

  const toggle = (key) => setOpen((s) => { const n = new Set(s); if (n.has(key)) n.delete(key); else n.add(key); return n; });
  const update = (key, patch) => onDraft({ ...draft, modules: modules.map((m) => (m.key === key ? { ...m, ...patch } : m)) });
  const move = (index, delta) => {
    const next = [...modules];
    const [item] = next.splice(index, 1);
    next.splice(index + delta, 0, item);
    onDraft({ ...draft, modules: next });
  };

  const saveModule = (values) => {
    if (editing === "new") {
      const key = newKey();
      onDraft({ ...draft, modules: [...modules, { key, moduleId: null, topics: [], ...values }] });
      setOpen((s) => new Set(s).add(key));
    } else {
      update(editing, values);
    }
    setEditing(null);
  };

  const editingModule = editing && editing !== "new" ? modules.find((m) => m.key === editing) : null;

  return (
    <Card className="flex min-h-0 flex-col">
      <CardHeader Icon={BookOpen} title="Course & Syllabus"
        action={!readOnly && courseId && (
          <button type="button" onClick={() => setEditing("new")}
            className="inline-flex h-8 items-center gap-1.5 rounded-lg bg-[#08788B] px-3 text-[13px] font-semibold text-white hover:bg-[#066575]">
            <Plus className="h-3.5 w-3.5" aria-hidden="true" />{modules.length ? "Add Module" : "Create Syllabus"}
          </button>
        )} />

      <div className="grid gap-2 px-4 pb-3 sm:grid-cols-2 lg:grid-cols-1 2xl:grid-cols-2">
        <SelectField label="Course" value={courseId ?? ""} onChange={(v) => onCourse(v ? Number(v) : null)}>
          {courses.length === 0 && <option value="">No courses assigned</option>}
          {courses.map((c) => <option key={c.courseId} value={c.courseId}>{c.courseName}</option>)}
        </SelectField>
        <SelectField label="Batch" value={batchId ?? ""} onChange={(v) => onBatch(v ? Number(v) : null)} disabled={!course}>
          <option value="">All my batches</option>
          {(course?.batches ?? []).map((b) => <option key={b.batchId} value={b.batchId}>{b.batchName}{b.status !== "Active" ? ` (${b.status})` : ""}</option>)}
        </SelectField>
      </div>

      <div className="min-h-0 flex-1 space-y-2 overflow-y-auto px-4 pb-4">
        {loading ? (
          [0, 1, 2, 3].map((i) => <div key={i} className="h-14 animate-pulse rounded-lg bg-slate-100" />)
        ) : error ? (
          <p role="alert" className="rounded-lg bg-rose-50 px-3 py-2 text-[13px] text-rose-700">{error}</p>
        ) : !courseId ? (
          <EmptyState title="No course selected" text="Courses you teach in a batch appear here." />
        ) : modules.length === 0 ? (
          <EmptyState title="No syllabus yet" text={readOnly ? "This course has no modules yet." : "Create the first module to start planning classes."} />
        ) : modules.map((m, index) => (
          <ModuleCard key={m.key} module={m} index={index} count={modules.length} expanded={open.has(m.key)} readOnly={readOnly}
            stats={m.moduleId ? summaryByModule.get(m.moduleId) : null} batchSelected={Boolean(batchId)}
            onToggle={() => toggle(m.key)} onEdit={() => setEditing(m.key)} onDelete={() => setDeleting(m)}
            onMove={(d) => move(index, d)} onChange={(patch) => update(m.key, patch)} onAddClass={() => onAddClass(m)} />
        ))}
      </div>

      <ModuleDialog open={Boolean(editing)} module={editingModule} onClose={() => setEditing(null)} onSave={saveModule} />

      <Modal open={Boolean(deleting)} onClose={() => setDeleting(null)} compact size="sm" title={`Remove "${deleting?.moduleName}"?`}
        description="It's removed when you save. A module that already has classes or progress is archived instead, so past classes and reports keep their module."
        footer={<div className="flex justify-end gap-2">
          <button type="button" onClick={() => setDeleting(null)} className="h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold">Cancel</button>
          <button type="button" onClick={() => { onDraft({ ...draft, modules: modules.filter((x) => x.key !== deleting.key) }); setDeleting(null); }}
            className="h-9 rounded-lg bg-rose-600 px-4 text-[13px] font-semibold text-white hover:bg-rose-700">Remove module</button>
        </div>} />
    </Card>
  );
}

function ModuleCard({ module: m, index, count, expanded, readOnly, stats, batchSelected, onToggle, onEdit, onDelete, onMove, onChange, onAddClass }) {
  const [topicName, setTopicName] = useState("");
  const color = moduleColor(index + 1);
  const status = MODULE_STATUS[stats?.status] ?? (m.moduleId ? MODULE_STATUS.NotStarted : { label: "Unsaved", cls: "bg-violet-50 text-violet-700" });
  const covered = new Set((stats?.topics ?? []).filter((t) => t.covered).map((t) => t.topicId));
  const topics = m.topics ?? [];

  const setTopics = (next) => onChange({ topics: next });
  const addTopic = () => {
    const name = topicName.trim();
    if (!name) return;
    setTopics([...topics, { key: newKey(), topicId: null, topicName: name, description: "", isMandatory: true, lessons: [] }]);
    setTopicName("");
  };
  const moveTopic = (i, d) => { const n = [...topics]; const [t] = n.splice(i, 1); n.splice(i + d, 0, t); setTopics(n); };

  const planned = m.plannedClassCount ? Number(m.plannedClassCount) : null;
  const done = stats?.completedClasses ?? 0;

  return (
    <div className="rounded-xl border border-[#E2E8F0] bg-white">
      <div className="flex items-start gap-2 p-2.5">
        <button type="button" onClick={onToggle} aria-expanded={expanded} aria-label={expanded ? `Collapse ${m.moduleName}` : `Expand ${m.moduleName}`}
          className="mt-0.5 grid h-6 w-6 shrink-0 place-items-center rounded-md text-slate-500 hover:bg-slate-100">
          {expanded ? <ChevronDown className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
        </button>
        <span className="mt-0.5 grid h-6 w-6 shrink-0 place-items-center rounded-md text-[12px] font-bold" style={{ background: color.bg, color: color.text }}>{index + 1}</span>
        <div className="min-w-0 flex-1">
          <div className="flex items-start justify-between gap-2">
            <button type="button" onClick={onToggle} className="min-w-0 text-left">
              <p className="truncate text-[13px] font-semibold text-[#0F172A]" title={m.moduleName}>{m.moduleName}</p>
            </button>
            <span className={`shrink-0 rounded-full px-2 py-0.5 text-[11px] font-semibold ${status.cls}`}>{status.label}</span>
          </div>
          <p className="mt-0.5 flex flex-wrap items-center gap-x-2.5 gap-y-0.5 text-[12px] text-[#64748B]">
            <span title="Completed / planned classes">{done}/{planned ?? "–"} classes</span>
            {stats?.scheduledClasses > 0 && <span>{stats.scheduledClasses} scheduled</span>}
            <span className="inline-flex items-center gap-1" title="Estimated duration"><Clock className="h-3 w-3" aria-hidden="true" />{m.estimatedDurationMinutes ? formatHours(Number(m.estimatedDurationMinutes)) : "No estimate"}</span>
            {stats?.deliveredMinutes > 0 && <span title="Length of the classes held">Held {formatHours(stats.deliveredMinutes)}</span>}
          </p>
          {planned > 0 && (
            <div className="mt-1.5 h-1.5 overflow-hidden rounded-full bg-slate-100" aria-hidden="true">
              <div className="h-full rounded-full" style={{ width: `${Math.min(100, (done / planned) * 100)}%`, background: color.border }} />
            </div>
          )}
        </div>
      </div>

      {expanded && (
        <div className="border-t border-[#E2E8F0] px-3 pb-3 pt-2">
          {m.description && <p className="mb-2 text-[12px] text-[#64748B]">{m.description}</p>}
          {topics.length === 0 && <p className="mb-2 text-[12px] text-[#64748B]">No topics yet.</p>}
          <ul className="space-y-1">
            {topics.map((t, i) => (
              <li key={t.key} className="group flex items-center gap-2 rounded-md px-1 py-0.5 hover:bg-slate-50">
                {batchSelected && t.topicId && covered.has(t.topicId)
                  ? <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-emerald-600" aria-label="Covered" />
                  : <Circle className="h-3.5 w-3.5 shrink-0 text-slate-300" aria-label="Not covered yet" />}
                {readOnly ? (
                  <span className="min-w-0 flex-1 truncate text-[13px] text-slate-700">{t.topicName}</span>
                ) : (
                  <input value={t.topicName} aria-label={`Topic ${i + 1} name`} maxLength={200}
                    onChange={(e) => setTopics(topics.map((x) => (x.key === t.key ? { ...x, topicName: e.target.value } : x)))}
                    className="min-w-0 flex-1 rounded border border-transparent bg-transparent px-1 py-0.5 text-[13px] text-slate-700 outline-none hover:border-slate-200 focus:border-[#08788B] focus:bg-white" />
                )}
                {!t.isMandatory && <span className="text-[10px] font-semibold uppercase text-slate-400">Optional</span>}
                {!readOnly && (
                  <span className="flex shrink-0 opacity-60 group-hover:opacity-100">
                    <IconBtn label="Move topic up" disabled={i === 0} onClick={() => moveTopic(i, -1)}><ArrowUp className="h-3 w-3" /></IconBtn>
                    <IconBtn label="Move topic down" disabled={i === topics.length - 1} onClick={() => moveTopic(i, 1)}><ArrowDown className="h-3 w-3" /></IconBtn>
                    <IconBtn label="Remove topic" onClick={() => setTopics(topics.filter((x) => x.key !== t.key))}><Trash2 className="h-3 w-3" /></IconBtn>
                  </span>
                )}
              </li>
            ))}
          </ul>
          {!readOnly && (
            <form onSubmit={(e) => { e.preventDefault(); addTopic(); }} className="mt-2 flex gap-1.5">
              <input value={topicName} onChange={(e) => setTopicName(e.target.value)} placeholder="Add a topic" maxLength={200} aria-label="New topic name"
                className="h-8 min-w-0 flex-1 rounded-lg border border-[#E2E8F0] px-2.5 text-[13px] outline-none focus:border-[#08788B]" />
              <button type="submit" disabled={!topicName.trim()} className="h-8 rounded-lg border border-[#08788B] px-2.5 text-[12px] font-semibold text-[#08788B] disabled:opacity-40">Add</button>
            </form>
          )}
          <div className="mt-2.5 flex flex-wrap items-center gap-1.5">
            <button type="button" onClick={onAddClass} disabled={!m.moduleId}
              title={m.moduleId ? undefined : "Save the syllabus first"}
              className="inline-flex h-7 items-center gap-1 rounded-lg bg-[#E6F4F6] px-2.5 text-[12px] font-semibold text-[#065F6E] hover:bg-[#d4ecef] disabled:opacity-50">
              <Plus className="h-3 w-3" aria-hidden="true" />Add Class
            </button>
            {!readOnly && <>
              <button type="button" onClick={onEdit} className="inline-flex h-7 items-center gap-1 rounded-lg px-2 text-[12px] font-semibold text-slate-600 hover:bg-slate-100"><Pencil className="h-3 w-3" aria-hidden="true" />Edit</button>
              <span className="ml-auto flex">
                <IconBtn label="Move module up" disabled={index === 0} onClick={() => onMove(-1)}><ArrowUp className="h-3.5 w-3.5" /></IconBtn>
                <IconBtn label="Move module down" disabled={index === count - 1} onClick={() => onMove(1)}><ArrowDown className="h-3.5 w-3.5" /></IconBtn>
                <IconBtn label="Remove module" onClick={onDelete} danger><Trash2 className="h-3.5 w-3.5" /></IconBtn>
              </span>
            </>}
          </div>
        </div>
      )}
    </div>
  );
}

function IconBtn({ label, onClick, disabled, danger, children }) {
  return (
    <button type="button" aria-label={label} title={label} onClick={onClick} disabled={disabled}
      className={`grid h-6 w-6 place-items-center rounded text-slate-500 hover:bg-slate-100 disabled:opacity-30 ${danger ? "hover:text-rose-600" : "hover:text-slate-800"}`}>
      {children}
    </button>
  );
}

function ModuleDialog({ open, module, onClose, onSave }) {
  return (
    <Modal open={open} onClose={onClose} compact size="md" title={module ? "Edit module" : "New module"}
      description="Planned classes drive the scheduling progress; the estimate is the total teaching time for the module.">
      {open && <ModuleForm key={module?.key ?? "new"} module={module} onClose={onClose} onSave={onSave} />}
    </Modal>
  );
}

function ModuleForm({ module, onClose, onSave }) {
  const [name, setName] = useState(module?.moduleName ?? "");
  const [description, setDescription] = useState(module?.description ?? "");
  const [planned, setPlanned] = useState(module?.plannedClassCount ?? "");
  const [hours, setHours] = useState(module?.estimatedDurationMinutes ? String(Math.round((module.estimatedDurationMinutes / 60) * 100) / 100) : "");
  const [error, setError] = useState("");

  const submit = (e) => {
    e.preventDefault();
    if (name.trim().length < 2) return setError("Enter a module name.");
    const p = planned === "" ? null : Number(planned);
    if (p != null && (!Number.isInteger(p) || p < 0 || p > 500)) return setError("Planned classes must be a whole number from 0 to 500.");
    const h = hours === "" ? null : Number(hours);
    if (h != null && (Number.isNaN(h) || h < 0 || h > 1000)) return setError("Enter the estimated hours as a number.");
    onSave({ moduleName: name.trim(), description: description.trim(), plannedClassCount: p || null, estimatedDurationMinutes: h ? Math.round(h * 60) : null });
  };

  const input = "h-9 w-full rounded-lg border border-[#E2E8F0] px-3 text-[13px] outline-none focus:border-[#08788B] focus:ring-2 focus:ring-[#08788B]/15";
  return (
    <form onSubmit={submit} className="space-y-3">
      <label className="block text-[13px] font-semibold text-[#0F172A]">Module name<span className="text-rose-500">*</span>
        <input autoFocus value={name} maxLength={200} onChange={(e) => setName(e.target.value)} className={`${input} mt-1 font-normal`} placeholder="e.g. React Hooks" />
      </label>
      <label className="block text-[13px] font-semibold text-[#0F172A]">Description
        <textarea value={description} maxLength={1000} rows={2} onChange={(e) => setDescription(e.target.value)}
          className="mt-1 w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-[13px] font-normal outline-none focus:border-[#08788B]" />
      </label>
      <div className="grid grid-cols-2 gap-3">
        <label className="block text-[13px] font-semibold text-[#0F172A]"><span className="inline-flex items-center gap-1"><Layers className="h-3.5 w-3.5" />Planned classes</span>
          <input type="number" min="0" max="500" value={planned} onChange={(e) => setPlanned(e.target.value)} className={`${input} mt-1 font-normal`} placeholder="e.g. 6" />
        </label>
        <label className="block text-[13px] font-semibold text-[#0F172A]"><span className="inline-flex items-center gap-1"><Clock className="h-3.5 w-3.5" />Estimated hours</span>
          <input type="number" min="0" step="0.25" value={hours} onChange={(e) => setHours(e.target.value)} className={`${input} mt-1 font-normal`} placeholder="e.g. 9" />
        </label>
      </div>
      {error && <p role="alert" className="text-[12px] font-medium text-rose-600">{error}</p>}
      <div className="flex justify-end gap-2 pt-1">
        <button type="button" onClick={onClose} className="h-9 rounded-lg border border-slate-300 px-4 text-[13px] font-semibold">Cancel</button>
        <button type="submit" className="h-9 rounded-lg bg-[#08788B] px-4 text-[13px] font-semibold text-white hover:bg-[#066575]">{module ? "Update module" : "Add module"}</button>
      </div>
    </form>
  );
}
