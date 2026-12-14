using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddWebsiteEnquiryWork : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AssignedAt",
                table: "get_in_touches",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AssignedBy",
                table: "get_in_touches",
                type: "varchar(60)",
                maxLength: 60,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "AssignedEmployeeId",
                table: "get_in_touches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NextFollowUpAt",
                table: "get_in_touches",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "website_enquiry_activities",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EnquiryId = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    FromValue = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ToValue = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Actor = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ActorName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_website_enquiry_activities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_website_enquiry_activities_get_in_touches_EnquiryId",
                        column: x => x.EnquiryId,
                        principalTable: "get_in_touches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "website_enquiry_follow_ups",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EnquiryId = table.Column<int>(type: "int", nullable: false),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    DueAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Note = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Outcome = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    CreatedBy = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedByName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ClosedBy = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ClosedByName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_website_enquiry_follow_ups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_website_enquiry_follow_ups_get_in_touches_EnquiryId",
                        column: x => x.EnquiryId,
                        principalTable: "get_in_touches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_AssignedEmployeeId",
                table: "get_in_touches",
                column: "AssignedEmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_OrganizationId_AssignedEmployeeId_CreatedDate",
                table: "get_in_touches",
                columns: new[] { "OrganizationId", "AssignedEmployeeId", "CreatedDate" });

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_OrganizationId_NextFollowUpAt",
                table: "get_in_touches",
                columns: new[] { "OrganizationId", "NextFollowUpAt" });

            migrationBuilder.CreateIndex(
                name: "IX_website_enquiry_activities_EnquiryId_CreatedAt",
                table: "website_enquiry_activities",
                columns: new[] { "EnquiryId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_website_enquiry_follow_ups_EnquiryId_Status_DueAt",
                table: "website_enquiry_follow_ups",
                columns: new[] { "EnquiryId", "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_website_enquiry_follow_ups_OrganizationId_Status_DueAt",
                table: "website_enquiry_follow_ups",
                columns: new[] { "OrganizationId", "Status", "DueAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_get_in_touches_Employees_AssignedEmployeeId",
                table: "get_in_touches",
                column: "AssignedEmployeeId",
                principalTable: "Employees",
                principalColumn: "EmployeeId",
                onDelete: ReferentialAction.SetNull);

            // Phase 7D (added by hand, same pattern as Payment Verification): the "Website Enquiries" permission module.
            // Organization-role accounts get view/edit by default (they already manage enquiries); employees get
            // nothing until the institute grants it. Organization Admins pass every permission check anyway.
            migrationBuilder.Sql(
                @"INSERT INTO `Permissions` (`Module`, `IsActive`) SELECT 'Website Enquiries', 1 FROM DUAL WHERE NOT EXISTS (SELECT 1 FROM `Permissions` WHERE `Module` = 'Website Enquiries')");
            migrationBuilder.Sql(
                @"INSERT INTO `RolePermissions` (`Role`, `OrganizationId`, `PermissionId`, `CanView`, `CanAdd`, `CanEdit`, `CanDelete`, `CanAccess`) SELECT 'Organization', NULL, p.`PermissionId`, 1, 0, 1, 0, 1 FROM `Permissions` p WHERE p.`Module` = 'Website Enquiries' AND NOT EXISTS (SELECT 1 FROM `RolePermissions` rp WHERE rp.`Role` = 'Organization' AND rp.`OrganizationId` IS NULL AND rp.`PermissionId` = p.`PermissionId`)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Removes the module; role/employee grants for it go with it (ON DELETE CASCADE).
            migrationBuilder.Sql(@"DELETE FROM `Permissions` WHERE `Module` = 'Website Enquiries'");

            migrationBuilder.DropForeignKey(
                name: "FK_get_in_touches_Employees_AssignedEmployeeId",
                table: "get_in_touches");

            migrationBuilder.DropTable(
                name: "website_enquiry_activities");

            migrationBuilder.DropTable(
                name: "website_enquiry_follow_ups");

            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_AssignedEmployeeId",
                table: "get_in_touches");

            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_OrganizationId_AssignedEmployeeId_CreatedDate",
                table: "get_in_touches");

            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_OrganizationId_NextFollowUpAt",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "AssignedAt",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "AssignedBy",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "AssignedEmployeeId",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "NextFollowUpAt",
                table: "get_in_touches");
        }
    }
}
