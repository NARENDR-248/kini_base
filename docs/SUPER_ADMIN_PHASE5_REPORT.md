# Super Admin Phase 5: Feature Management, Roles & Permissions

**Status:** implemented and tested on the local database (`talentspheredb9`). Nothing is committed, pushed or deployed, and the production database was not touched.

**Approved decisions (2026-11-25):**
- **D6:** a feature removed from a plan stays with paying institutes until their next renewal.
- **D7:** an Enforced institute with no plan gets all features and no limits.
- **D8:** the BASIC, PROFESSIONAL and ENTERPRISE plans were pre-filled with features.
- **D9:** storage and concurrent-class limits are display only.

## 1. Phase 4 verification results

| Check | Result |
|---|---|
| Backend tests and frontend build | Pass (207 tests before Phase 5; 233 now) |
| Guest checkout user-id fix | Verified (tests and live 401s) |
| Plan creation | Verified live: your 3 plans were created from the UI |
| KINI access | Verified: Active and Legacy, data loads |
| Phase 4 report | `docs/SUPER_ADMIN_PHASE4_REPORT.md` |
| "Server unavailable" | Not a server fault: the server, CORS and the client call all checked out. Errors now state their real cause, and in development the request is logged |
| Dashboard, assignment, UPI verification, renewal and expiry, invoice download, revenue | Covered by backend tests, but **not clicked through in a signed-in browser**. You chose to skip that (I don't enter passwords). **Phase 4 browser verification is still open** |

## 2. Features completed

**Feature catalogue**
- 45 features with stable codes in 4 categories. Organization Dashboard and Student Portal are core (always on).
- Create, edit, enable and disable features platform-wide, with a reason.

**Plan features:** a plan × feature checklist with Save and Reset. Additions apply at once; removals reach paying institutes at their renewal (D6, via a copy of the plan's features stored on each subscription).

**Organization overrides**
- Each feature can be set to Inherit, Enable or Disable for one institute, optionally until a date (temporary access).
- A reason is required.
- "Reset to plan defaults" clears every override for that institute.

**Usage limits**
- Each institute sees its usage against its limits.
- A per-institute override can use the plan's limit, a number, or -1 for unlimited.
- **Enforced on every database save** that creates students, mentors, employees, branches, courses or batches. This covers forms, imports, enrollment approval and any future code.
- A MySQL named lock per institute and resource makes parallel requests safe.
- Storage and concurrent classes are display only (D9).

**One entitlement checker**, used by the API, the sidebar and the guards. It checks, in order: global switch, override, Legacy, no plan (D7), plan, the stored copy (D6). Results are cached for 60 seconds and cleared on every change.

**Platform roles and permissions**
- 5 built-in roles: SUPER_ADMIN, PLATFORM_ADMIN, PLATFORM_FINANCE, PLATFORM_SUPPORT, PLATFORM_AUDITOR. Custom roles can be added.
- 32 permissions, edited in a matrix.
- Platform users: add, assign roles, activate or deactivate.
- **No privilege escalation:** you can't grant or remove permissions you don't hold. Every refused attempt is audited.
- The Super Admin role can't be edited. The last active Super Admin can't be deactivated or demoted, and you can't deactivate yourself.
- **Revoked permissions and deactivations apply to existing sessions** within 60 seconds, immediately on the same server.

**Backend authorization**
- **Super Admin endpoints:** every one carries `[PlatformPermission]`, including the older legacy ones.
- **Feature gate:** a global filter on organization APIs returns 403 `FEATURE_DISABLED`.
- **Usage limits:** 409 `USAGE_LIMIT_REACHED`, with the limit, the count in use and an upgrade link.
- **Subscriptions:** 402 `SUBSCRIPTION_INACTIVE` (Phase 4).
- **Not signed in:** 401.

**Organization permission API hardening**
- **Security fix:** changing an employee's permissions previously only required *any* signed-in user of the organization, students included. It's now limited to Organization Admin and HR, and you can't change your own.
- Platform roles (`SuperAdmin`) can't be managed by an organization.
- Modules can only be granted if the institute's plan includes their feature.

**Frontend**
- **Super Admin pages:** Feature Management (5 tabs), Platform Roles, the permission matrix and Platform Users. The old static Roles & Permissions mock redirects to the real page.
- **Sidebar:** hides pages whose feature or permission is missing.
- **Guard:** one guard around the dashboard layout covers **every page, including direct URLs**. It shows a 403 page, with an upgrade link for organization admins, and a "changes are paused" notice when the subscription is inactive.

**Error handling:** every failure is classified as network, timeout, 401, 402, 403, 404, 409, 5xx or a page error (see section 1).

## 3. Files created

**Backend**
- `Models/FeatureAccess.cs`
- `Services/Access/AccessCatalog.cs`
- `Services/Access/EntitlementService.cs`
- `Services/Access/UsageLimitInterceptor.cs`
- `Services/Access/PlatformAuthorization.cs`
- `Services/Access/FeatureManagementService.cs`
- `Services/Access/PlatformRoleService.cs`
- `Controllers/AccessControllers.cs`
- `Migrations/20261125181714_AddFeatureAccessAndPlatformRoles.cs` (+ Designer)

**Tests:** `backend.Tests/FeatureAccessTests.cs`

**Database and docs**
- `database/superadmin_phase5_migration.sql`
- `database/superadmin_phase5_rollback.sql`
- `docs/SUPER_ADMIN_PHASE5_PROPOSAL.md`
- This report.

**Frontend**
- `shared/constants/accessMaps.js`
- `shared/services/accessApi.js`
- `shared/services/requestErrors.js`
- `shared/hooks/useAccess.js`
- `shared/components/access/AccessGuards.jsx`
- `features/super-admin/pages/SuperAdminFeatures.jsx`
- `features/super-admin/pages/SuperAdminRoles.jsx`
- `features/super-admin/pages/SuperAdminPermissions.jsx`
- `features/super-admin/pages/SuperAdminPlatformUsers.jsx`

## 4. Files modified

**Backend**
- `Program.cs`: registrations, the save interceptor, the global feature gate.
- `Middleware/ExceptionMiddleware.cs`: 409 for usage limits.
- `Data/ApplicationDbContext.cs`
- `Models/SuperAdmin.cs` and `Models/Subscription.cs`
- `Services/Billing/SubscriptionBillingService.cs`: copies the plan's features at activation (D6) and clears cached entitlements.
- `Controllers/PermissionController.cs`: the hardening above.
- Permission attributes added to `OrganizationLifecycleControllers.cs`, `SubscriptionBillingControllers.cs`, `SuperAdminPlatformController.cs`, `SubscriptionController.cs`, `SuperAdminDashboardController.cs` and `SuperAdminEmployeeController.cs`.
- `ApplicationDbContextModelSnapshot.cs`

**Frontend**
- `shared/layouts/DashboardLayout.jsx`: the guard.
- `features/dashboard/components/Sidebar.jsx`: gating.
- `app/routes/AppRoutes.jsx` and `shared/constants/routeConstants.js`
- `shared/services/organizationLifecycleApi.js` and `subscriptionBillingApi.js`: use the shared error describer.

**Other:** `.gitignore` (whitelisted the new SQL files).

## 5. APIs implemented

All Super Admin endpoints are under `/api/v1/super-admin` and need the listed permission.

| Area | Endpoints |
|---|---|
| Features | `GET /features` (features.view), `POST /features`, `PUT /features/{id}` (features.manage), `GET /features/history` |
| Plan features | `GET /plans/{id}/features`, `PUT /plans/{id}/features` |
| Organization features | `GET /organizations/{id}/features`, `PUT /organizations/{id}/features` |
| Usage and limits | `GET /organizations/{id}/usage`, `GET /organizations/{id}/limits`, `PUT /organizations/{id}/limits` |
| Roles | `GET /roles`, `POST /roles`, `PUT /roles/{id}`, `GET /roles/{id}/permissions`, `PUT /roles/{id}/permissions`, `GET /permissions` |
| Platform users | `GET /platform-users`, `POST /platform-users`, `POST /platform-users/{id}/roles`, `POST /platform-users/{id}/active` |
| Own access | `GET /me/permissions` |

**Organization (from the token):**
- `GET /api/v1/organization/features`: enabled features, plan and subscription access.
- `GET /api/v1/organization/usage` (admins).

Organization role and module permissions keep using the existing `/api/Permission/*` endpoints, now hardened.

## 6. Frontend routes

**New:** `/super-admin/features`, `/super-admin/roles`, `/super-admin/permissions`, `/super-admin/platform-users`. `/super-admin/roles-permissions` redirects to `/super-admin/roles`.

**Guarded:** every dashboard route (organization, HR, operations, mentor, student and Super Admin) through `RouteAccessGuard`.

## 7. Database changes

- **9 new tables:**
  - `PlatformFeatures`
  - `PlanFeatures`
  - `OrganizationFeatureOverrides`
  - `OrganizationUsageLimits`
  - `FeatureChangeHistory`
  - `PlatformRoles`
  - `PlatformPermissions`
  - `PlatformRolePermissions`
  - `PlatformUserRoles`
- **New nullable columns:** `SuperAdmins.FullName`, `SuperAdmins.CreatedAt` and `Subscriptions.EntitledFeaturesJson`.
- **Seed data:** 45 features, 32 permissions, 5 roles, 65 role-permission links, plan mappings (BASIC 21, PROFESSIONAL 41, ENTERPRISE 45), and the existing Super Admin given SUPER_ADMIN.
- Phase 3's organization Roles and Competencies (skills) are untouched and unrelated.

## 8. Migration status

**Applied locally** on 2026-11-25:
- **Backup:** `SuperAdmins`, `Subscriptions` and `SubscriptionPlans` were saved to `database/backups/*_before_phase5_20261125_235148.json`, without password hashes or MFA secrets.
- **Statements:** 37, none destructive.
- **Production:** not touched.

## 9. Feature enforcement

**Backend**
- `FeatureRouteMap` maps about 30 API route prefixes to features; the longest prefix wins. It covers HR, leave, attendance, appraisals and skills, live classes, assessments, courses, batches, syllabus, branches, employees, mentors, payment verification, finance, invoices, reports, chat and AI.
- **Unknown or uncatalogued feature codes fail closed.**
- **Not gated:** Super Admin and anonymous or public calls.

**Frontend:** `accessMaps.js` maps about 100 pages to features (the whole mentor portal also needs `academic.mentor-portal`). If the access lookup fails, the UI stays permissive and the API still refuses.

**KINI:** on the Legacy policy, so every feature stays on and nothing changes for its students, mentors, HR or employees.

## 10. Usage limit enforcement

- **Where:** `UsageLimitInterceptor`, an EF Core save interceptor registered on the application database context.
- **Order:** new limited rows are grouped by institute and resource, then locked (`GET_LOCK`, or an in-process lock in tests), counted, and the save is refused if it would go over the limit.
- **Concurrency:** a test runs 6 parallel requests for 1 free slot, and exactly 1 succeeds.
- **Error:** 409 `USAGE_LIMIT_REACHED`. Nothing is created, and existing records are never touched.
- **Exempt:** Legacy institutes and institutes without a plan (D7), unless a Super Admin sets an explicit override.

## 11. Role and permission implementation

- **Permissions come from the database** (60-second cache with invalidation), never from the token or the browser. SUPER_ADMIN always has every permission.
- **Endpoint check:** `[PlatformPermission("x")]` returns 401 for a deactivated user and 403 `PERMISSION_DENIED` when the permission is missing.
- **Escalation:**
  - Grants and removals are limited to permissions the administrator holds.
  - Only a Super Admin can assign or remove SUPER_ADMIN.
  - Assigning any other role requires holding all of its permissions.
- **Platform users** are created with an unusable random password. They use **Forgot password** on the Super Admin sign-in page, then set up two-step verification.
- **Platform vs organization:** platform roles are separate from organization roles. Organizations can't manage the `SuperAdmin` role.

## 12. Security testing results

All of these are automated:
- **Plan features:** Basic can't reach HR (leave) APIs; Professional can.
- **Overrides:** enable or disable one institute only, and expired overrides are ignored.
- **Direct API calls** can't bypass a disabled feature.
- **Limits:** student and mentor limits enforced; concurrent creation can't exceed a limit.
- **Finance** can verify payments but can't manage settings.
- **Support** can't verify payments.
- **Auditor** can read audit logs but can't reject payments or change settings.
- **Escalation** is blocked and audited.
- **Last Super Admin** is protected.
- **Revoked permissions and deactivation** apply to signed-in sessions.
- **Organization admin** can't manage platform roles or grant modules outside the plan.
- **Employee permission changes** are limited to admins and HR.
- **Tenant isolation:** the existing Phase 3 and 4 tests still pass.

Live check: all new endpoints return 401 without a session, and public pages still work.

## 13. Backend test results

`dotnet test`: **233 passed, 0 failed** (207 earlier plus 26 new in `FeatureAccessTests`).

## 14. Frontend build results

- **Build:** `vite build` succeeds.
- **ESLint:** clean on all Phase 5 files. Older errors in untouched shared files remain.

## 15. Browser testing results

- **Public pages:** still render.
- **Signed-in Super Admin and organization pages:** **not browser-tested.** The session was signed out and I don't enter passwords.
- **To finish:**
  - Sign in as Super Admin and open Feature Management, Roles, Permissions and Platform Users.
  - Sign in as an organization user (KINI) and confirm the sidebar and pages are unchanged.

## 16. Existing issues (not changed in this phase)

- The `/super-admin/governance` page (`SuperAdminGovernance.jsx`) is still a static mock on its own route.
- `ExceptionMiddleware` returns `exception.Message` in 500 responses. That can leak internal detail and should become a generic message plus a reference.
- Older lint errors remain in untouched files.

## 17. Pending issues

**Testing still to do**
- Signed-in browser verification for Phase 4 and Phase 5.
- No live two-organization browser test yet: only KINI exists locally. The tests use two in-memory organizations.

**Feature gating gaps**
- Payroll, Recruitment, Assets, Exit, HR Tickets, Certificates and Custom Branding have no backend APIs, so they are gated in the UI only.
- Some older endpoints that sit outside the mapped prefixes (e.g. `api/StudentBatch`, `api/Calendar`) are core or not feature-gated.

**Not enforced yet**
- Per-feature *write* permissions inside organizations still rely on the existing module permission tables. There's no new per-action organization permission model, by design.
- Storage and concurrent classes are not measured (D9).

## 18. Git status

- **Uncommitted:** Phases 1–5, all at your request, on top of baseline `614f3db`. Nothing pushed.
- **Not in the repository:** backups, uploads and secrets are git-ignored.

## 19. Rollback instructions

1. Stop the backend.
2. Run `database/superadmin_phase5_rollback.sql`. It drops the 9 new tables and the 3 new columns, and removes the migration-history row.
3. Revert the Phase 5 code. The files are listed in sections 3–4.

After rollback every platform user is again a full Super Admin, which was the Phase 1–4 behaviour.

## 20. Phase 6 readiness

**Ready**
- Feature restrictions and backend authorization are in place and tested across organizations.
- Phase 6 pages (support tickets, announcements, advanced reports) can use `[PlatformPermission]` and the feature catalogue: add codes such as `support.tickets`.

**Recommended before Phase 6**
- Signed-in browser verification of Phases 4–5.
- A real second test institute.
