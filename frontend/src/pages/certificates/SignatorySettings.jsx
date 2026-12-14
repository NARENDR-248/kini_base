import { useEffect, useRef, useState } from "react";
import { createPortal } from "react-dom";
import { PenLine, Trash2, Upload, X } from "lucide-react";
import { certificateSignatoryService } from "@shared/services/certificateSignatoryService";
import { getApiErrorMessage } from "@/utils/getApiErrorMessage";

const MAX_BYTES = 1024 * 1024;

/**
 * Authorized signatory of this organization's certificates: name, title and signature image
 * (PNG or JPG, max 1 MB). Saved per organization on the server.
 */
export default function SignatorySettings({ signatory, onClose, onSaved }) {
  const [name, setName] = useState(signatory?.name ?? "");
  const [title, setTitle] = useState(signatory?.title ?? "");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const fileRef = useRef(null);

  useEffect(() => {
    const onKey = (event) => { if (event.key === "Escape" && !busy) onClose(); };
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [busy, onClose]);

  const run = async (action) => {
    setBusy(true);
    setError("");
    try {
      await action();
      await onSaved();
      return true;
    } catch (err) {
      setError(getApiErrorMessage(err, "The signatory could not be saved."));
      return false;
    } finally {
      setBusy(false);
    }
  };

  const save = async (event) => {
    event.preventDefault();
    if (!name.trim()) return setError("Signatory name is required.");
    if (await run(() => certificateSignatoryService.update({ signatoryName: name.trim(), signatoryTitle: title.trim() }))) onClose();
  };

  const upload = (event) => {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;
    if (!["image/png", "image/jpeg"].includes(file.type)) return setError("Only PNG or JPG signature images are allowed.");
    if (file.size > MAX_BYTES) return setError("The signature image must be 1 MB or smaller.");
    run(() => certificateSignatoryService.uploadSignature(file));
  };

  return createPortal(
    <div className="fixed inset-0 z-[1000] grid place-items-center bg-slate-950/60 p-4" role="dialog" aria-modal="true" aria-labelledby="signatory-title">
      <form onSubmit={save} className="relative w-full max-w-md rounded-xl bg-white p-5 shadow-2xl dark:bg-slate-900">
        <button type="button" onClick={onClose} disabled={busy} aria-label="Close signatory settings" className="absolute right-3 top-3 grid h-9 w-9 place-items-center rounded-full text-slate-500 hover:bg-slate-100">
          <X className="h-5 w-5" />
        </button>
        <h2 id="signatory-title" className="flex items-center gap-2 font-semibold"><PenLine className="h-5 w-5 text-blue-600" /> Authorized signatory</h2>
        <p className="mt-1 pr-8 text-sm text-slate-500">Printed on every certificate your institute issues.</p>

        <label className="mt-4 block text-xs font-semibold">Signatory name <span className="text-red-500">*</span>
          <input value={name} onChange={(e) => { setName(e.target.value); setError(""); }} maxLength={120} className="mt-1.5 h-10 w-full rounded-lg border px-3 text-sm" placeholder="e.g. Dr. Anita Rao" />
        </label>
        <label className="mt-3 block text-xs font-semibold">Title
          <input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={120} className="mt-1.5 h-10 w-full rounded-lg border px-3 text-sm" placeholder="e.g. Director" />
        </label>

        <div className="mt-4">
          <p className="text-xs font-semibold">Signature image</p>
          <div className="mt-1.5 flex items-center gap-3 rounded-lg border border-dashed p-3">
            {signatory?.signatureUrl
              ? <img src={signatory.signatureUrl} alt="Current signature" className="h-12 max-w-[160px] object-contain" />
              : <span className="text-xs text-slate-500">No signature uploaded</span>}
            <div className="ml-auto flex gap-2">
              <button type="button" disabled={busy} onClick={() => fileRef.current?.click()} className="inline-flex items-center gap-1.5 rounded-lg border px-3 py-2 text-xs font-semibold">
                <Upload className="h-3.5 w-3.5" /> {signatory?.signatureUrl ? "Replace" : "Upload"}
              </button>
              {signatory?.signatureUrl && (
                <button type="button" disabled={busy} onClick={() => run(() => certificateSignatoryService.removeSignature())} aria-label="Remove signature" className="rounded-lg border border-red-200 px-2.5 py-2 text-red-600">
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              )}
            </div>
            <input ref={fileRef} type="file" accept="image/png,image/jpeg" className="hidden" onChange={upload} data-testid="signature-file" />
          </div>
          <p className="mt-1 text-[11px] text-slate-500">PNG or JPG, up to 1 MB. A transparent PNG looks best.</p>
        </div>

        {error && <p role="alert" className="mt-3 text-xs text-red-600">{error}</p>}
        <div className="mt-5 flex justify-end gap-2">
          <button type="button" onClick={onClose} disabled={busy} className="rounded-lg border px-4 py-2 text-sm">Cancel</button>
          <button type="submit" disabled={busy} className="rounded-lg bg-blue-600 px-4 py-2 text-sm font-semibold text-white disabled:opacity-60">Save signatory</button>
        </div>
      </form>
    </div>,
    document.body,
  );
}
