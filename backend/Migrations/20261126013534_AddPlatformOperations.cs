using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DedupKey",
                table: "Notifications",
                type: "varchar(150)",
                maxLength: 150,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Link",
                table: "Notifications",
                type: "varchar(300)",
                maxLength: 300,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "SuperAdminId",
                table: "Notifications",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlatformAnnouncements",
                columns: table => new
                {
                    AnnouncementId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Body = table.Column<string>(type: "varchar(5000)", maxLength: 5000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Type = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Priority = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TargetScope = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AudienceJson = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublishAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublishedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    NotifiedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    AttachmentPath = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AttachmentName = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AttachmentType = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedBy = table.Column<int>(type: "int", nullable: true),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformAnnouncements", x => x.AnnouncementId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformEmailOutbox",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ToEmail = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Subject = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    HtmlBody = table.Column<string>(type: "mediumtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DedupKey = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    NextAttemptAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    LastError = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    SentAt = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformEmailOutbox", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformNotificationPreferences",
                columns: table => new
                {
                    RecipientType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RecipientId = table.Column<int>(type: "int", nullable: false),
                    NotificationType = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    InApp = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Email = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformNotificationPreferences", x => new { x.RecipientType, x.RecipientId, x.NotificationType });
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ValueJson = table.Column<string>(type: "varchar(8000)", maxLength: 8000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSettings", x => x.Key);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformSupportSlaPolicies",
                columns: table => new
                {
                    Priority = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FirstResponseMinutes = table.Column<int>(type: "int", nullable: false),
                    ResolutionMinutes = table.Column<int>(type: "int", nullable: false),
                    RoundTheClock = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSupportSlaPolicies", x => x.Priority);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformSupportTickets",
                columns: table => new
                {
                    TicketId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TicketNumber = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    CreatedByType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedById = table.Column<int>(type: "int", nullable: true),
                    CreatedByName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ContactEmail = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Subject = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Description = table.Column<string>(type: "varchar(8000)", maxLength: 8000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Category = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RelatedModule = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Priority = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AssignedToSuperAdminId = table.Column<int>(type: "int", nullable: true),
                    FirstResponseDueAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    FirstResponseAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ResolutionDueAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    SlaPausedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    SlaPausedSeconds = table.Column<long>(type: "bigint", nullable: false),
                    ReopenCount = table.Column<int>(type: "int", nullable: false),
                    LastActivityAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSupportTickets", x => x.TicketId);
                    table.ForeignKey(
                        name: "FK_PlatformSupportTickets_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlatformSupportTickets_SuperAdmins_AssignedToSuperAdminId",
                        column: x => x.AssignedToSuperAdminId,
                        principalTable: "SuperAdmins",
                        principalColumn: "SuperAdminId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformAnnouncementReads",
                columns: table => new
                {
                    AnnouncementId = table.Column<int>(type: "int", nullable: false),
                    ReaderType = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReaderId = table.Column<int>(type: "int", nullable: false),
                    ReadAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformAnnouncementReads", x => new { x.AnnouncementId, x.ReaderType, x.ReaderId });
                    table.ForeignKey(
                        name: "FK_PlatformAnnouncementReads_PlatformAnnouncements_Announcement~",
                        column: x => x.AnnouncementId,
                        principalTable: "PlatformAnnouncements",
                        principalColumn: "AnnouncementId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformAnnouncementTargets",
                columns: table => new
                {
                    AnnouncementId = table.Column<int>(type: "int", nullable: false),
                    TargetType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    TargetId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformAnnouncementTargets", x => new { x.AnnouncementId, x.TargetType, x.TargetId });
                    table.ForeignKey(
                        name: "FK_PlatformAnnouncementTargets_PlatformAnnouncements_Announceme~",
                        column: x => x.AnnouncementId,
                        principalTable: "PlatformAnnouncements",
                        principalColumn: "AnnouncementId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformSupportMessages",
                columns: table => new
                {
                    MessageId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TicketId = table.Column<int>(type: "int", nullable: false),
                    AuthorType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AuthorId = table.Column<int>(type: "int", nullable: true),
                    AuthorName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Body = table.Column<string>(type: "varchar(8000)", maxLength: 8000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    IsInternal = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSupportMessages", x => x.MessageId);
                    table.ForeignKey(
                        name: "FK_PlatformSupportMessages_PlatformSupportTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "PlatformSupportTickets",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformSupportTicketHistory",
                columns: table => new
                {
                    HistoryId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TicketId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FromValue = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ToValue = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ActorType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ActorId = table.Column<int>(type: "int", nullable: true),
                    ActorName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSupportTicketHistory", x => x.HistoryId);
                    table.ForeignKey(
                        name: "FK_PlatformSupportTicketHistory_PlatformSupportTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "PlatformSupportTickets",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PlatformSupportAttachments",
                columns: table => new
                {
                    AttachmentId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    TicketId = table.Column<int>(type: "int", nullable: false),
                    MessageId = table.Column<long>(type: "bigint", nullable: true),
                    IsInternal = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    StoragePath = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OriginalFileName = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ContentType = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UploadedByType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UploadedById = table.Column<int>(type: "int", nullable: true),
                    ScanStatus = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSupportAttachments", x => x.AttachmentId);
                    table.ForeignKey(
                        name: "FK_PlatformSupportAttachments_PlatformSupportMessages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "PlatformSupportMessages",
                        principalColumn: "MessageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlatformSupportAttachments_PlatformSupportTickets_TicketId",
                        column: x => x.TicketId,
                        principalTable: "PlatformSupportTickets",
                        principalColumn: "TicketId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_DedupKey",
                table: "Notifications",
                column: "DedupKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_SuperAdminId_IsRead",
                table: "Notifications",
                columns: new[] { "SuperAdminId", "IsRead" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformAnnouncements_ExpiresAt",
                table: "PlatformAnnouncements",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformAnnouncements_Status_PublishAt",
                table: "PlatformAnnouncements",
                columns: new[] { "Status", "PublishAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformAnnouncementTargets_TargetType_TargetId",
                table: "PlatformAnnouncementTargets",
                columns: new[] { "TargetType", "TargetId" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformEmailOutbox_DedupKey",
                table: "PlatformEmailOutbox",
                column: "DedupKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformEmailOutbox_Status_NextAttemptAt",
                table: "PlatformEmailOutbox",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportAttachments_MessageId",
                table: "PlatformSupportAttachments",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportAttachments_TicketId",
                table: "PlatformSupportAttachments",
                column: "TicketId");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportMessages_TicketId_CreatedAt",
                table: "PlatformSupportMessages",
                columns: new[] { "TicketId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportTicketHistory_TicketId_CreatedAt",
                table: "PlatformSupportTicketHistory",
                columns: new[] { "TicketId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportTickets_AssignedToSuperAdminId_Status",
                table: "PlatformSupportTickets",
                columns: new[] { "AssignedToSuperAdminId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportTickets_CreatedAt",
                table: "PlatformSupportTickets",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportTickets_OrganizationId_Status",
                table: "PlatformSupportTickets",
                columns: new[] { "OrganizationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportTickets_Status_Priority",
                table: "PlatformSupportTickets",
                columns: new[] { "Status", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformSupportTickets_TicketNumber",
                table: "PlatformSupportTickets",
                column: "TicketNumber",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Notifications_SuperAdmins_SuperAdminId",
                table: "Notifications",
                column: "SuperAdminId",
                principalTable: "SuperAdmins",
                principalColumn: "SuperAdminId",
                onDelete: ReferentialAction.Cascade);

            // ---- Phase 6 seed (codes, not ids) ----
            migrationBuilder.Sql(@"INSERT INTO `PlatformPermissions` (`Code`, `Module`, `Action`, `Description`) VALUES
('support.view', 'support', 'view', 'Read platform support tickets, including internal notes'),
('support.reply', 'support', 'reply', 'Reply and add internal notes on own or unassigned tickets'),
('support.assign', 'support', 'assign', 'Assign unassigned tickets (to self or others)'),
('support.resolve', 'support', 'resolve', 'Change status, resolve, close and reopen own or unassigned tickets'),
('support.manage', 'support', 'manage', 'Act on any ticket, reassign, change SLA policies'),
('support.export', 'support', 'export', 'Export support ticket reports'),
('announcements.view', 'announcements', 'view', 'View platform announcements'),
('announcements.create', 'announcements', 'create', 'Create announcement drafts'),
('announcements.edit', 'announcements', 'edit', 'Edit announcements'),
('announcements.publish', 'announcements', 'publish', 'Publish, schedule and unpublish announcements'),
('announcements.archive', 'announcements', 'archive', 'Archive announcements'),
('reports.view', 'reports', 'view', 'View platform reports and analytics'),
('reports.export', 'reports', 'export', 'Export platform reports'),
('notifications.view', 'notifications', 'view', 'Receive and read platform notifications'),
('organizations.monitor', 'organizations', 'monitor', 'View organization activity monitoring');");

            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'support.manage', 'support.export', 'announcements.view', 'announcements.create', 'announcements.edit', 'announcements.publish', 'announcements.archive', 'reports.view', 'reports.export', 'notifications.view', 'organizations.monitor') WHERE r.`Code` = 'SUPER_ADMIN';");

            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'support.manage', 'support.export', 'announcements.view', 'announcements.create', 'announcements.edit', 'announcements.publish', 'announcements.archive', 'reports.view', 'reports.export', 'notifications.view', 'organizations.monitor') WHERE r.`Code` = 'PLATFORM_ADMIN';");

            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'announcements.view', 'reports.view', 'notifications.view') WHERE r.`Code` = 'PLATFORM_SUPPORT';");

            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('reports.view', 'reports.export', 'notifications.view') WHERE r.`Code` = 'PLATFORM_FINANCE';");

            migrationBuilder.Sql(@"INSERT INTO `PlatformRolePermissions` (`RoleId`, `PermissionId`) SELECT r.`RoleId`, p.`PermissionId` FROM `PlatformRoles` r JOIN `PlatformPermissions` p ON p.`Code` IN ('support.view', 'announcements.view', 'reports.view', 'notifications.view', 'organizations.monitor') WHERE r.`Code` = 'PLATFORM_AUDITOR';");

            migrationBuilder.Sql(@"INSERT INTO `PlatformSupportSlaPolicies` (`Priority`, `FirstResponseMinutes`, `ResolutionMinutes`, `RoundTheClock`, `IsActive`, `UpdatedAt`) VALUES
('Critical', 60, 480, 1, 1, UTC_TIMESTAMP(6)),
('High', 240, 1440, 0, 1, UTC_TIMESTAMP(6)),
('Medium', 720, 4320, 0, 1, UTC_TIMESTAMP(6)),
('Low', 1440, 7200, 0, 1, UTC_TIMESTAMP(6));");

            migrationBuilder.Sql(@"INSERT INTO `PlatformSettings` (`Key`, `ValueJson`, `UpdatedAt`, `ConcurrencyStamp`) VALUES
('general', '{""platformName"":""Kini EduHub"",""supportEmail"":"""",""supportPhone"":"""",""businessAddress"":"""",""defaultCurrency"":""INR"",""defaultTimeZone"":""Asia/Kolkata"",""logoPath"":null}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('support', '{""categories"":[""Login and Authentication"",""Student Management"",""Mentor Management"",""Course Management"",""Batch Management"",""Live Classes"",""Attendance"",""Assessments"",""Student Payments"",""Subscription Payments"",""Invoice Issues"",""HR Management"",""Feature Access"",""Technical Issues"",""Bug Report"",""Feature Request"",""Other""],""defaultPriority"":""Medium"",""maxAttachmentMb"":5,""businessHours"":{""timeZone"":""Asia/Kolkata"",""days"":[1,2,3,4,5,6],""start"":""09:00"",""end"":""18:00""},""escalation"":{""warnBeforeDueMinutes"":30,""notifyRoleOnOverdue"":""PLATFORM_ADMIN""},""organizationReopenDays"":14}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('notifications', '{""inAppEnabled"":true,""emailEnabled"":true,""renewalReminderDays"":[30,15,7,3,1],""supportEmailToAssignee"":true,""supportEmailToOrganization"":true}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('branding', '{""logoPath"":null,""primaryColor"":""#0B2A5B"",""secondaryColor"":""#F97316"",""footerText"":""""}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', '')),
('maintenance', '{""noticeEnabled"":false,""message"":"""",""startsAt"":null,""endsAt"":null}', UTC_TIMESTAMP(6), REPLACE(UUID(), '-', ''));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"DELETE FROM `PlatformPermissions` WHERE `Code` IN ('support.view', 'support.reply', 'support.assign', 'support.resolve', 'support.manage', 'support.export', 'announcements.view', 'announcements.create', 'announcements.edit', 'announcements.publish', 'announcements.archive', 'reports.view', 'reports.export', 'notifications.view', 'organizations.monitor');");

            migrationBuilder.DropForeignKey(
                name: "FK_Notifications_SuperAdmins_SuperAdminId",
                table: "Notifications");

            migrationBuilder.DropTable(
                name: "PlatformAnnouncementReads");

            migrationBuilder.DropTable(
                name: "PlatformAnnouncementTargets");

            migrationBuilder.DropTable(
                name: "PlatformEmailOutbox");

            migrationBuilder.DropTable(
                name: "PlatformNotificationPreferences");

            migrationBuilder.DropTable(
                name: "PlatformSettings");

            migrationBuilder.DropTable(
                name: "PlatformSupportAttachments");

            migrationBuilder.DropTable(
                name: "PlatformSupportSlaPolicies");

            migrationBuilder.DropTable(
                name: "PlatformSupportTicketHistory");

            migrationBuilder.DropTable(
                name: "PlatformAnnouncements");

            migrationBuilder.DropTable(
                name: "PlatformSupportMessages");

            migrationBuilder.DropTable(
                name: "PlatformSupportTickets");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_DedupKey",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_SuperAdminId_IsRead",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "DedupKey",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "Link",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "SuperAdminId",
                table: "Notifications");
        }
    }
}
