using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddExamSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "StudentAssessments",
                type: "varchar(255)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<byte>(
                name: "ActiveMarker",
                table: "StudentAssessments",
                type: "tinyint unsigned",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AttemptNo",
                table: "StudentAssessments",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeadlineAt",
                table: "StudentAssessments",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "StudentAssessments",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ReviewStatus",
                table: "StudentAssessments",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "StudentAssessments",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedBy",
                table: "StudentAssessments",
                type: "varchar(60)",
                maxLength: 60,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "SessionId",
                table: "StudentAssessments",
                type: "varchar(32)",
                maxLength: 32,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ShuffleSeed",
                table: "StudentAssessments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SubmittedBy",
                table: "StudentAssessments",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "SuspiciousEvents",
                table: "StudentAssessments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalEvents",
                table: "StudentAssessments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "SavedAt",
                table: "StudentAssessmentAnswers",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AutoSubmitAfterViolations",
                table: "Assessments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaxAttempts",
                table: "Assessments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleOptions",
                table: "Assessments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleQuestions",
                table: "Assessments",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "SuspiciousThreshold",
                table: "Assessments",
                type: "int",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.CreateTable(
                name: "assessment_attempt_events",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    StudentAssessmentId = table.Column<int>(type: "int", nullable: false),
                    AssessmentId = table.Column<int>(type: "int", nullable: false),
                    StudentId = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<int>(type: "int", nullable: true),
                    Type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Count = table.Column<int>(type: "int", nullable: false),
                    Suspicious = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Detail = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ClientTime = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    OccurredAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assessment_attempt_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assessment_attempt_events_StudentAssessments_StudentAssessme~",
                        column: x => x.StudentAssessmentId,
                        principalTable: "StudentAssessments",
                        principalColumn: "StudentAssessmentId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessments_Status_DeadlineAt",
                table: "StudentAssessments",
                columns: new[] { "Status", "DeadlineAt" });

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessments_StudentId_AssessmentId_ActiveMarker",
                table: "StudentAssessments",
                columns: new[] { "StudentId", "AssessmentId", "ActiveMarker" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessmentAnswers_StudentAssessmentId_QuestionId",
                table: "StudentAssessmentAnswers",
                columns: new[] { "StudentAssessmentId", "QuestionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_assessment_attempt_events_OrganizationId_OccurredAt",
                table: "assessment_attempt_events",
                columns: new[] { "OrganizationId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_assessment_attempt_events_StudentAssessmentId_OccurredAt",
                table: "assessment_attempt_events",
                columns: new[] { "StudentAssessmentId", "OccurredAt" });

            // Dropped last (moved by hand): the new composite indexes above start with the same columns,
            // so the foreign keys on StudentId / StudentAssessmentId stay covered throughout.
            migrationBuilder.DropIndex(
                name: "IX_StudentAssessments_StudentId",
                table: "StudentAssessments");

            migrationBuilder.DropIndex(
                name: "IX_StudentAssessmentAnswers_StudentAssessmentId",
                table: "StudentAssessmentAnswers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Recreated first (moved by hand) so the foreign keys always have an index.

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessments_StudentId",
                table: "StudentAssessments",
                column: "StudentId");

            migrationBuilder.CreateIndex(
                name: "IX_StudentAssessmentAnswers_StudentAssessmentId",
                table: "StudentAssessmentAnswers",
                column: "StudentAssessmentId");

            migrationBuilder.DropTable(
                name: "assessment_attempt_events");

            migrationBuilder.DropIndex(
                name: "IX_StudentAssessments_Status_DeadlineAt",
                table: "StudentAssessments");

            migrationBuilder.DropIndex(
                name: "IX_StudentAssessments_StudentId_AssessmentId_ActiveMarker",
                table: "StudentAssessments");

            migrationBuilder.DropIndex(
                name: "IX_StudentAssessmentAnswers_StudentAssessmentId_QuestionId",
                table: "StudentAssessmentAnswers");

            migrationBuilder.DropColumn(
                name: "ActiveMarker",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "AttemptNo",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "DeadlineAt",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "ReviewStatus",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "ShuffleSeed",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "SubmittedBy",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "SuspiciousEvents",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "TotalEvents",
                table: "StudentAssessments");

            migrationBuilder.DropColumn(
                name: "SavedAt",
                table: "StudentAssessmentAnswers");

            migrationBuilder.DropColumn(
                name: "AutoSubmitAfterViolations",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "MaxAttempts",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "ShuffleOptions",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "ShuffleQuestions",
                table: "Assessments");

            migrationBuilder.DropColumn(
                name: "SuspiciousThreshold",
                table: "Assessments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "StudentAssessments",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(255)")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

        }
    }
}
