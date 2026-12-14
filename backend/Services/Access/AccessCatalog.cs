namespace TalentSphereAPI.Services.Access
{
    /// <summary>Stable feature codes used in code (the full catalogue lives in PlatformFeatures).</summary>
    public static class FeatureCodes
    {
        public const string StudentPortal = "academic.student-portal";
        public const string MentorPortal = "academic.mentor-portal";
        public const string Courses = "academic.courses";
        public const string Batches = "academic.batches";
        public const string LiveClasses = "academic.live-classes";
        public const string Syllabus = "academic.syllabus";
        public const string StudentAttendance = "academic.student-attendance";
        public const string Assessments = "academic.assessments";
        public const string MentorChat = "academic.mentor-chat";
        public const string Dashboard = "admin.dashboard";
        public const string PaymentVerification = "admin.payment-verification";
        public const string EnrollmentApprovals = "admin.enrollment-approvals";
        public const string FeesPayments = "admin.fees-payments";
        public const string Invoices = "admin.invoices";
        public const string RevenueReports = "admin.revenue-reports";
        public const string Branches = "admin.branches";
        public const string Employees = "admin.employees";
        public const string HrDashboard = "hr.dashboard";
        public const string HrAttendance = "hr.attendance";
        public const string HrLeave = "hr.leave";
        public const string HrHolidays = "hr.holidays";
        public const string HrAppraisals = "hr.appraisals";
        public const string AiCareerCoach = "adv.ai-career-coach";
    }

    /// <summary>
    /// Which API route belongs to which feature. One central table (longest prefix wins) so it is
    /// easy to review. Routes not listed are core or platform-level and not feature-gated.
    /// Only organization users are gated; Super Admin and anonymous/public calls are not.
    /// </summary>
    public static class FeatureRouteMap
    {
        private static readonly (string Prefix, string Feature)[] Routes =
        {
            ("/api/hr/attendance", FeatureCodes.HrAttendance),
            ("/api/hr/leave", FeatureCodes.HrLeave),
            ("/api/hr/calendar", FeatureCodes.HrHolidays),
            ("/api/hr/holidays", FeatureCodes.HrHolidays),
            ("/api/hr/weekly-offs", FeatureCodes.HrHolidays),
            ("/api/hr/shifts", FeatureCodes.HrAttendance),
            ("/api/hr/shift-assignments", FeatureCodes.HrAttendance),
            ("/api/hr/attendance-policy", FeatureCodes.HrAttendance),
            ("/api/hr/attendance-setup", FeatureCodes.HrAttendance),
            ("/api/hr/staff-devices", FeatureCodes.HrAttendance),
            ("/api/hr/performance", FeatureCodes.HrAppraisals),
            ("/api/hr", FeatureCodes.HrDashboard),
            ("/api/v1/leave-requests", FeatureCodes.HrLeave),
            ("/api/EmployeeAttendance", FeatureCodes.HrAttendance),
            ("/api/v1/goals", FeatureCodes.HrAppraisals),
            ("/api/Competency", FeatureCodes.HrAppraisals),
            ("/api/RoleCompetency", FeatureCodes.HrAppraisals),
            ("/api/Role", FeatureCodes.HrAppraisals),
            ("/api/v1/skills", FeatureCodes.HrAppraisals),
            ("/api/v1/live-classes", FeatureCodes.LiveClasses),
            ("/api/jitsi-attendance", FeatureCodes.StudentAttendance),
            ("/api/Attendance", FeatureCodes.StudentAttendance),
            ("/api/Assessment", FeatureCodes.Assessments),
            ("/api/AssessmentQuestion", FeatureCodes.Assessments),
            ("/api/StudentAssessment", FeatureCodes.Assessments),
            ("/api/v1/mentor/assessments", FeatureCodes.Assessments),
            ("/api/v1/organization/courses", FeatureCodes.Syllabus),   // /organization/courses/{id}/syllabus
            ("/api/v1/courses", FeatureCodes.Courses),
            ("/api/v1/organization/batches", FeatureCodes.Batches),
            ("/api/v1/organization/branches", FeatureCodes.Branches),
            ("/api/v1/organization/employees", FeatureCodes.Employees),
            ("/api/v1/organization/departments", FeatureCodes.Employees),
            ("/api/v1/organization/teams", FeatureCodes.Employees),
            ("/api/v1/organization/mentors", FeatureCodes.MentorPortal),
            ("/api/v1/organization/enrollment-payments", FeatureCodes.PaymentVerification),
            ("/api/v1/organization/enrollment-approvals", FeatureCodes.EnrollmentApprovals),
            ("/api/v1/organization/finance", FeatureCodes.FeesPayments),
            ("/api/v1/invoices", FeatureCodes.Invoices),
            ("/api/v1/reports", FeatureCodes.RevenueReports),
            ("/api/v1/chat", FeatureCodes.MentorChat),
            ("/api/AI", FeatureCodes.AiCareerCoach),
        };

        // Longest prefixes first so /api/hr/leave beats /api/hr.
        private static readonly (string Prefix, string Feature)[] Ordered = Routes.OrderByDescending(r => r.Prefix.Length).ToArray();

        public static string? FeatureFor(PathString path)
        {
            foreach (var (prefix, feature) in Ordered)
                if (path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase))
                    return feature;
            return null;
        }

        public static IReadOnlyList<(string Prefix, string Feature)> All => Routes;
    }

    /// <summary>Platform (Kini EduHub staff) permission codes, module.action.</summary>
    public static class PlatformPermissionCodes
    {
        public const string OrganizationsView = "organizations.view";
        public const string OrganizationsCreate = "organizations.create";
        public const string OrganizationsEdit = "organizations.edit";
        public const string OrganizationsApprove = "organizations.approve";
        public const string OrganizationsReject = "organizations.reject";
        public const string OrganizationsSuspend = "organizations.suspend";
        public const string OrganizationsActivate = "organizations.activate";
        public const string OrganizationsArchive = "organizations.archive";
        public const string OrganizationsExport = "organizations.export";
        public const string SubscriptionsView = "subscriptions.view";
        public const string SubscriptionsManage = "subscriptions.manage";
        public const string PlansView = "plans.view";
        public const string PlansManage = "plans.manage";
        public const string PaymentsView = "payments.view";
        public const string PaymentsVerify = "payments.verify";
        public const string PaymentsReject = "payments.reject";
        public const string InvoicesView = "invoices.view";
        public const string InvoicesExport = "invoices.export";
        public const string InvoicesEmail = "invoices.email";
        public const string RevenueView = "revenue.view";
        public const string RevenueExport = "revenue.export";
        public const string FeaturesView = "features.view";
        public const string FeaturesManage = "features.manage";
        public const string RolesView = "roles.view";
        public const string RolesManage = "roles.manage";
        public const string PlatformUsersView = "platform-users.view";
        public const string PlatformUsersManage = "platform-users.manage";
        public const string AuditView = "audit.view";
        public const string AuditExport = "audit.export";
        public const string SettingsView = "settings.view";
        public const string SettingsManage = "settings.manage";
        public const string DashboardView = "dashboard.view";

        // Phase 6: platform operations
        public const string SupportView = "support.view";
        public const string SupportReply = "support.reply";
        public const string SupportAssign = "support.assign";
        public const string SupportResolve = "support.resolve";
        public const string SupportManage = "support.manage";
        public const string SupportExport = "support.export";
        public const string AnnouncementsView = "announcements.view";
        public const string AnnouncementsCreate = "announcements.create";
        public const string AnnouncementsEdit = "announcements.edit";
        public const string AnnouncementsPublish = "announcements.publish";
        public const string AnnouncementsArchive = "announcements.archive";
        public const string ReportsView = "reports.view";
        public const string ReportsExport = "reports.export";
        public const string NotificationsView = "notifications.view";
        public const string OrganizationsMonitor = "organizations.monitor";
    }

    /// <summary>Resources whose count is limited per organization.</summary>
    public enum LimitedResource { Students, Mentors, Employees, Branches, Courses, Batches }
}
