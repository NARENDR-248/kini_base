using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TalentSphereAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddInstituteWebsites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Organizations",
                type: "varchar(30)",
                maxLength: 30,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrganizationSlugRedirects",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OldSlug = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationSlugRedirects", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationSlugRedirects_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "OrganizationWebsites",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    TemplateCode = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DraftJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublishedJson = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PublishedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublishedBy = table.Column<int>(type: "int", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationWebsites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrganizationWebsites_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "OrganizationId",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_Slug",
                table: "Organizations",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationSlugRedirects_OldSlug",
                table: "OrganizationSlugRedirects",
                column: "OldSlug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationSlugRedirects_OrganizationId",
                table: "OrganizationSlugRedirects",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationWebsites_OrganizationId",
                table: "OrganizationWebsites",
                column: "OrganizationId",
                unique: true);

            // ---- Phase 6B seed: website features. Super Admin can change every tick later in Features -> Plan features. ----
            migrationBuilder.Sql(@"INSERT INTO `PlatformFeatures` (`Code`, `Name`, `Category`, `Description`, `IsCore`, `IsActive`, `SortOrder`, `CreatedAt`, `UpdatedAt`) VALUES
('website.template.modern-academy', 'Website template: Modern Academy', 'Website', 'The default public website design.', 0, 1, 46, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('website.template.professional-institute', 'Website template: Professional Institute', 'Website', NULL, 0, 1, 47, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('website.template.tech-academy', 'Website template: Tech Academy', 'Website', NULL, 0, 1, 48, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('website.template.premium-education', 'Website template: Premium Education', 'Website', NULL, 0, 1, 49, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('website.customization.advanced', 'Website: advanced customization', 'Website', 'Colours, banners and section order.', 0, 1, 50, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6)),
('website.customization.full', 'Website: full customization', 'Website', 'Everything in advanced, plus custom sections and SEO fields.', 0, 1, 51, UTC_TIMESTAMP(6), UTC_TIMESTAMP(6));");
            migrationBuilder.Sql(@"INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('website.template.modern-academy') WHERE pl.`Code` = 'BASIC';");
            migrationBuilder.Sql(@"INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('website.template.modern-academy', 'website.template.professional-institute', 'website.template.tech-academy', 'website.customization.advanced') WHERE pl.`Code` = 'PROFESSIONAL';");
            migrationBuilder.Sql(@"INSERT INTO `PlanFeatures` (`PlanId`, `FeatureId`, `CreatedAt`) SELECT pl.`PlanId`, f.`FeatureId`, UTC_TIMESTAMP(6) FROM `SubscriptionPlans` pl JOIN `PlatformFeatures` f ON f.`Code` IN ('website.template.modern-academy', 'website.template.professional-institute', 'website.template.tech-academy', 'website.template.premium-education', 'website.customization.advanced', 'website.customization.full') WHERE pl.`Code` = 'ENTERPRISE';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Remove only what Up seeded (website features, their plan ticks and any per-institute overrides of them).
            migrationBuilder.Sql(@"DELETE pf FROM `PlanFeatures` pf JOIN `PlatformFeatures` f ON f.`FeatureId` = pf.`FeatureId` WHERE f.`Code` LIKE 'website.%';");
            migrationBuilder.Sql(@"DELETE o FROM `OrganizationFeatureOverrides` o JOIN `PlatformFeatures` f ON f.`FeatureId` = o.`FeatureId` WHERE f.`Code` LIKE 'website.%';");
            migrationBuilder.Sql(@"DELETE FROM `PlatformFeatures` WHERE `Code` LIKE 'website.%';");
            migrationBuilder.DropTable(
                name: "OrganizationSlugRedirects");

            migrationBuilder.DropTable(
                name: "OrganizationWebsites");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_Slug",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Organizations");
        }
    }
}
