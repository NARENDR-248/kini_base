import { Pill } from "@features/attendance-setup/components/SetupUi";
import { statusLabel, statusTone } from "./dayStatus";

/** A daily status as a coloured pill, with the late minutes when there are any. */
export default function DailyStatusBadge({ status, lateMinutes = 0 }) {
  if (!status) return <span className="text-xs text-slate-400">—</span>;
  const late = status !== "Late" && lateMinutes > 0 ? ` · late ${lateMinutes}m` : status === "Late" && lateMinutes > 0 ? ` ${lateMinutes}m` : "";
  return <Pill tone={statusTone(status)}>{statusLabel(status)}{late}</Pill>;
}
