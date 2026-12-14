using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddHrmsAttendancePolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AttendancePolicies",
                columns: table => new
                {
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    MissedCheckoutGraceMinutes = table.Column<int>(type: "int", nullable: false),
                    LatesPerHalfDay = table.Column<int>(type: "int", nullable: true),
                    IncompleteIsPayable = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    HolidayPaid = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    WeeklyOffPaid = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SandwichRule = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    RequireApprovedDevice = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    SingleStaffSession = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CheckInIpAllowListJson = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendancePolicies", x => x.OrganizationId);
                })
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendancePolicies");
        }
    }
}
