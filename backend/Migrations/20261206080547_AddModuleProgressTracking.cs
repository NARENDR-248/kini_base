using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddModuleProgressTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClassType",
                table: "LiveClasses",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Regular")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "TopicId",
                table: "LiveClasses",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "CourseTopics",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsMandatory",
                table: "CourseTopics",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "EstimatedDurationMinutes",
                table: "CourseModules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "CourseModules",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ConcurrencyVersion",
                table: "BatchModuleCompletions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "BatchModuleCompletions",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "SyllabusVersionId",
                table: "BatchModuleCompletions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SyllabusVersionId",
                table: "Batches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BatchModuleAssignments",
                columns: table => new
                {
                    BatchModuleAssignmentId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    MentorId = table.Column<int>(type: "int", nullable: false),
                    AssignedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AssignedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BatchModuleAssignments", x => x.BatchModuleAssignmentId);
                    table.ForeignKey(
                        name: "FK_BatchModuleAssignments_Batches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "Batches",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BatchModuleAssignments_CourseModules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "CourseModules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BatchModuleAssignments_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalTable: "Mentors",
                        principalColumn: "MentorId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ClassCompletionReports",
                columns: table => new
                {
                    ClassCompletionReportId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    LiveClassId = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    MentorId = table.Column<int>(type: "int", nullable: false),
                    ClassType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Remarks = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ModuleStatusAfter = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SubmittedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassCompletionReports", x => x.ClassCompletionReportId);
                    table.ForeignKey(
                        name: "FK_ClassCompletionReports_Batches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "Batches",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassCompletionReports_CourseModules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "CourseModules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassCompletionReports_LiveClasses_LiveClassId",
                        column: x => x.LiveClassId,
                        principalTable: "LiveClasses",
                        principalColumn: "LiveClassId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClassCompletionReports_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalTable: "Mentors",
                        principalColumn: "MentorId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CourseSyllabusVersions",
                columns: table => new
                {
                    SyllabusVersionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    CourseId = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    VersionNumber = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Notes = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    SubmittedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ApprovedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ApprovedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseSyllabusVersions", x => x.SyllabusVersionId);
                    table.ForeignKey(
                        name: "FK_CourseSyllabusVersions_Courses_CourseId",
                        column: x => x.CourseId,
                        principalTable: "Courses",
                        principalColumn: "CourseId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseSyllabusVersions_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ModuleProgressAuditLogs",
                columns: table => new
                {
                    ModuleProgressAuditLogId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    EntityType = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EntityId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Details = table.Column<string>(type: "varchar(4000)", maxLength: 4000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Actor = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModuleProgressAuditLogs", x => x.ModuleProgressAuditLogId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "StudentModuleProgress",
                columns: table => new
                {
                    StudentModuleProgressId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    BatchId = table.Column<int>(type: "int", nullable: false),
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CoveredMandatoryTopics = table.Column<int>(type: "int", nullable: false),
                    RequiredMandatoryTopics = table.Column<int>(type: "int", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StudentModuleProgress", x => x.StudentModuleProgressId);
                    table.ForeignKey(
                        name: "FK_StudentModuleProgress_Batches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "Batches",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentModuleProgress_CourseModules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "CourseModules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StudentModuleProgress_Students_StudentId",
                        column: x => x.StudentId,
                        principalTable: "Students",
                        principalColumn: "StudentId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ClassCompletionReportTopics",
                columns: table => new
                {
                    ClassCompletionReportTopicId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ClassCompletionReportId = table.Column<int>(type: "int", nullable: false),
                    TopicId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClassCompletionReportTopics", x => x.ClassCompletionReportTopicId);
                    table.ForeignKey(
                        name: "FK_ClassCompletionReportTopics_ClassCompletionReports_ClassComp~",
                        column: x => x.ClassCompletionReportId,
                        principalTable: "ClassCompletionReports",
                        principalColumn: "ClassCompletionReportId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ClassCompletionReportTopics_CourseTopics_TopicId",
                        column: x => x.TopicId,
                        principalTable: "CourseTopics",
                        principalColumn: "TopicId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "CourseSyllabusVersionModules",
                columns: table => new
                {
                    SyllabusVersionModuleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    SyllabusVersionId = table.Column<int>(type: "int", nullable: false),
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    SequenceNumber = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CourseSyllabusVersionModules", x => x.SyllabusVersionModuleId);
                    table.ForeignKey(
                        name: "FK_CourseSyllabusVersionModules_CourseModules_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "CourseModules",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CourseSyllabusVersionModules_CourseSyllabusVersions_Syllabus~",
                        column: x => x.SyllabusVersionId,
                        principalTable: "CourseSyllabusVersions",
                        principalColumn: "SyllabusVersionId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_LiveClasses_TopicId",
                table: "LiveClasses",
                column: "TopicId");

            migrationBuilder.CreateIndex(
                name: "IX_Batches_SyllabusVersionId",
                table: "Batches",
                column: "SyllabusVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_BatchModuleAssignments_BatchId_ModuleId",
                table: "BatchModuleAssignments",
                columns: new[] { "BatchId", "ModuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BatchModuleAssignments_MentorId",
                table: "BatchModuleAssignments",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_BatchModuleAssignments_ModuleId",
                table: "BatchModuleAssignments",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReports_BatchId_ModuleId",
                table: "ClassCompletionReports",
                columns: new[] { "BatchId", "ModuleId" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReports_LiveClassId",
                table: "ClassCompletionReports",
                column: "LiveClassId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReports_MentorId",
                table: "ClassCompletionReports",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReports_ModuleId",
                table: "ClassCompletionReports",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReports_OrganizationId_SubmittedAtUtc",
                table: "ClassCompletionReports",
                columns: new[] { "OrganizationId", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReportTopics_ClassCompletionReportId_TopicId",
                table: "ClassCompletionReportTopics",
                columns: new[] { "ClassCompletionReportId", "TopicId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClassCompletionReportTopics_TopicId",
                table: "ClassCompletionReportTopics",
                column: "TopicId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseSyllabusVersionModules_ModuleId",
                table: "CourseSyllabusVersionModules",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_CourseSyllabusVersionModules_SyllabusVersionId_ModuleId",
                table: "CourseSyllabusVersionModules",
                columns: new[] { "SyllabusVersionId", "ModuleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseSyllabusVersions_CourseId_VersionNumber",
                table: "CourseSyllabusVersions",
                columns: new[] { "CourseId", "VersionNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CourseSyllabusVersions_OrganizationId_Status",
                table: "CourseSyllabusVersions",
                columns: new[] { "OrganizationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ModuleProgressAuditLogs_EntityType_EntityId",
                table: "ModuleProgressAuditLogs",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_ModuleProgressAuditLogs_OrganizationId_AtUtc",
                table: "ModuleProgressAuditLogs",
                columns: new[] { "OrganizationId", "AtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentModuleProgress_BatchId",
                table: "StudentModuleProgress",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentModuleProgress_ModuleId",
                table: "StudentModuleProgress",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentModuleProgress_OrganizationId_BatchId",
                table: "StudentModuleProgress",
                columns: new[] { "OrganizationId", "BatchId" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentModuleProgress_StudentId_BatchId_ModuleId",
                table: "StudentModuleProgress",
                columns: new[] { "StudentId", "BatchId", "ModuleId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Batches_CourseSyllabusVersions_SyllabusVersionId",
                table: "Batches",
                column: "SyllabusVersionId",
                principalTable: "CourseSyllabusVersions",
                principalColumn: "SyllabusVersionId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_LiveClasses_CourseTopics_TopicId",
                table: "LiveClasses",
                column: "TopicId",
                principalTable: "CourseTopics",
                principalColumn: "TopicId",
                onDelete: ReferentialAction.Restrict);

            // Backfill (adds rows and fills the new columns only; no existing data is changed or removed):
            // every course that already has modules gets syllabus version 1 = Published with its modules in
            // their current order, and that course's batches are taught against it.
            migrationBuilder.Sql(@"
INSERT INTO CourseSyllabusVersions (CourseId, OrganizationId, VersionNumber, Status, Notes, CreatedBy, CreatedAtUtc, ApprovedBy, ApprovedAtUtc)
SELECT c.CourseId, c.OrganizationId, 1, 'Published',
       'Created from the existing syllabus when module progress tracking was introduced.',
       'system:migration', UTC_TIMESTAMP(6), 'system:migration', UTC_TIMESTAMP(6)
FROM Courses c
WHERE EXISTS (SELECT 1 FROM CourseModules m WHERE m.CourseId = c.CourseId)
  AND NOT EXISTS (SELECT 1 FROM CourseSyllabusVersions v WHERE v.CourseId = c.CourseId);");

            migrationBuilder.Sql(@"
INSERT INTO CourseSyllabusVersionModules (SyllabusVersionId, ModuleId, SequenceNumber)
SELECT v.SyllabusVersionId, m.ModuleId,
       ROW_NUMBER() OVER (PARTITION BY m.CourseId ORDER BY m.ModuleNumber, m.ModuleId)
FROM CourseModules m
JOIN CourseSyllabusVersions v ON v.CourseId = m.CourseId AND v.VersionNumber = 1;");

            migrationBuilder.Sql(@"
UPDATE Batches b
JOIN CourseSyllabusVersions v ON v.CourseId = b.CourseId AND v.VersionNumber = 1
SET b.SyllabusVersionId = v.SyllabusVersionId
WHERE b.SyllabusVersionId IS NULL;");

            migrationBuilder.Sql(@"
UPDATE BatchModuleCompletions
SET Status = CASE WHEN IsCompleted = 1 THEN 'Completed' ELSE 'Pending' END;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Batches_CourseSyllabusVersions_SyllabusVersionId",
                table: "Batches");

            migrationBuilder.DropForeignKey(
                name: "FK_LiveClasses_CourseTopics_TopicId",
                table: "LiveClasses");

            migrationBuilder.DropTable(
                name: "BatchModuleAssignments");

            migrationBuilder.DropTable(
                name: "ClassCompletionReportTopics");

            migrationBuilder.DropTable(
                name: "CourseSyllabusVersionModules");

            migrationBuilder.DropTable(
                name: "ModuleProgressAuditLogs");

            migrationBuilder.DropTable(
                name: "StudentModuleProgress");

            migrationBuilder.DropTable(
                name: "ClassCompletionReports");

            migrationBuilder.DropTable(
                name: "CourseSyllabusVersions");

            migrationBuilder.DropIndex(
                name: "IX_LiveClasses_TopicId",
                table: "LiveClasses");

            migrationBuilder.DropIndex(
                name: "IX_Batches_SyllabusVersionId",
                table: "Batches");

            migrationBuilder.DropColumn(
                name: "ClassType",
                table: "LiveClasses");

            migrationBuilder.DropColumn(
                name: "TopicId",
                table: "LiveClasses");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "CourseTopics");

            migrationBuilder.DropColumn(
                name: "IsMandatory",
                table: "CourseTopics");

            migrationBuilder.DropColumn(
                name: "EstimatedDurationMinutes",
                table: "CourseModules");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "CourseModules");

            migrationBuilder.DropColumn(
                name: "ConcurrencyVersion",
                table: "BatchModuleCompletions");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "BatchModuleCompletions");

            migrationBuilder.DropColumn(
                name: "SyllabusVersionId",
                table: "BatchModuleCompletions");

            migrationBuilder.DropColumn(
                name: "SyllabusVersionId",
                table: "Batches");
        }
    }
}
