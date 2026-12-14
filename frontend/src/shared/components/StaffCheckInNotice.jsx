import { useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Clock4, MonitorSmartphone, Wifi } from "lucide-react";
import { staffTodayApi, apiError } from "@shared/services/attendanceSetupApi";
import { punchTime } from "@shared/utils/punchTime";

const DAY_TEXT = { Holiday: "Holiday", WeeklyOff: "Weekly off", NotEmployed: "Not a working day for you" };


/**
 * HRMS Phase 1 (D8): today's shift and live lateness, and whether this device and network can be used for
 * check-in, for HR and mentors. Nothing shows when there is nothing to say.
 */
export default function StaffCheckInNotice({ refreshKey }) {
  const [today, setToday] = useState(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let active = true;
    staffTodayApi.today().then((data) => { if (active) setToday(data); }, () => { if (active) setToday(null); });
    return () => { active = false; };
  }, [refreshKey]);

  if (!today) return null;
  const sec = today.security ?? {};
  const shift = today.shift;
  const deviceProblem = sec.requireApprovedDevice && sec.deviceStatus !== "Approved";
  const networkProblem = sec.networkRestricted && !sec.networkAllowed;

  const register = async () => {
    setBusy(true);
    try {
      const state = await staffTodayApi.registerDevice();
      setToday((t) => ({ ...t, security: state }));
      toast.success(state.deviceStatus === "Approved" ? "This device is approved." : "This device has been sent to HR for approval.");
    } catch (e) { toast.error(apiError(e, "The device could not be registered.").message); }
    finally { setBusy(false); }
  };

  const deviceText = {
    Pending: "This device is waiting for HR approval. You can check in from it once HR approves it.",
    Revoked: "This device is no longer allowed for attendance. Use an approved device, or ask HR to approve it again.",
    NotRegistered: "Your institute allows attendance only from approved devices. Send this device to HR for approval.",
  }[sec.deviceStatus];

  return (
    <div className="space-y-2" aria-live="polite">
      {(shift || DAY_TEXT[today.dayType]) && (
        <div className="flex flex-wrap items-center gap-x-3 gap-y-1 rounded-xl border border-slate-200 bg-white px-4 py-2.5 text-sm dark:border-slate-700 dark:bg-slate-900">
          <Clock4 className="h-4 w-4 text-blue-600" aria-hidden="true" />
          {DAY_TEXT[today.dayType]
            ? <span className="font-semibold text-slate-900 dark:text-white">Today: {DAY_TEXT[today.dayType]}{today.holidayName ? ` (${today.holidayName})` : ""}</span>
            : <span className="font-semibold text-slate-900 dark:text-white">Today&apos;s shift: {shift.name}, {shift.start}–{shift.end}</span>}
          {shift && today.dayType === "Working" && !today.checkIn && <span className="text-xs text-slate-500">Check in by {shift.start} (+{shift.graceMinutes} min grace)</span>}
          {today.isLate && <span className="rounded-full bg-amber-50 px-2.5 py-0.5 text-xs font-bold text-amber-800 ring-1 ring-amber-200">Late by {today.lateMinutes} min</span>}
          {DAY_TEXT[today.dayType] && today.checkIn && (
            <span className="text-xs text-slate-600 dark:text-slate-300">
              Attendance recorded on a non-working day: checked in {punchTime(today.checkIn)}{today.checkOut ? `, checked out ${punchTime(today.checkOut)}` : ", not checked out yet"}
            </span>
          )}
        </div>
      )}
      {deviceProblem && deviceText && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-200 bg-amber-50 px-4 py-2.5 text-sm text-amber-900 dark:border-amber-900/60 dark:bg-amber-950/30 dark:text-amber-200">
          <span className="flex items-center gap-2"><MonitorSmartphone className="h-4 w-4 shrink-0" aria-hidden="true" />{deviceText}</span>
          {sec.deviceStatus === "NotRegistered" && (
            <button type="button" disabled={busy} onClick={register}
              className="rounded-lg bg-amber-600 px-3 py-1.5 text-xs font-bold text-white hover:bg-amber-700 disabled:opacity-60">
              {busy ? "Sending…" : "Send for approval"}
            </button>
          )}
        </div>
      )}
      {networkProblem && (
        <div className="flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 px-4 py-2.5 text-sm text-amber-900 dark:border-amber-900/60 dark:bg-amber-950/30 dark:text-amber-200">
          <Wifi className="h-4 w-4 shrink-0" aria-hidden="true" />
          Check-in is allowed only from your institute&apos;s network. Connect to the office network to check in.
        </div>
      )}
    </div>
  );
}
