// HRMS Step 6 regression: GET /api/Permission/employees/{id} now returns effective rows (employee row, else institute
// role row, else role default) with a `source`. The frontend merge must take those rows as final for every module, so
// staff with no saved permissions get their role defaults and an explicit "off" still wins over a role default.
import { beforeEach, describe, expect, it, vi } from "vitest";

const routes = {};
vi.mock("@shared/services/apiClient", () => ({
  default: { get: vi.fn(async (url) => ({ data: routes[url] ?? [] })) },
}));

import { permissionApi } from "@shared/services/platformModulesApi";

// The seeded Mentor defaults (permissions table, organization null), as /api/Permission/roles/Mentor returns them.
const MENTOR_DEFAULTS = {
  Dashboard: [1, 1, 0, 0, 0], Employees: [0, 0, 0, 0, 0], Courses: [1, 1, 0, 1, 0], Batches: [1, 1, 0, 1, 0],
  Attendance: [1, 1, 1, 1, 0], Assessments: [1, 1, 1, 1, 0], Reports: [1, 1, 0, 0, 0], LiveClass: [1, 1, 1, 1, 0],
  EmployeeProfile: [1, 1, 1, 1, 0], Students: [1, 1, 0, 0, 0],
};
const MODULE_IDS = { Dashboard: 1, Employees: 2, Courses: 3, Batches: 4, Attendance: 5, Assessments: 6, Reports: 7, LiveClass: 8, EmployeeProfile: 9, Students: 10 };
const row = (module, [a, v, ad, e, d], extra = {}) => ({
  permissionId: MODULE_IDS[module], module, canAccess: !!a, canView: !!v, canAdd: !!ad, canEdit: !!e, canDelete: !!d, ...extra,
});
const roleRows = () => Object.entries(MENTOR_DEFAULTS).map(([m, f]) => row(m, f, { role: "Mentor", organizationId: 1 }));
const byModule = (rows) => Object.fromEntries(rows.map((r) => [r.module, r]));

describe("effective employee permissions (role-default fix)", () => {
  beforeEach(() => {
    for (const k of Object.keys(routes)) delete routes[k];
    routes["/api/Permission/roles/Mentor"] = roleRows();
  });

  it("gives a mentor with no saved rows every role-default module", async () => {
    // New backend shape: every module resolved, source RoleDefault where no employee row exists.
    routes["/api/Permission/employees/19"] = Object.entries(MENTOR_DEFAULTS).map(([m, f]) =>
      row(m, f, { employeeId: 19, source: f[0] ? "RoleDefault" : "None" }));
    const merged = byModule(await permissionApi.effectiveByEmployee(19, "mentor"));
    for (const [module, f] of Object.entries(MENTOR_DEFAULTS)) {
      expect(merged[module].canAccess, module).toBe(!!f[0]);
      expect(merged[module].canView, module).toBe(!!f[1]);
      expect(merged[module].canEdit, module).toBe(!!f[3]);
    }
    expect(Object.values(merged).filter((r) => r.canAccess)).toHaveLength(9);
  });

  it("keeps an explicit 'off' saved for the employee over the role default", async () => {
    routes["/api/Permission/employees/19"] = Object.entries(MENTOR_DEFAULTS).map(([m, f]) =>
      m === "Attendance" ? row(m, [0, 0, 0, 0, 0], { employeeId: 19, source: "Employee" })
        : row(m, f, { employeeId: 19, source: f[0] ? "RoleDefault" : "None" }));
    const merged = byModule(await permissionApi.effectiveByEmployee(19, "mentor"));
    expect(merged.Attendance.canAccess).toBe(false);
    expect(merged.Attendance.canView).toBe(false);
    expect(merged.LiveClass.canAccess).toBe(true);
  });

  it("keeps an explicit grant beyond the role default", async () => {
    routes["/api/Permission/employees/19"] = Object.entries(MENTOR_DEFAULTS).map(([m, f]) =>
      m === "Employees" ? row(m, [1, 1, 0, 0, 0], { employeeId: 19, source: "Employee" })
        : row(m, f, { employeeId: 19, source: f[0] ? "RoleDefault" : "None" }));
    const merged = byModule(await permissionApi.effectiveByEmployee(19, "mentor"));
    expect(merged.Employees.canAccess).toBe(true);
    expect(merged.Employees.canEdit).toBe(false);
  });

  it("documents the old bug: all-false placeholder rows override the role defaults", async () => {
    // What the backend used to return for staff with no saved rows. The frontend trusts employee rows, which is why
    // the fix belongs in the backend endpoint.
    routes["/api/Permission/employees/19"] = Object.keys(MENTOR_DEFAULTS).map((m) => row(m, [0, 0, 0, 0, 0], { employeeId: 19 }));
    const merged = byModule(await permissionApi.effectiveByEmployee(19, "mentor"));
    expect(Object.values(merged).some((r) => r.canAccess)).toBe(false);
  });
});
