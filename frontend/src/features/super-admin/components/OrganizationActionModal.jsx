import { Loader2 } from "lucide-react";
import Modal from "@shared/components/Modal";
import { CONFIRM_TEXT, ORGANIZATION_ACTIONS } from "./organizationActions";

/** Confirmation dialog for approve / reject / suspend / reactivate / archive / resend. */
export default function OrganizationActionModal({ action, reason, setReason, busy, error, onCancel, onConfirm }) {
  const meta = action ? ORGANIZATION_ACTIONS[action.kind] : null;
  const label = action?.kind === "reactivate" && action.org.status === "Archived" ? "Restore" : meta?.label;
  return (
    <Modal
      open={Boolean(action)}
      onClose={onCancel}
      title={action ? `${label} organization` : ""}
      description={action ? CONFIRM_TEXT[action.kind](action.org) : ""}
      footer={
        <div className="flex justify-end gap-2">
          <button type="button" onClick={onCancel} disabled={busy} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Cancel</button>
          <button type="button" onClick={onConfirm} disabled={busy}
            className={`inline-flex items-center gap-2 rounded-xl px-4 py-2 text-sm font-bold text-white disabled:opacity-60 ${meta?.danger ? "bg-rose-600 hover:bg-rose-700" : "bg-blue-600 hover:bg-blue-700"}`}>
            {busy && <Loader2 className="h-4 w-4 animate-spin" />}{label}
          </button>
        </div>
      }
    >
      {meta?.needsReason && (
        <label className="block text-sm">
          <span className="mb-1 block font-semibold">Reason <span className="text-rose-500">*</span></span>
          <textarea value={reason} onChange={(e) => setReason(e.target.value)} maxLength={500} rows={3} autoFocus
            placeholder={{ reject: "e.g. We couldn't verify the institute's details.", suspend: "e.g. Subscription payment overdue.", archive: "e.g. Institute has closed down." }[action.kind]}
            className="w-full rounded-xl border px-3 py-2 dark:border-slate-700 dark:bg-slate-950" />
          <span className="mt-1 block text-xs text-slate-500">The organization's owner sees this reason.</span>
        </label>
      )}
      {error && <p role="alert" className="mt-2 text-sm font-medium text-rose-600">{error}</p>}
    </Modal>
  );
}
