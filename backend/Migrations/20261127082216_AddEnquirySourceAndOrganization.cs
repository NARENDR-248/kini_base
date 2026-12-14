using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddEnquirySourceAndOrganization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OrganizationId",
                table: "get_in_touches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "get_in_touches",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_OrganizationId_Source_CreatedDate",
                table: "get_in_touches",
                columns: new[] { "OrganizationId", "Source", "CreatedDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_OrganizationId_Source_CreatedDate",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "OrganizationId",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "get_in_touches");
        }
    }
}
