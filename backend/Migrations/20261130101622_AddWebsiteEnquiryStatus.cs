using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddWebsiteEnquiryStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "MobileNumber",
                table: "get_in_touches",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(10)",
                oldMaxLength: 10)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "get_in_touches",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "New")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "StatusUpdatedAt",
                table: "get_in_touches",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "StatusUpdatedBy",
                table: "get_in_touches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_OrganizationId_Status_CreatedDate",
                table: "get_in_touches",
                columns: new[] { "OrganizationId", "Status", "CreatedDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_OrganizationId_Status_CreatedDate",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "StatusUpdatedAt",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "StatusUpdatedBy",
                table: "get_in_touches");

            migrationBuilder.AlterColumn<string>(
                name: "MobileNumber",
                table: "get_in_touches",
                type: "varchar(10)",
                maxLength: 10,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(20)",
                oldMaxLength: 20)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
