# Super Admin Phase 5 — Analysis & Proposal (awaiting approval)

Nothing in this document has been applied. There have been no migrations and no changes to any organization's access.

## 0. Phase 4 verification status

| Check | Status |
|---|---|
| Backend tests | **207 passed, 0 failed** (re-run 2026-11-25) |
| Frontend production build | **Succeeds** (re-run 2026-11-25) |
| Guest checkout user-id fix | Verified by tests and live calls: anonymous `orders/create` and `payments/verify` return 401, and forged or other users' ids are refused |
| Plan creation | Verified live: your 3 plans (BASIC, PROFESSIONAL, ENTERPRISE) were created from the UI and are in the database |
| KINI access | Verified live: Active, policy Legacy, organization list and detail queries succeed |
| "Server unavailable" | **Not a server fault.** The backend answers in under 0.1 s, CORS preflight passes, and the same create call from a clean page reaches the server. Your Chrome tab's create request never arrived, so the exact client cause is still unknown. Fixed now: errors are classified (network / timeout / 401 / 403 / 402 / 404 / 409 / 5xx / page error) and logged with method, URL and status in dev, so the next failure shows its real cause |
| Dashboard, assignment, payment verification, renewal, expiry, invoice download, revenue | **Need an authenticated browser session.** All are covered by backend tests (21 billing tests) but not yet clicked through in a browser. I need you to sign in to the browser pane (I don't enter passwords) |

**Phase 4 is not marked complete** until those browser checks pass.

## 1. What exists today

| Area | Today | Plan |
|---|---|---|
| Org module permissions | `Permissions` (19 modules), `RolePermissions` (per org × `UserRole` × module with View/Add/Edit/Delete/Access, 101 rows), `EmployeePermissions` (86), `UserPermissions` (0), `PermissionController` (`/api/Permission/...`), frontend `usePermission` + sidebar `permissionKey` | **Keep and reuse** as the organization role-permission layer. Add feature gating on top |
| Org "Roles"/"Competencies" (Phase 3) | Competency catalogue, organization-scoped | **Unrelated** to authorization. Left untouched |
| Platform (Super Admin) users | One `SuperAdmins` table and one role: every Super Admin can do everything | Add platform roles and permissions (below) |
| `/super-admin/roles-permissions` (`SuperAdminGovernance.jsx`) | **Static mock** (hardcoded role list) | Replace with real pages |
| Plan entitlements | Limits on `SubscriptionPlans`; `FeaturesJson` holds marketing bullets only; limits not enforced | Real feature mappings plus enforced limits |
| `UserRole` enum includes `SuperAdmin`, and `RolePermissions` has 12 org-scoped "SuperAdmin" rows | An org admin can edit permission rows for the role name "SuperAdmin" inside their org (no platform effect, but confusing) | Block `SuperAdmin` (and any platform role) in the org permission APIs |
| Modules without backend APIs | Payroll, Recruitment, Appraisals, Assets, Exit, HR Tickets, Certificates, Custom Branding (frontend pages or none) | In the catalogue for sidebar and route gating; API gating applies where APIs exist |

## 2. Proposed schema (additive; nothing dropped)

| Table | Purpose / key columns |
|---|---|
| **PlatformFeatures** | `FeatureId`, `Code` (unique, stable, e.g. `hr.payroll`), `Name`, `Category` (Academic / Administration / HR / Advanced), `Description`, `IsCore` (always on: Organization Dashboard, Student Portal), `IsActive` (global kill switch), `SortOrder`, timestamps |
| **PlanFeatures** | `PlanId` + `FeatureId` (unique pair) |
| **OrganizationFeatureOverrides** | `OrganizationId` + `FeatureId` (unique), `Mode` (Enable / Disable), `ExpiresAt` (temporary access), `Reason`, `CreatedBy`, timestamps. "Reset to plan" deletes the row (the history keeps it) |
| **OrganizationUsageLimits** | `OrganizationId` (PK). One nullable column per limit (students, mentors, employees, branches, courses, batches, storage MB, concurrent classes): **NULL = use the plan's limit, -1 = unlimited, n = n**. Plus `Reason`, `UpdatedBy`, timestamps |
| **FeatureChangeHistory** | Who, what (`feature` / `plan-feature` / `override` / `limit`), organization or plan, previous → new value, reason, time |
| **PlatformRoles** | `RoleId`, `Code` (unique), `Name`, `Description`, `IsSystem`, `IsActive`. Seeded: SUPER_ADMIN, PLATFORM_ADMIN, PLATFORM_FINANCE, PLATFORM_SUPPORT, PLATFORM_AUDITOR |
| **PlatformPermissions** | `PermissionId`, `Code` (unique, e.g. `payments.verify`), `Module`, `Action`, `Description`. Seeded catalogue |
| **PlatformRolePermissions** | `RoleId` + `PermissionId` |
| **PlatformUserRoles** | `SuperAdminId` + `RoleId` (the existing `SuperAdmins` table becomes "platform users") |
| `Subscriptions` (+1 column) | `EntitledFeaturesJson`: the plan's feature codes copied at activation or renewal, so removing a feature from a plan doesn't silently take it from a paying institute (D6) |

**Seed / backfill**
- About 45 catalogue features.
- 5 system roles and about 40 permissions.
- The existing Super Admin (id 1) gets SUPER_ADMIN.
- Optionally, default plan→feature mappings for your 3 plans (D8).
- KINI is unaffected: Legacy organizations get every feature and no limits.

## 3. Entitlement rules (one evaluator, used by the API, the sidebar and the guards)

A feature is available to an organization user only if all of these hold:

1. **Authenticated**, and the organization is **Active**. This is already enforced by Phase 2's access guard.
2. The feature is **globally active**. `IsCore` features skip steps 3–5.
3. **Override**: a non-expired Disable → **off**; a non-expired Enable → **on**. An override never lifts suspension (step 1) or read-only subscription status (step 6).
4. **Legacy** organization → **on**: KINI keeps everything (transition policy).
5. **Plan**: the feature is in the current subscription's `EntitledFeaturesJson` ∪ its current plan's features (Trial and Grace included). For an Enforced organization with no subscription, see D7.
6. **Subscription access** (Phase 4 D3): Restricted → staff are read-only, whatever the features.
7. **User permission**: the organization role or employee module permission (existing tables). For platform users, the platform permission.
8. **Record ownership**: tenant isolation (`ITenantGuard`, `TenantRouteFilter`).

**Enforcement**
- **Backend**: a global `FeatureGateFilter` with one central route-prefix → feature map, returning 403 `FEATURE_DISABLED`. Platform endpoints use `[RequirePlatformPermission("payments.verify")]` and return 403 `PERMISSION_DENIED`.
- **Caching**: results are cached 60 s per organization or platform user and cleared on every change, so **revoked permissions apply to existing sessions** without signing in again.
- **Error codes**: 401 = not signed in; 402 `SUBSCRIPTION_INACTIVE`; 403 `FEATURE_DISABLED` / `PERMISSION_DENIED`; 409 `USAGE_LIMIT_REACHED` (with `limit`, `used`, `upgrade` hints).

## 4. Usage limits

- **Effective limit**: the organization override, else the plan, else unlimited. Legacy organizations have none.
- **Enforced** when creating students, mentors, employees, branches, courses and batches. That covers every existing creation path, including **enrollment approval creating a student**.
- **Concurrency**: the count and insert run under a MySQL named lock (`GET_LOCK('kini-limit:{org}:{resource}')`), so parallel requests can't exceed the limit. Existing records are never touched.
- **Storage**: there is no reliable storage measurement in the app today, so it is shown as "not measured" and **not enforced** (D9). Concurrent classes likewise.

## 5. Platform roles & permissions

**Permission catalogue** (module.action):

| Module | Permissions |
|---|---|
| organizations | view, create, edit, approve, reject, suspend, activate, archive, export |
| subscriptions | view, manage |
| plans | view, manage |
| payments | view, verify, reject |
| invoices | view, export, email |
| revenue | view, export |
| features | view, manage |
| roles | view, manage |
| platform-users | view, manage |
| audit | view, export |
| settings | view, manage |
| dashboard | view |

**Default roles**

| Role | Permissions |
|---|---|
| SUPER_ADMIN | Everything. A system role that can't be edited or deactivated |
| PLATFORM_ADMIN | All `organizations.*` (no archive), subscriptions.view/manage, plans.view, dashboard |
| PLATFORM_FINANCE | payments.*, invoices.*, revenue.*, subscriptions.view, dashboard |
| PLATFORM_SUPPORT | organizations.view, subscriptions.view, dashboard |
| PLATFORM_AUDITOR | audit.view/export, organizations.view, subscriptions.view, payments.view, invoices.view, revenue.view, dashboard. Nothing that changes data |

**Safeguards**
- An administrator can grant only permissions they hold themselves. Every refused attempt is audited as `PrivilegeEscalation.Blocked`.
- The last active SUPER_ADMIN can't be deactivated or lose that role.
- System roles can't be deleted.

**Platform users**
- Create a platform user with email and role. They set their password through the existing Super Admin "Forgot password" code flow, then set up MFA on first sign-in (Phase 1).
- Users can be deactivated or reactivated. Their sessions stop working within 60 s.

**Organization side**
- The existing role and employee permission APIs are kept.
- An org admin can't grant module permissions for features the organization isn't entitled to, can't touch `SuperAdmin` or platform roles, and stays inside their own organization (already enforced).

## 6. Frontend

**Super Admin pages**

| Route | Contents |
|---|---|
| `/super-admin/features` | Tabs: All features, Plan features (plan × feature toggle matrix), Organization features (overrides with expiry and reason, reset to plan), Usage limits (used / limit per organization, overrides), History |
| `/super-admin/roles` | Roles list, create / edit / deactivate, role usage |
| `/super-admin/permissions` | Permission matrix (roles × permissions checkboxes, save / reset) |
| `/super-admin/platform-users` | Create a platform user, assign roles, activate / deactivate |

These replace the mock `/super-admin/roles-permissions`, which will redirect.

**Shared building blocks**
- **Hooks and guards**: `useFeatures`, `useSubscription`, `usePermissions` (extends the existing `usePermission`, not a second auth context), `FeatureGuard`, `PermissionGuard`, `SubscriptionGuard`, and a real **403 page** with an upgrade link where relevant.
- **Sidebar**: each organization item gets a `featureCode` and is hidden when not entitled. Super Admin items are shown by platform permission. Direct URLs show the 403 or upgrade page.

## 7. Decisions needed

| # | Decision | Recommendation |
|---|---|---|
| D6 | Removing a feature from a plan, for current subscribers | **Keep it until their next renewal** (snapshot). Additions apply immediately |
| D7 | Enforced organization with **no** subscription (e.g. created by a Super Admin) | **Full features, no limits** until a plan is assigned (same as Phase 4 access rule), and flagged on the dashboard |
| D8 | Seed default plan→feature mappings for your BASIC / PROFESSIONAL / ENTERPRISE plans | **Yes**, using the spec's proposed split. Fully editable afterwards |
| D9 | Storage and concurrent-class limits | **Display only** (not measured or enforced) until storage accounting exists |

### Decisions recorded (2026-11-25)

- **D6:** keep removed features until the institute's next renewal.
- **D7:** an Enforced institute with no plan gets all features and no limits.
- **D8:** pre-fill feature mappings for BASIC, PROFESSIONAL and ENTERPRISE.
- **D9:** storage and concurrent-class limits are display only.

## 8. Sequence

1. Verify Phase 4 in a signed-in browser session (needs your sign-in).
2. Models, migration, seed, backup and rollback scripts. Show the SQL, then **wait for approval**.
3. Apply locally.
4. Entitlement and limit services, the feature gate filter and the platform permission policies, with tests (two organizations: Basic vs Professional; finance, support and auditor roles; escalation; concurrent limit).
5. Super Admin APIs and pages (features, roles, permissions, platform users).
6. Organization APIs, hooks, guards, sidebar and 403 / upgrade page.
7. Full tests, lint, build, signed-in browser checks, and `docs/SUPER_ADMIN_PHASE5_REPORT.md`.
