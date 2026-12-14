import { Info } from "lucide-react";
import { ROUTES } from "@shared/constants/routeConstants";

const R = ROUTES.SUPER_ADMIN;

/**
 * Super Admin pages that still show sample data. Every other Super Admin page
 * reads real records: plans, subscriptions, payments, invoices, revenue, users,
 * roles, support, announcements, reports and settings (Phases 1-6).
 * Reports & Analytics (/super-admin/reports) replaces the old Analytics page.
 */
const SAMPLE_PAGES = [
  { prefix: R.ANALYTICS, what: "Use Reports & Analytics for real platform figures." },
  { prefix: R.GOVERNANCE, what: "Use Audit Logs, Roles and Permissions for real records." },
];

const matches = (pathname, prefix) => pathname === prefix || pathname.startsWith(`${prefix}/`);

/** Shown above a Super Admin page whose figures are not yet real records. */
export default function SuperAdminSampleBanner({ pathname }) {
  const page = SAMPLE_PAGES.find((item) => matches(pathname, item.prefix));
  if (!page) return null;

  return (
    <div role="note" className="mx-2 mt-2 flex items-start gap-2.5 rounded-xl border border-amber-200 bg-amber-50 px-4 py-2.5 text-xs text-amber-900 sm:mx-3 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
      <Info className="mt-0.5 h-4 w-4 shrink-0" aria-hidden="true" />
      <p>
        <span className="font-bold">Sample data.</span> Some figures on this page are examples, not real records.
        {page.what}
      </p>
    </div>
  );
}
