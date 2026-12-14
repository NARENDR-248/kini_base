import { Link, useLocation } from "react-router-dom";
import { AlertTriangle, Loader2, Lock, ShieldOff } from "lucide-react";
import { useFeatures, usePlatformPermissions } from "@shared/hooks/useAccess";
import { featuresForPath, permissionForPath } from "@shared/constants/accessMaps";
import { ROUTES } from "@shared/constants/routeConstants";

/** 403 page: a feature not in the plan (with an upgrade link for admins) or a missing permission. */
export function AccessDenied({ kind = "permission", featureName, role }) {
  const feature = kind === "feature";
  const Icon = feature ? Lock : ShieldOff;
  return (
    <div className="flex min-h-[60vh] items-center justify-center p-6">
      <div role="alert" className="max-w-md rounded-3xl border border-slate-200 bg-white p-8 text-center shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <span className="mx-auto grid h-14 w-14 place-items-center rounded-2xl bg-amber-50 text-amber-600 dark:bg-amber-500/10"><Icon className="h-7 w-7" /></span>
        <p className="mt-4 text-xs font-bold uppercase tracking-wider text-slate-500">Error 403</p>
        <h1 className="mt-1 text-xl font-bold text-slate-900 dark:text-white">{feature ? `${featureName || "This module"} isn't in your plan` : "You don't have access to this page"}</h1>
        <p className="mt-2 text-sm text-slate-600 dark:text-slate-300">
          {feature
            ? role === "org-admin"
              ? "Upgrade your Kini EduHub plan or ask Kini EduHub support to enable it for your institute."
              : "Ask your institute's administrator about this module."
            : "Ask a Super Admin or your administrator to grant you access."}
        </p>
        <div className="mt-5 flex flex-wrap justify-center gap-2">
          {feature && role === "org-admin" && <Link to={ROUTES.ORG_ADMIN.SUBSCRIPTION} className="rounded-xl bg-[#0B1F4D] px-4 py-2 text-sm font-bold text-white">View plans & upgrade</Link>}
          <Link to={role === "super-admin" ? ROUTES.SUPER_ADMIN.PROFILE : "/"} className="rounded-xl border px-4 py-2 text-sm font-bold dark:border-slate-700">Go back</Link>
        </div>
      </div>
    </div>
  );
}

/** Renders children only when every listed feature is enabled for the user's organization. */
export function FeatureGuard({ features, role, children }) {
  const access = useFeatures(role);
  if (access.loading) return <div className="flex items-center justify-center gap-2 p-16 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Checking access…</div>;
  const missing = (features || []).find((code) => !access.isEnabled(code));
  if (missing) return <AccessDenied kind="feature" featureName={access.featureName(missing)} role={role} />;
  return children;
}

/** Renders children only when the platform user holds the permission. */
export function PermissionGuard({ permission, children }) {
  const access = usePlatformPermissions("super-admin");
  if (access.loading) return <div className="flex items-center justify-center gap-2 p-16 text-sm text-slate-500"><Loader2 className="h-4 w-4 animate-spin" /> Checking access…</div>;
  if (permission && !access.can(permission)) return <AccessDenied kind="permission" role="super-admin" />;
  return children;
}

/** Notice when the subscription is inactive: staff can read but not change anything. */
export function SubscriptionGuard({ role, children }) {
  const access = useFeatures(role);
  return (
    <>
      {access.access === "Restricted" && role !== "student" && (
        <div role="status" className="mx-2 mb-3 flex items-start gap-2 rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800 sm:mx-3 lg:mx-4 dark:border-rose-500/30 dark:bg-rose-500/10 dark:text-rose-200">
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
          <span>Your Kini EduHub subscription isn't active, so changes are paused. You can still view everything.
            {role === "org-admin" && <> <Link to={ROUTES.ORG_ADMIN.SUBSCRIPTION} className="font-bold underline">Renew now</Link></>}</span>
        </div>
      )}
      {children}
    </>
  );
}

/**
 * One guard for every dashboard page (placed around the layout's Outlet): Super Admin pages need
 * their platform permission, organization pages need their feature. Direct URLs included.
 */
export function RouteAccessGuard({ role, children }) {
  const { pathname } = useLocation();
  if (role === "super-admin") return <PermissionGuard permission={permissionForPath(pathname)}>{children}</PermissionGuard>;
  return (
    <SubscriptionGuard role={role}>
      <FeatureGuard features={featuresForPath(pathname)} role={role}>{children}</FeatureGuard>
    </SubscriptionGuard>
  );
}
