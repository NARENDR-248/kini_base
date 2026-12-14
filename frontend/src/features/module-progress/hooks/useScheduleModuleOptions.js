import { useEffect, useState } from "react";
import { moduleProgressApi } from "../services/moduleProgressApi";
import { moduleTitleOf } from "@features/live-classes/hooks/useCourseSyllabusModules";
import { MODULE_STATUS_LABELS } from "../services/moduleProgressApi";

// Modules (and their topics) the signed-in user may schedule for one batch, from
// GET /api/v1/live-classes/module-options?batchId=&classType=. The server decides
// eligibility from the batch's approved syllabus version:
//   Regular  → modules not yet delivered for this batch
//   Revision → modules that have been started or delivered
// and, for mentors, only the modules assigned to them. A delivered module is never
// offered for a Regular class. The server checks the same rules again on save.

export const toScheduleModuleOptions = (data) => (Array.isArray(data?.modules) ? data.modules : [])
  .filter((module) => module?.moduleId != null)
  .map((module) => {
    const topics = (Array.isArray(module.topics) ? module.topics : []).map((topic) => ({
      value: String(topic.topicId),
      label: `${topic.topicNumber ?? ""}${topic.topicNumber != null ? ". " : ""}${topic.topicName ?? "Untitled topic"}`,
      isMandatory: Boolean(topic.isMandatory),
      isCovered: Boolean(topic.isCovered),
    }));
    const mandatory = topics.filter((topic) => topic.isMandatory);
    const covered = mandatory.filter((topic) => topic.isCovered).length;
    const status = MODULE_STATUS_LABELS[module.status] ?? module.status ?? "";
    return {
      value: String(module.moduleId),
      label: `Module ${module.sequenceNumber ?? ""} — ${moduleTitleOf(module.moduleName, "")}${module.status === "InProgress" ? " (in progress)" : module.status === "Completed" ? " (completed)" : ""}`,
      description: [
        status && `Status: ${status}`,
        mandatory.length ? `${covered} of ${mandatory.length} mandatory topics covered` : "",
        module.assignedMentorName ? `Mentor: ${module.assignedMentorName}` : "",
      ].filter(Boolean).join(" · "),
      status: module.status ?? "",
      topics,
    };
  });

const IDLE = { key: "", status: "idle", options: [], error: "", emptyReason: "" };

export default function useScheduleModuleOptions(batchId, classType = "Regular", enabled = true) {
  const [state, setState] = useState(IDLE);
  const type = classType === "Revision" ? "Revision" : "Regular";
  const key = enabled && batchId ? `${batchId}|${type}` : "";

  useEffect(() => {
    if (!key) return undefined;
    let active = true;
    Promise.resolve()
      .then(() => {
        if (active) setState({ key, status: "loading", options: [], error: "", emptyReason: "" });
        return moduleProgressApi.moduleOptions(batchId, type);
      })
      .then((data) => {
        if (active) setState({ key, status: "ready", options: toScheduleModuleOptions(data), error: "", emptyReason: data?.emptyReason || "" });
      })
      .catch((error) => {
        if (active) setState({ key, status: "error", options: [], error: error?.message || "Unable to load modules for this batch.", emptyReason: "" });
      });
    return () => { active = false; };
  }, [key, batchId, type]);

  // The shape matches the scheduling dialogs' module prop. Completion is known
  // (the server filters), so nothing is shown as "unverified".
  const base = { allCompleted: false, completionVerified: true };
  if (!key) return { ...IDLE, ...base };
  if (state.key !== key) return { ...base, key, status: "loading", options: [], error: "", emptyReason: "" };
  return { ...state, ...base };
}
