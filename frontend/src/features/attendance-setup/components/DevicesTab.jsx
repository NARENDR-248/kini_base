import { useCallback, useEffect, useState } from "react";
import toast from "react-hot-toast";
import { Check, ShieldOff } from "lucide-react";
import { Card, ErrorPanel, LoadingPanel, EmptyPanel } from "@shared/components/billing/BillingUi";
import { attendanceSetupApi, apiError } from "@shared/services/attendanceSetupApi";
import { ConfirmDialog, Pill, Table, dangerButton, primaryButton } from "./SetupUi";

const STATUS_TONE = { Pending: "amber", Approved: "green", Revoked: "red" };
const FILTERS = ["Pending", "Approved", "Revoked", "All"];

const when = (utc) => (utc ? new Date(utc.endsWith("Z") ? utc : `${utc}Z`).toLocaleString(undefined, { dateStyle: "medium", timeStyle: "short" }) : "—");

/** D8: devices staff have used for check-in. HR approves or revokes; a revoke applies to the next check-in. */
export default function DevicesTab({ perms }) {
  const [filter, setFilter] = useState("Pending");
  const [state, setState] = useState({ loading: true, error: "", data: null });
  const [revoking, setRevoking] = useState(null);
  const [busyId, setBusyId] = useState(null);

  const load = useCallback(() => {
    attendanceSetupApi.staffDevices(filter).then(
      (data) => setState({ loading: false, error: "", data }),
      (e) => setState({ loading: false, error: apiError(e, "Devices could not be loaded.").message, data: null }));
  }, [filter]);
  useEffect(load, [load]);

  const decide = async (device, approve) => {
    setBusyId(device.staffDeviceId);
    try {
      await (approve ? attendanceSetupApi.approveDevice(device.staffDeviceId) : attendanceSetupApi.revokeDevice(device.staffDeviceId));
      toast.success(approve ? `Approved ${device.employeeName}'s device.` : `Revoked ${device.employeeName}'s device.`);
      setRevoking(null);
      load();
    } catch (e) { toast.error(apiError(e, "The device could not be updated.").message); }
    finally { setBusyId(null); }
  };

  const data = state.data;
  const count = (f) => (f === "All" ? (data ? data.pending + data.approved + data.revoked : null) : data?.[f.toLowerCase()]);

  return (
    <Card title="Staff devices"
      description={!data
        ? "Devices staff use to check in and out."
        : !data.requireApprovedDevice
        ? "Approved devices are not required right now (Policy tab), so staff can check in from any device. Devices are listed here once the rule is on."
        : "Staff can check in and out only from approved devices. A new device appears here as pending the first time it is used."}>
      <div role="group" aria-label="Filter devices" className="mb-3 flex flex-wrap gap-1.5">
        {FILTERS.map((f) => (
          <button key={f} type="button" aria-pressed={filter === f} onClick={() => setFilter(f)}
            className={`rounded-full px-3 py-1 text-sm font-bold ring-1 transition ${filter === f ? "bg-[#0f55f7] text-white ring-[#0f55f7]" : "bg-white text-slate-600 ring-slate-200 hover:text-slate-900 dark:bg-slate-900 dark:text-slate-300 dark:ring-slate-700"}`}>
            {f}{count(f) != null ? ` (${count(f)})` : ""}
          </button>
        ))}
      </div>
      {state.loading ? <LoadingPanel text="Loading devices…" /> : state.error ? <ErrorPanel message={state.error} onRetry={load} />
        : data.items.length === 0 ? <EmptyPanel title={filter === "Pending" ? "No devices waiting for approval" : `No ${filter === "All" ? "" : filter.toLowerCase() + " "}devices`} text="Devices staff use for attendance are listed here." />
          : (
            <Table head={["Staff member", "Device", "Status", "Registered", "Decided", "Last used", ""]}>
              {data.items.map((d) => (
                <tr key={d.staffDeviceId}>
                  <td className="px-4 py-2.5"><div className="font-semibold text-slate-900 dark:text-white">{d.employeeName}</div><div className="text-xs text-slate-500">{d.role || ""}</div></td>
                  <td className="px-4 py-2.5">{d.label || "Unknown device"}</td>
                  <td className="px-4 py-2.5"><Pill tone={STATUS_TONE[d.status] ?? "slate"}>{d.status}</Pill></td>
                  <td className="px-4 py-2.5 whitespace-nowrap text-slate-500">{when(d.registeredAtUtc)}</td>
                  <td className="px-4 py-2.5 text-slate-500">{d.decidedBy ? <><div>{d.decidedBy}</div><div className="text-xs">{when(d.decidedAtUtc)}</div></> : "—"}</td>
                  <td className="px-4 py-2.5 whitespace-nowrap text-slate-500">{when(d.lastSeenAtUtc)}</td>
                  <td className="px-4 py-2.5">{perms.edit && <div className="flex justify-end gap-1.5">
                    {d.status !== "Approved" && <button type="button" className={primaryButton} disabled={busyId === d.staffDeviceId} onClick={() => decide(d, true)}><Check className="h-4 w-4" /> Approve</button>}
                    {d.status !== "Revoked" && <button type="button" className={dangerButton} disabled={busyId === d.staffDeviceId} onClick={() => setRevoking(d)}><ShieldOff className="h-4 w-4" /> Revoke</button>}
                  </div>}</td>
                </tr>
              ))}
            </Table>
          )}
      {revoking && (
        <ConfirmDialog title="Revoke this device?" confirmLabel="Revoke device" busy={busyId === revoking.staffDeviceId}
          text={`${revoking.employeeName} will not be able to check in or out from "${revoking.label || "this device"}" while approved devices are required. You can approve it again later.`}
          onConfirm={() => decide(revoking, false)} onClose={() => setRevoking(null)} />
      )}
    </Card>
  );
}
