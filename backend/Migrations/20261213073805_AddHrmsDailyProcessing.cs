using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddHrmsDailyProcessing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "DailyProcessingFrom",
                table: "AttendancePolicies",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OverrideAtUtc",
                table: "AttendanceDaySummaries",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DailyProcessingFrom",
                table: "AttendancePolicies");

            migrationBuilder.DropColumn(
                name: "OverrideAtUtc",
                table: "AttendanceDaySummaries");
        }
    }
}
