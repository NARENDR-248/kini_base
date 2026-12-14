using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddFeatureAccessAndPlatformRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "SuperAdmins",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "SuperAdmins",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "EntitledFeaturesJson",
                table: "Subscriptions",
                type: "varchar(4000)",
                maxLength: 4000,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "FeatureChangeHistory",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ChangeType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FeatureId = table.Column<int>(type: "int", nullable: true),
                    FeatureCode = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PlanId = table.Column<int>(type: "int", nullable: true),
                    OrganizationId = table.Column<int>(type: "int", nullable: true),
                    PreviousValue = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NewValue = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ChangedBy = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeatureChangeHistory", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrganizationUsageLimits",
                columns: table => new
                {
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    MaxStudents = table.Column<int>(type: "int", nullable: true),
                    MaxMentors = table.Column<int>(type: "int", nullable: true),
                    MaxEmployees = table.Column<int>(type: "int", nullable: true),
                    MaxBranches = table.Column<int>(type: "int", nullable: true),
                    MaxCourses = table.Column<int>(type: "int", nullable: true),
                    MaxBatches = table.Column<int>(type: "int", nullable: true),
                    MaxStorageMb = table.Column<int>(type: "int", nullable: true),
                    MaxConcurrentClasses = table.Column<int>(type: "int", nullable: true),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationUsageLimits", x => x.OrganizationId);
                    table.ForeignKey(
                        name: "FK_OrganizationUsageLimits_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformFeatures",
                columns: table => new
                {
                    FeatureId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Category = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsCore = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformFeatures", x => x.FeatureId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformPermissions",
                columns: table => new
                {
                    PermissionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Module = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Action = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformPermissions", x => x.PermissionId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformRoles",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Code = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsSystem = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformRoles", x => x.RoleId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrganizationFeatureOverrides",
                columns: table => new
                {
                    OverrideId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    FeatureId = table.Column<int>(type: "int", nullable: false),
                    Mode = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationFeatureOverrides", x => x.OverrideId);
                    table.ForeignKey(
                        name: "FK_OrganizationFeatureOverrides_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrganizationFeatureOverrides_PlatformFeatures_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "PlatformFeatures",
                        principalColumn: "FeatureId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlanFeatures",
                columns: table => new
                {
                    PlanFeatureId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PlanId = table.Column<int>(type: "int", nullable: false),
                    FeatureId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanFeatures", x => x.PlanFeatureId);
                    table.ForeignKey(
                        name: "FK_PlanFeatures_PlatformFeatures_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "PlatformFeatures",
                        principalColumn: "FeatureId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlanFeatures_SubscriptionPlans_PlanId",
                        column: x => x.PlanId,
                        principalTable: "SubscriptionPlans",
                        principalColumn: "PlanId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformRolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    PermissionId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformRolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_PlatformRolePermissions_PlatformPermissions_PermissionId",
                        column: x => x.PermissionId,
                        principalTable: "PlatformPermissions",
                        principalColumn: "PermissionId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PlatformRolePermissions_PlatformRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "PlatformRoles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformUserRoles",
                columns: table => new
                {
                    SuperAdminId = table.Column<int>(type: "int", nullable: false),
                    RoleId = table.Column<int>(type: "int", nullable: false),
                    AssignedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    AssignedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformUserRoles", x => new { x.SuperAdminId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_PlatformUserRoles_PlatformRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "PlatformRoles",
                        principalColumn: "RoleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlatformUserRoles_SuperAdmins_SuperAdminId",
                        column: x => x.SuperAdminId,
                        principalTable: "SuperAdmins",
                        principalColumn: "SuperAdminId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_FeatureChangeHistory_CreatedAt",
                table: "FeatureChangeHistory",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_FeatureChangeHistory_OrganizationId_CreatedAt",
                table: "FeatureChangeHistory",
                columns: new[] { "OrganizationId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_FeatureChangeHistory_PlanId_CreatedAt",
                table: "FeatureChangeHistory",
                columns: new[] { "PlanId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationFeatureOverrides_FeatureId",
                table: "OrganizationFeatureOverrides",
                column: "FeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationFeatureOverrides_OrganizationId_FeatureId",
                table: "OrganizationFeatureOverrides",
                columns: new[] { "OrganizationId", "FeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlanFeatures_FeatureId",
                table: "PlanFeatures",
                column: "FeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanFeatures_PlanId_FeatureId",
                table: "PlanFeatures",
                columns: new[] { "PlanId", "FeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformFeatures_Code",
                table: "PlatformFeatures",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformPermissions_Code",
                table: "PlatformPermissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRolePermissions_PermissionId",
                table: "PlatformRolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRoles_Code",
                table: "PlatformRoles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformUserRoles_RoleId",
                table: "PlatformUserRoles",
                column: "RoleId");

            // ---- Phase 5 seed (codes only; ids come from the database) ----
            migrationBuilder.Sql(@"INSERT INTO `PlatformFeatures` (`Code`, `Name`, `Category`, `Description`, `IsCore`, `IsActive`, `SortOrder`, `CreatedAt`, `UpdatedAt`) VALUES
('academic.student-portal', 'Student Portal', 'Academic', NULL, 1, 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.mentor-portal', 'Mentor Portal', 'Academic', NULL, 0, 1, 2, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.courses', 'Course Management', 'Academic', NULL, 0, 1, 3, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.batches', 'Batch Management', 'Academic', NULL, 0, 1, 4, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.class-scheduling', 'Class Scheduling', 'Academic', NULL, 0, 1, 5, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.live-classes', 'Live Classes', 'Academic', NULL, 0, 1, 6, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.recordings', 'Class Recordings', 'Academic', NULL, 0, 1, 7, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.course-materials', 'Course Materials', 'Academic', NULL, 0, 1, 8, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.syllabus', 'Syllabus Management', 'Academic', NULL, 0, 1, 9, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.student-attendance', 'Student Attendance', 'Academic', NULL, 0, 1, 10, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.assessments', 'Assessments', 'Academic', NULL, 0, 1, 11, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.quizzes', 'Quizzes', 'Academic', NULL, 0, 1, 12, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.certificates', 'Certificates', 'Academic', NULL, 0, 1, 13, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.student-progress', 'Student Progress', 'Academic', NULL, 0, 1, 14, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('academic.mentor-chat', 'Mentor Chat', 'Academic', NULL, 0, 1, 15, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.dashboard', 'Organization Dashboard', 'Administration', NULL, 1, 1, 16, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.admissions', 'Admissions', 'Administration', NULL, 0, 1, 17, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.enrollment-approvals', 'Enrollment Approvals', 'Administration', NULL, 0, 1, 18, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.payment-verification', 'Payment Verification', 'Administration', NULL, 0, 1, 19, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.fees-payments', 'Fees and Payments', 'Administration', NULL, 0, 1, 20, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.invoices', 'Invoices', 'Administration', NULL, 0, 1, 21, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.revenue-reports', 'Revenue Reports', 'Administration', NULL, 0, 1, 22, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.branches', 'Branch Management', 'Administration', NULL, 0, 1, 23, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.employees', 'Employee Management', 'Administration', NULL, 0, 1, 24, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('admin.operations-portal', 'Operations Portal', 'Administration', NULL, 0, 1, 25, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.dashboard', 'HR Dashboard', 'HR', NULL, 0, 1, 26, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.onboarding', 'Employee Onboarding', 'HR', NULL, 0, 1, 27, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.attendance', 'Employee Attendance', 'HR', NULL, 0, 1, 28, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.leave', 'Leave Management', 'HR', NULL, 0, 1, 29, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.holidays', 'Holidays', 'HR', NULL, 0, 1, 30, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.payroll', 'Payroll', 'HR', NULL, 0, 1, 31, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.payslips', 'Payslips', 'HR', NULL, 0, 1, 32, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.recruitment', 'Recruitment', 'HR', NULL, 0, 1, 33, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.appraisals', 'Appraisals', 'HR', NULL, 0, 1, 34, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.assets', 'Asset Management', 'HR', NULL, 0, 1, 35, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.exit', 'Exit Management', 'HR', NULL, 0, 1, 36, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.tickets', 'HR Tickets', 'HR', NULL, 0, 1, 37, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('hr.reports', 'HR Reports', 'HR', NULL, 0, 1, 38, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.ai-career-coach', 'AI Career Coach', 'Advanced', NULL, 0, 1, 39, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.chatbot', 'Kini Assistant Chatbot', 'Advanced', NULL, 0, 1, 40, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.analytics', 'Advanced Analytics', 'Advanced', NULL, 0, 1, 41, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.upi-gateway', 'Online UPI Gateway', 'Advanced', NULL, 0, 1, 42, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.advanced-reports', 'Advanced Reports', 'Advanced', NULL, 0, 1, 43, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.custom-branding', 'Custom Branding', 'Advanced', NULL, 0, 1, 44, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('adv.data-export', 'Data Export', 'Advanced', NULL, 0, 1, 45, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));");
            migrationBuilder.Sql(@"INSERT INTO `PlatformPermissions` (`Code`, `Module`, `Action`, `Description`) VALUES
('organizations.view', 'organizations', 'view', NULL),
('organizations.create', 'organizations', 'create', NULL),
('organizations.edit', 'organizations', 'edit', NULL),
('organizations.approve', 'organizations', 'approve', NULL),
('organizations.reject', 'organizations', 'reject', NULL),
('organizations.suspend', 'organizations', 'suspend', NULL),
('organizations.activate', 'organizations', 'activate', NULL),
('organizations.archive', 'organizations', 'archive', NULL),
('organizations.export', 'organizations', 'export', NULL),
('subscriptions.view', 'subscriptions', 'view', NULL),
('subscriptions.manage', 'subscriptions', 'manage', NULL),
('plans.view', 'plans', 'view', NULL),
('plans.manage', 'plans', 'manage', NULL),
('payments.view', 'payments', 'view', NULL),
('payments.verify', 'payments', 'verify', NULL),
('payments.reject', 'payments', 'reject', NULL),
('invoices.view', 'invoices', 'view', NULL),
('invoices.export', 'invoices', 'export', NULL),
('invoices.email', 'invoices', 'email', NULL),
('revenue.view', 'revenue', 'view', NULL),
('revenue.export', 'revenue', 'export', NULL),
('features.view', 'features', 'view', NULL),
('features.manage', 'features', 'manage', NULL),
('roles.view', 'roles', 'view', NULL),
('roles.manage', 'roles', 'manage', NULL),
('platform-users.view', 'platform-users', 'view', NULL),
('platform-users.manage', 'platform-users', 'manage', NULL),
('audit.view', 'audit', 'view', NULL),
('audit.export', 'audit', 'export', NULL),
('settings.view', 'settings', 'view', NULL),
('settings.manage', 'settings', 'manage', NULL),
('dashboard.view', 'dashboard', 'view', NULL);");
            migrationBuilder.Sql(@"INSERT INTO `PlatformRoles` (`Code`, `Name`, `Description`, `IsSystem`, `IsActive`, `CreatedAt`, `UpdatedAt`, `ConcurrencyStamp`) VALUES
('SUPER_ADMIN', 'Super Admin', 'Complete platform administration.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('PLATFORM_ADMIN', 'Platform Admin', 'Manages organizations, applications and subscriptions.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('PLATFORM_FINANCE', 'Platform Finance', 'Verifies subscription payments; invoices and revenue.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('PLATFORM_SUPPORT', 'Platform Support', 'Read-only organization and subscription summaries for support.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('PLATFORM_AUDITOR', 'Platform Auditor', 'Reads audit logs and financial records; changes nothing.', 1, 1, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6), REPLACE(UUID(), '-', ''));");
            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('organizations.view', 'organizations.create', 'organizations.edit', 'organizations.approve', 'organizations.reject', 'organizations.suspend', 'organizations.activate', 'organizations.archive', 'organizations.export', 'subscriptions.view', 'subscriptions.manage', 'plans.view', 'plans.manage', 'payments.view', 'payments.verify', 'payments.reject', 'invoices.view', 'invoices.export', 'invoices.email', 'revenue.view', 'revenue.export', 'features.view', 'features.manage', 'roles.view', 'roles.manage', 'platform-users.view', 'platform-users.manage', 'audit.view', 'audit.export', 'settings.view', 'settings.manage', 'dashboard.view') WHERE r.`Code` = 'SUPER_ADMIN';");
            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('organizations.view', 'organizations.create', 'organizations.edit', 'organizations.approve', 'organizations.reject', 'organizations.suspend', 'organizations.activate', 'organizations.export', 'subscriptions.view', 'subscriptions.manage', 'plans.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_ADMIN';");
            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('payments.view', 'payments.verify', 'payments.reject', 'invoices.view', 'invoices.export', 'invoices.email', 'revenue.view', 'revenue.export', 'subscriptions.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_FINANCE';");
            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('organizations.view', 'subscriptions.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_SUPPORT';");
            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('audit.view', 'audit.export', 'organizations.view', 'subscriptions.view', 'payments.view', 'invoices.view', 'revenue.view', 'dashboard.view') WHERE r.`Code` = 'PLATFORM_AUDITOR';");
            migrationBuilder.Sql(@"INSERT INTO `PlatformUserRoles` (`SuperAdminId`, `RoleId`, `AssignedAt`, `AssignedBy`) SELECT s.`SuperAdminId`, r.`RoleId`, UTC_TIMESTAMP(6), NULL FROM `SuperAdmins` s JOIN `PlatformRoles` r ON r.`Code` = 'SUPER_ADMIN';");
            migrationBuilder.Sql(@"INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('academic.student-portal', 'academic.mentor-portal', 'academic.courses', 'academic.batches', 'academic.class-scheduling', 'academic.live-classes', 'academic.recordings', 'academic.course-materials', 'academic.syllabus', 'academic.student-attendance', 'academic.assessments', 'academic.quizzes', 'academic.certificates', 'academic.student-progress', 'academic.mentor-chat', 'admin.dashboard', 'admin.admissions', 'admin.enrollment-approvals', 'admin.payment-verification', 'admin.fees-payments', 'admin.invoices') WHERE pl.`Code` = 'BASIC';");
            migrationBuilder.Sql(@"INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('academic.student-portal', 'academic.mentor-portal', 'academic.courses', 'academic.batches', 'academic.class-scheduling', 'academic.live-classes', 'academic.recordings', 'academic.course-materials', 'academic.syllabus', 'academic.student-attendance', 'academic.assessments', 'academic.quizzes', 'academic.certificates', 'academic.student-progress', 'academic.mentor-chat', 'admin.dashboard', 'admin.admissions', 'admin.enrollment-approvals', 'admin.payment-verification', 'admin.fees-payments', 'admin.invoices', 'admin.revenue-reports', 'admin.branches', 'admin.employees', 'admin.operations-portal', 'hr.dashboard', 'hr.onboarding', 'hr.attendance', 'hr.leave', 'hr.holidays', 'hr.payroll', 'hr.payslips', 'hr.recruitment', 'hr.appraisals', 'hr.assets', 'hr.exit', 'hr.tickets', 'hr.reports', 'adv.advanced-reports', 'adv.data-export', 'adv.upi-gateway') WHERE pl.`Code` = 'PROFESSIONAL';");
            migrationBuilder.Sql(@"INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('academic.student-portal', 'academic.mentor-portal', 'academic.courses', 'academic.batches', 'academic.class-scheduling', 'academic.live-classes', 'academic.recordings', 'academic.course-materials', 'academic.syllabus', 'academic.student-attendance', 'academic.assessments', 'academic.quizzes', 'academic.certificates', 'academic.student-progress', 'academic.mentor-chat', 'admin.dashboard', 'admin.admissions', 'admin.enrollment-approvals', 'admin.payment-verification', 'admin.fees-payments', 'admin.invoices', 'admin.revenue-reports', 'admin.branches', 'admin.employees', 'admin.operations-portal', 'hr.dashboard', 'hr.onboarding', 'hr.attendance', 'hr.leave', 'hr.holidays', 'hr.payroll', 'hr.payslips', 'hr.recruitment', 'hr.appraisals', 'hr.assets', 'hr.exit', 'hr.tickets', 'hr.reports', 'adv.ai-career-coach', 'adv.chatbot', 'adv.analytics', 'adv.upi-gateway', 'adv.advanced-reports', 'adv.custom-branding', 'adv.data-export') WHERE pl.`Code` = 'ENTERPRISE';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FeatureChangeHistory");

            migrationBuilder.DropTable(
                name: "OrganizationFeatureOverrides");

            migrationBuilder.DropTable(
                name: "OrganizationUsageLimits");

            migrationBuilder.DropTable(
                name: "PlanFeatures");

            migrationBuilder.DropTable(
                name: "PlatformRolePermissions");

            migrationBuilder.DropTable(
                name: "PlatformUserRoles");

            migrationBuilder.DropTable(
                name: "PlatformFeatures");

            migrationBuilder.DropTable(
                name: "PlatformPermissions");

            migrationBuilder.DropTable(
                name: "PlatformRoles");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "SuperAdmins");

            migrationBuilder.DropColumn(
                name: "FullName",
                table: "SuperAdmins");

            migrationBuilder.DropColumn(
                name: "EntitledFeaturesJson",
                table: "Subscriptions");
        }
    }
}
