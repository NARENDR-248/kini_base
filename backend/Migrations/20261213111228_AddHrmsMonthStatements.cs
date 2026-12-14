using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddHrmsMonthStatements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendanceMonthEvents",
                columns: table => new
                {
                    AttendanceMonthEventId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Event = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ActorUserId = table.Column<int>(type: "int", nullable: true),
                    ActorRole = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ActorName = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DetailsJson = table.Column<string>(type: "text", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SnapshotVersion = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceMonthEvents", x => x.AttendanceMonthEventId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "AttendanceMonthStatements",
                columns: table => new
                {
                    AttendanceMonthStatementId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    ActiveKey = table.Column<bool>(type: "tinyint(1)", nullable: true),
                    AttendanceMode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ScheduledDays = table.Column<int>(type: "int", nullable: false),
                    PresentDays = table.Column<int>(type: "int", nullable: false),
                    LateDays = table.Column<int>(type: "int", nullable: false),
                    HalfDays = table.Column<int>(type: "int", nullable: false),
                    AbsentDays = table.Column<int>(type: "int", nullable: false),
                    IncompleteDays = table.Column<int>(type: "int", nullable: false),
                    PaidLeaveDays = table.Column<int>(type: "int", nullable: false),
                    UnpaidLeaveDays = table.Column<int>(type: "int", nullable: false),
                    HolidayDays = table.Column<int>(type: "int", nullable: false),
                    WeeklyOffDays = table.Column<int>(type: "int", nullable: false),
                    NotEmployedDays = table.Column<int>(type: "int", nullable: false),
                    NoClassDays = table.Column<int>(type: "int", nullable: false),
                    WorkedOnOffDays = table.Column<int>(type: "int", nullable: false),
                    EarlyLeaveDays = table.Column<int>(type: "int", nullable: false),
                    OverrideDays = table.Column<int>(type: "int", nullable: false),
                    ScheduledMinutes = table.Column<int>(type: "int", nullable: false),
                    WorkedMinutes = table.Column<int>(type: "int", nullable: false),
                    LateMinutes = table.Column<int>(type: "int", nullable: false),
                    EarlyMinutes = table.Column<int>(type: "int", nullable: false),
                    ScheduledClasses = table.Column<int>(type: "int", nullable: false),
                    HeldClasses = table.Column<int>(type: "int", nullable: false),
                    MissedClasses = table.Column<int>(type: "int", nullable: false),
                    VerifiedClasses = table.Column<int>(type: "int", nullable: false),
                    ScheduledTeachingMinutes = table.Column<int>(type: "int", nullable: false),
                    CreditedTeachingMinutes = table.Column<int>(type: "int", nullable: false),
                    BasePayableDays = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    LateDeductionDays = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    SandwichDeductionDays = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    PayableDays = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    RuleVersion = table.Column<int>(type: "int", nullable: false),
                    PolicyJson = table.Column<string>(type: "text", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StatementJson = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DayHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LockedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    LockedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    SupersededAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    SupersededBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceMonthStatements", x => x.AttendanceMonthStatementId);
                    table.ForeignKey(
                        name: "FK_AttendanceMonthStatements_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "EmployeeId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceMonthEvents_OrganizationId_Year_Month_AtUtc",
                table: "AttendanceMonthEvents",
                columns: new[] { "OrganizationId", "Year", "Month", "AtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceMonthStatements_EmployeeId",
                table: "AttendanceMonthStatements",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceMonthStatements_OrganizationId_EmployeeId_Year_Mo~1",
                table: "AttendanceMonthStatements",
                columns: new[] { "OrganizationId", "EmployeeId", "Year", "Month", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceMonthStatements_OrganizationId_EmployeeId_Year_Mon~",
                table: "AttendanceMonthStatements",
                columns: new[] { "OrganizationId", "EmployeeId", "Year", "Month", "ActiveKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceMonthStatements_OrganizationId_Year_Month",
                table: "AttendanceMonthStatements",
                columns: new[] { "OrganizationId", "Year", "Month" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceMonthEvents");

            migrationBuilder.DropTable(
                name: "AttendanceMonthStatements");
        }
    }
}
