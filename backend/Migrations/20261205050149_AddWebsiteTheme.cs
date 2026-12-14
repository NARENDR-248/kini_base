using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddWebsiteTheme : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ThemeDraftJson",
                table: "OrganizationWebsites",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ThemePublishedAt",
                table: "OrganizationWebsites",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ThemePublishedBy",
                table: "OrganizationWebsites",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ThemePublishedJson",
                table: "OrganizationWebsites",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ThemeUpdatedAt",
                table: "OrganizationWebsites",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ThemeDraftJson",
                table: "OrganizationWebsites");

            migrationBuilder.DropColumn(
                name: "ThemePublishedAt",
                table: "OrganizationWebsites");

            migrationBuilder.DropColumn(
                name: "ThemePublishedBy",
                table: "OrganizationWebsites");

            migrationBuilder.DropColumn(
                name: "ThemePublishedJson",
                table: "OrganizationWebsites");

            migrationBuilder.DropColumn(
                name: "ThemeUpdatedAt",
                table: "OrganizationWebsites");
        }
    }
}
