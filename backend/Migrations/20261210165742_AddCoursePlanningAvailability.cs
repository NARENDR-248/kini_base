using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddCoursePlanningAvailability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PlannedClassCount",
                table: "CourseModules",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MentorAvailabilityExceptions",
                columns: table => new
                {
                    MentorAvailabilityExceptionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    MentorId = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StartDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "time(6)", nullable: true),
                    EndTime = table.Column<TimeSpan>(type: "time(6)", nullable: true),
                    Reason = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorAvailabilityExceptions", x => x.MentorAvailabilityExceptionId);
                    table.ForeignKey(
                        name: "FK_MentorAvailabilityExceptions_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalTable: "Mentors",
                        principalColumn: "MentorId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "MentorAvailabilitySlots",
                columns: table => new
                {
                    MentorAvailabilitySlotId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    MentorId = table.Column<int>(type: "int", nullable: false),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "time(6)", nullable: false),
                    EndTime = table.Column<TimeSpan>(type: "time(6)", nullable: false),
                    Kind = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MentorAvailabilitySlots", x => x.MentorAvailabilitySlotId);
                    table.ForeignKey(
                        name: "FK_MentorAvailabilitySlots_Mentors_MentorId",
                        column: x => x.MentorId,
                        principalTable: "Mentors",
                        principalColumn: "MentorId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAvailabilityExceptions_MentorId",
                table: "MentorAvailabilityExceptions",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAvailabilityExceptions_OrganizationId_MentorId_StartDa~",
                table: "MentorAvailabilityExceptions",
                columns: new[] { "OrganizationId", "MentorId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_MentorAvailabilitySlots_MentorId",
                table: "MentorAvailabilitySlots",
                column: "MentorId");

            migrationBuilder.CreateIndex(
                name: "IX_MentorAvailabilitySlots_OrganizationId_MentorId_DayOfWeek",
                table: "MentorAvailabilitySlots",
                columns: new[] { "OrganizationId", "MentorId", "DayOfWeek" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MentorAvailabilityExceptions");

            migrationBuilder.DropTable(
                name: "MentorAvailabilitySlots");

            migrationBuilder.DropColumn(
                name: "PlannedClassCount",
                table: "CourseModules");
        }
    }
}
