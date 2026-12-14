import { useEffect, useState } from "react";
import { FileText, Megaphone, Wrench, X } from "lucide-react";
import { announcementFeedApi, platformInfoApi } from "@shared/services/operationsApi";
import { formatDateTime } from "@shared/utils/billingFormat";

const SEEN_NOTICE = "kini:maintenance-notice-dismissed";

/**
 * Maintenance notice (Platform Settings) and unread platform announcements for whoever is signed in.
 * The server decides which announcements this user may see. Text is rendered as plain text.
 */
export default function PlatformNotices() {
  const [notice, setNotice] = useState(null);
  const [items, setItems] = useState([]);
  const [hiddenNotice, setHiddenNotice] = useState(() => sessionStorage.getItem(SEEN_NOTICE) || "");

  useEffect(() => {
    let alive = true;
    platformInfoApi.info().then((info) => { if (alive) setNotice(info?.maintenance ?? null); }, () => {});
    announcementFeedApi.feed(true).then((rows) => { if (alive) setItems(Array.isArray(rows) ? rows.slice(0, 3) : []); }, () => {});
    return () => { alive = false; };
  }, []);

  const dismiss = (a) => {
    setItems((x) => x.filter((i) => i.announcementId !== a.announcementId));
    announcementFeedApi.read(a.announcementId).catch(() => {});
  };

  const noticeKey = notice ? `${notice.message}|${notice.startsAt ?? ""}` : "";
  const showNotice = notice && hiddenNotice !== noticeKey;
  if (!showNotice && items.length === 0) return null;
  return (
    <div className="mb-3 space-y-2" aria-live="polite">
      {showNotice && (
        <div role="status" className="flex items-start gap-3 rounded-2xl border border-amber-300 bg-amber-50 px-4 py-3 text-sm text-amber-900 dark:border-amber-500/40 dark:bg-amber-500/10 dark:text-amber-100">
          <Wrench className="mt-0.5 h-4 w-4 shrink-0" />
          <div className="min-w-0 flex-1">
            <p className="font-bold">Scheduled maintenance{notice.startsAt ? ` · ${formatDateTime(notice.startsAt)}` : ""}</p>
            <p className="whitespace-pre-wrap break-words">{notice.message}</p>
          </div>
          <button type="button" aria-label="Hide maintenance notice" onClick={() => { sessionStorage.setItem(SEEN_NOTICE, noticeKey); setHiddenNotice(noticeKey); }}><X className="h-4 w-4" /></button>
        </div>
      )}
      {items.map((a) => (
        <div key={a.announcementId} className={`flex items-start gap-3 rounded-2xl border px-4 py-3 text-sm ${a.priority === "Critical" || a.priority === "High"
          ? "border-orange-300 bg-orange-50 text-orange-950 dark:border-orange-500/40 dark:bg-orange-500/10 dark:text-orange-50"
          : "border-blue-200 bg-blue-50 text-blue-950 dark:border-blue-500/30 dark:bg-blue-500/10 dark:text-blue-50"}`}>
          <Megaphone className="mt-0.5 h-4 w-4 shrink-0" />
          <div className="min-w-0 flex-1">
            <p className="font-bold">{a.title}</p>
            <p className="whitespace-pre-wrap break-words">{a.body}</p>
            {a.hasAttachment && (
              <button type="button" onClick={() => announcementFeedApi.attachment(a.announcementId, a.attachmentName).catch(() => {})} className="mt-1 inline-flex items-center gap-1 text-xs font-semibold underline">
                <FileText className="h-3.5 w-3.5" />{a.attachmentName}
              </button>
            )}
          </div>
          <button type="button" aria-label={`Dismiss ${a.title}`} title="Mark as read" onClick={() => dismiss(a)}><X className="h-4 w-4" /></button>
        </div>
      ))}
    </div>
  );
}
