using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddEnquiryConversion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ConversionCourseId",
                table: "get_in_touches",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ConversionStartedAt",
                table: "get_in_touches",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConversionStartedBy",
                table: "get_in_touches",
                type: "varchar(60)",
                maxLength: 60,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "ConvertedAt",
                table: "get_in_touches",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CourseEnrollmentId",
                table: "get_in_touches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_ConversionCourseId",
                table: "get_in_touches",
                column: "ConversionCourseId");

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_CourseEnrollmentId",
                table: "get_in_touches",
                column: "CourseEnrollmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_get_in_touches_OrganizationId_ConvertedAt",
                table: "get_in_touches",
                columns: new[] { "OrganizationId", "ConvertedAt" });

            migrationBuilder.AddForeignKey(
                name: "FK_get_in_touches_CourseEnrollments_CourseEnrollmentId",
                table: "get_in_touches",
                column: "CourseEnrollmentId",
                principalTable: "CourseEnrollments",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_get_in_touches_Courses_ConversionCourseId",
                table: "get_in_touches",
                column: "ConversionCourseId",
                principalTable: "Courses",
                principalColumn: "CourseId",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_get_in_touches_CourseEnrollments_CourseEnrollmentId",
                table: "get_in_touches");

            migrationBuilder.DropForeignKey(
                name: "FK_get_in_touches_Courses_ConversionCourseId",
                table: "get_in_touches");

            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_ConversionCourseId",
                table: "get_in_touches");

            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_CourseEnrollmentId",
                table: "get_in_touches");

            migrationBuilder.DropIndex(
                name: "IX_get_in_touches_OrganizationId_ConvertedAt",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "ConversionCourseId",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "ConversionStartedAt",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "ConversionStartedBy",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "ConvertedAt",
                table: "get_in_touches");

            migrationBuilder.DropColumn(
                name: "CourseEnrollmentId",
                table: "get_in_touches");
        }
    }
}
