/**
 * Which feature a page belongs to, and which platform permission a Super Admin page needs.
 * Feature codes match the backend catalogue (PlatformFeatures.Code). This maps pages to
 * features only; which plan includes which feature lives in the backend database.
 * The backend enforces the same rules; these maps hide menu items and guard direct URLs.
 */

/** Keyed by the first two path segments, e.g. "/employee/hr-leave". */
const FEATURE_BY_PAGE = {
  // Organization admin
  "/organization/employees": "admin.employees",
  "/organization/designations": "admin.employees",
  "/organization/levels": "admin.employees",
  "/organization/teams": "admin.employees",
  "/organization/mentors": "academic.mentor-portal",
  "/organization/tutors": "academic.mentor-portal",
  "/organization/tutor-assignments": "academic.mentor-portal",
  "/organization/courses": "academic.courses",
  "/organization/batches": "academic.batches",
  "/organization/classes": "academic.class-scheduling",
  "/organization/webinars": "academic.class-scheduling",
  "/organization/live-classes": "academic.live-classes",
  "/organization/course-materials": "academic.course-materials",
  "/organization/syllabus": "academic.syllabus",
  "/organization/payroll": "hr.payroll",
  "/organization/revenue": "admin.revenue-reports",
  "/organization/reports": "admin.revenue-reports",
  "/organization/invoices": "admin.invoices",
  "/organization/attendance": "academic.student-attendance",
  "/organization/attendance-setup": "hr.attendance",
  "/organization/certificates": "academic.certificates",
  "/organization/branches": "admin.branches",
  "/organization/skills": "hr.appraisals",
  "/organization/goals": "hr.appraisals",
  "/organization/competencies": "hr.appraisals",
  "/organization/performance": "hr.appraisals",
  "/organization/assessments": "academic.assessments",
  "/organization/finance": "admin.fees-payments",
  "/organization/approvals": "admin.enrollment-approvals",
  "/organization/ai-career-coach": "adv.ai-career-coach",

  // HR and operations (employee portal)
  "/employee/hr-dashboard": "hr.dashboard",
  "/employee/hr-work-center": "hr.dashboard",
  "/employee/hr-workspace": "hr.dashboard",
  "/employee/hr-employees": "hr.dashboard",
  "/employee/hr-mentors": "hr.dashboard",
  "/employee/hr-documents": "hr.dashboard",
  "/employee/hr-shifts": "hr.attendance",
  "/employee/hr-syllabus": "hr.dashboard",
  "/employee/hr-onboarding": "hr.onboarding",
  "/employee/hr-attendance": "hr.attendance",
  "/employee/hr-teaching": "hr.attendance",
  "/employee/hr-leave": "hr.leave",
  "/employee/hr-holidays": "hr.holidays",
  "/employee/hr-payroll": "hr.payroll",
  "/employee/hr-payslips": "hr.payslips",
  "/employee/hr-recruitment": "hr.recruitment",
  "/employee/hr-performance": "hr.appraisals",
  "/employee/hr-appraisal": "hr.appraisals",
  "/employee/hr-assets": "hr.assets",
  "/employee/hr-exit": "hr.exit",
  "/employee/hr-tickets": "hr.tickets",
  "/employee/hr-reports": "hr.reports",
  "/employee/hr-settings": "hr.dashboard",
  // HR announcements and resources are served by /api/hr/* (hr.dashboard).
  "/employee/announcements": "hr.dashboard",
  "/employee/resources": "hr.dashboard",
  "/employee/operations-dashboard": "admin.operations-portal",
  "/employee/operations-admissions": "admin.admissions",
  "/employee/operations-enrollments": "admin.enrollment-approvals",
  "/employee/operations-student-support": "admin.operations-portal",
  "/employee/operations-scheduling": "academic.class-scheduling",
  "/employee/live-classes": "academic.live-classes",
  "/employee/recorded-sessions": "academic.recordings",
  "/employee/assessments": "academic.assessments",
  "/employee/attendance": "hr.attendance",
  "/employee/leave": "hr.leave",
  "/employee/performance": "hr.appraisals",
  "/employee/goals": "hr.appraisals",
  "/employee/skills": "hr.appraisals",
  "/employee/ai-career-coach": "adv.ai-career-coach",
  "/employee/certificates": "academic.certificates",
  "/employee/messages": "academic.mentor-chat",
  "/employee/syllabus": "academic.syllabus",

  // Mentor portal (the whole portal also needs academic.mentor-portal)
  "/mentor/live-classes": "academic.live-classes",
  "/mentor/recorded-sessions": "academic.recordings",
  "/mentor/assessments": "academic.assessments",
  "/mentor/syllabus": "academic.syllabus",
  "/mentor/messages": "academic.mentor-chat",
  "/mentor/attendance": "academic.student-attendance",
  "/mentor/leave": "hr.leave",
  "/mentor/webinars-meetings": "academic.class-scheduling",

  // Student portal
  "/student/live-classes": "academic.live-classes",
  "/student/my-classes": "academic.live-classes",
  "/student/classes": "academic.live-classes",
  "/student/recordings": "academic.recordings",
  "/student/syllabus": "academic.syllabus",
  "/student/materials": "academic.course-materials",
  "/student/quizzes": "academic.quizzes",
  "/student/progress": "academic.student-progress",
  "/student/assessments": "academic.assessments",
  "/student/certificates": "academic.certificates",
  "/student/attendance": "academic.student-attendance",
  "/student/ai-career-coach": "adv.ai-career-coach",
  "/student/mentor-chat": "academic.mentor-chat",
  "/student/class-schedule": "academic.class-scheduling",
  "/student/calendar": "academic.class-scheduling",
  "/student/payments": "admin.fees-payments",
};

const PORTAL_FEATURE = { mentor: "academic.mentor-portal" };

const pageKey = (pathname) => {
  const parts = String(pathname || "").split("?")[0].split("/").filter(Boolean);
  return parts.length >= 2 ? `/${parts[0]}/${parts[1]}` : `/${parts[0] || ""}`;
};

/** Feature codes a page needs (empty = always available). */
export const featuresForPath = (pathname) => {
  const codes = [];
  const portal = PORTAL_FEATURE[String(pathname || "").split("/").filter(Boolean)[0]];
  if (portal) codes.push(portal);
  const feature = FEATURE_BY_PAGE[pageKey(pathname)];
  if (feature) codes.push(feature);
  return codes;
};

/** Super Admin pages → platform permission needed to open them. */
const PERMISSION_BY_PAGE = {
  "/super-admin/dashboard": "dashboard.view",
  "/super-admin/organizations": "organizations.view",
  // Cross-organization people and course views use organizations.view on the backend.
  "/super-admin/students": "organizations.view",
  "/super-admin/employees": "organizations.view",
  "/super-admin/users": "organizations.view",
  "/super-admin/courses": "organizations.view",
  "/super-admin/analytics": "dashboard.view",
  "/super-admin/reports": "reports.view",
  "/super-admin/support": "support.view",
  // Kini EduHub's own demo and contact leads from /platform.
  "/super-admin/leads": "organizations.view",
  "/super-admin/announcements": "announcements.view",
  "/super-admin/notifications": "notifications.view",
  "/super-admin/governance": "audit.view",
  "/super-admin/approvals": "organizations.view",
  "/super-admin/plans": "plans.view",
  "/super-admin/price-plans": "plans.view",
  "/super-admin/subscriptions": "subscriptions.view",
  "/super-admin/payments": "payments.view",
  "/super-admin/invoices": "invoices.view",
  "/super-admin/revenue": "revenue.view",
  "/super-admin/features": "features.view",
  "/super-admin/roles": "roles.view",
  "/super-admin/permissions": "roles.view",
  "/super-admin/platform-users": "platform-users.view",
  "/super-admin/audit-logs": "audit.view",
  "/super-admin/settings": "settings.view",
};

export const permissionForPath = (pathname) => PERMISSION_BY_PAGE[pageKey(pathname)] ?? null;
