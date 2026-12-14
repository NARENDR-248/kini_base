using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddClassScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Classroom",
                table: "LiveClasses",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "DeliveryMode",
                table: "LiveClasses",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Online")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ScheduleVersion",
                table: "LiveClasses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SeriesId",
                table: "LiveClasses",
                type: "varchar(36)",
                maxLength: 36,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "LiveClassScheduleChanges",
                columns: table => new
                {
                    LiveClassScheduleChangeId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    LiveClassId = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    ChangeType = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FromDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    FromStartTime = table.Column<TimeSpan>(type: "time(6)", nullable: true),
                    FromEndTime = table.Column<TimeSpan>(type: "time(6)", nullable: true),
                    ToDate = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ToStartTime = table.Column<TimeSpan>(type: "time(6)", nullable: true),
                    ToEndTime = table.Column<TimeSpan>(type: "time(6)", nullable: true),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ChangedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ChangedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LiveClassScheduleChanges", x => x.LiveClassScheduleChangeId);
                    table.ForeignKey(
                        name: "FK_LiveClassScheduleChanges_LiveClasses_LiveClassId",
                        column: x => x.LiveClassId,
                        principalTable: "LiveClasses",
                        principalColumn: "LiveClassId",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_LiveClassScheduleChanges_LiveClassId",
                table: "LiveClassScheduleChanges",
                column: "LiveClassId");

            migrationBuilder.CreateIndex(
                name: "IX_LiveClassScheduleChanges_OrganizationId_ChangedAtUtc",
                table: "LiveClassScheduleChanges",
                columns: new[] { "OrganizationId", "ChangedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LiveClassScheduleChanges");

            migrationBuilder.DropColumn(
                name: "Classroom",
                table: "LiveClasses");

            migrationBuilder.DropColumn(
                name: "DeliveryMode",
                table: "LiveClasses");

            migrationBuilder.DropColumn(
                name: "ScheduleVersion",
                table: "LiveClasses");

            migrationBuilder.DropColumn(
                name: "SeriesId",
                table: "LiveClasses");
        }
    }
}
