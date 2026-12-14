using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Per-institute portal branding: the organization always comes from the token (tenant context).</summary>
    public class OrganizationBrandingTests
    {
        private static ITenantContext Tenant(int org)
        {
            var tenant = new Mock<ITenantContext>();
            tenant.SetupGet(t => t.OrganizationId).Returns(org);
            return tenant.Object;
        }

        private static OrganizationBrandingService Service(TestHarness h, int org) => new(h.FreshContext(), Tenant(org));

        private static OrganizationBrandingInput Valid(string primary = "#1f96b5") => new()
        {
            PrimaryColor = primary, SecondaryColor = "#123456", AccentColor = " ", BackgroundColor = "#ffffff", Tagline = "  Learn by doing  ",
        };

        [Fact]
        public async Task Unconfigured_organization_gets_its_own_name_and_logo_and_the_default_theme()
        {
            using var h = new TestHarness();
            h.Db.Organizations.Single(o => o.OrganizationId == 1).LogoUrl = "/uploads/organization-logos/1_kini.jpg";
            h.Db.SaveChanges();

            var dto = await Service(h, 1).GetAsync();
            Assert.Equal(1, dto.OrganizationId);
            Assert.Equal("KINI", dto.OrganizationName);
            Assert.Equal("/uploads/organization-logos/1_kini.jpg", dto.LogoUrl);
            Assert.False(dto.Configured);
            Assert.Null(dto.PrimaryColor);
            Assert.True(dto.ApplyToPortals);
        }

        [Fact]
        public async Task Save_stores_normalised_colours_for_the_token_organization_only()
        {
            using var h = new TestHarness();
            var saved = await Service(h, 1).SaveAsync(Valid(), userId: 42);

            Assert.True(saved.Configured);
            Assert.Equal("#1F96B5", saved.PrimaryColor);
            Assert.Null(saved.AccentColor);
            Assert.Equal("#FFFFFF", saved.BackgroundColor);
            Assert.Equal("Learn by doing", saved.Tagline);

            var row = await h.FreshContext().OrganizationBrandings.SingleAsync();
            Assert.Equal(1, row.OrganizationId);
            Assert.Equal(42, row.UpdatedBy);

            // The other institute still has no branding and never sees KINI's.
            var other = await Service(h, 2).GetAsync();
            Assert.Equal(2, other.OrganizationId);
            Assert.Equal("Other", other.OrganizationName);
            Assert.False(other.Configured);
            Assert.Null(other.PrimaryColor);
        }

        [Fact]
        public async Task Each_organization_keeps_its_own_branding_and_saving_again_updates_in_place()
        {
            using var h = new TestHarness();
            await Service(h, 1).SaveAsync(Valid("#F39924"), 1);
            await Service(h, 2).SaveAsync(Valid("#22C55E"), 2);
            await Service(h, 1).SaveAsync(Valid("#0F55F7"), 1);

            Assert.Equal(2, await h.FreshContext().OrganizationBrandings.CountAsync());
            Assert.Equal("#0F55F7", (await Service(h, 1).GetAsync()).PrimaryColor);
            Assert.Equal("#22C55E", (await Service(h, 2).GetAsync()).PrimaryColor);
        }

        [Theory]
        [InlineData(null, "#123456", "primaryColor")]
        [InlineData("#12345", "#123456", "primaryColor")]
        [InlineData("#1F96B5", "blue", "secondaryColor")]
        [InlineData("#1F96B5", "", "secondaryColor")]
        public async Task Invalid_or_missing_required_colours_are_refused_with_field_errors(string? primary, string secondary, string field)
        {
            using var h = new TestHarness();
            var ex = await Assert.ThrowsAsync<OrganizationBrandingException>(() =>
                Service(h, 1).SaveAsync(new OrganizationBrandingInput { PrimaryColor = primary, SecondaryColor = secondary }, 1));
            Assert.Equal(400, ex.StatusCode);
            Assert.True(ex.Errors.ContainsKey(field));
            Assert.False(await h.FreshContext().OrganizationBrandings.AnyAsync());
        }

        [Fact]
        public async Task Optional_colours_and_tagline_are_validated()
        {
            using var h = new TestHarness();
            var input = Valid();
            input.AccentColor = "#GGGGGG";
            input.Tagline = new string('x', OrganizationBrandingService.TaglineMaxLength + 1);
            var ex = await Assert.ThrowsAsync<OrganizationBrandingException>(() => Service(h, 1).SaveAsync(input, 1));
            Assert.True(ex.Errors.ContainsKey("accentColor"));
            Assert.True(ex.Errors.ContainsKey("tagline"));
        }

        [Fact]
        public async Task Unknown_organization_in_the_token_is_not_found()
        {
            using var h = new TestHarness();
            var ex = await Assert.ThrowsAsync<OrganizationBrandingException>(() => Service(h, 999).GetAsync());
            Assert.Equal(404, ex.StatusCode);
            ex = await Assert.ThrowsAsync<OrganizationBrandingException>(() => Service(h, 999).SaveAsync(Valid(), 1));
            Assert.Equal(404, ex.StatusCode);
        }

        [Fact]
        public async Task Reset_removes_only_this_organizations_colours_and_keeps_the_logo()
        {
            using var h = new TestHarness();
            h.Db.Organizations.Single(o => o.OrganizationId == 1).LogoUrl = "/uploads/organization-logos/1_kini.jpg";
            h.Db.SaveChanges();
            await Service(h, 1).SaveAsync(Valid(), 1);
            await Service(h, 2).SaveAsync(Valid(), 2);

            Assert.True(await Service(h, 1).ResetAsync());
            Assert.False(await Service(h, 1).ResetAsync());

            var kini = await Service(h, 1).GetAsync();
            Assert.False(kini.Configured);
            Assert.Equal("/uploads/organization-logos/1_kini.jpg", kini.LogoUrl);
            Assert.True((await Service(h, 2).GetAsync()).Configured);
        }

        [Fact]
        public void Controller_reads_for_any_signed_in_user_and_writes_only_for_the_organization_admin()
        {
            var type = typeof(OrganizationBrandingController);
            Assert.Equal("api/v1/organization/branding", type.GetCustomAttribute<RouteAttribute>()!.Template);

            AuthorizeAttribute Auth(string method) => type.GetMethod(method)!.GetCustomAttribute<AuthorizeAttribute>()!;
            Assert.Null(Auth(nameof(OrganizationBrandingController.Get)).Roles);
            Assert.Equal("OrganizationAdmin,Organization", Auth(nameof(OrganizationBrandingController.Save)).Roles);
            Assert.Equal("OrganizationAdmin,Organization", Auth(nameof(OrganizationBrandingController.Reset)).Roles);

            // No action accepts an organization id: it can only come from the token.
            foreach (var method in new[] { "Get", "Save", "Reset" })
                Assert.DoesNotContain(type.GetMethod(method)!.GetParameters(), p => p.Name!.Contains("organization", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(typeof(OrganizationBrandingInput).GetProperties(), p => p.Name.Contains("Organization", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task Controller_returns_validation_errors_as_400_not_a_generic_success()
        {
            using var h = new TestHarness();
            var controller = new OrganizationBrandingController(Service(h, 1))
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                    {
                        User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                            new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, "42") }, "test")),
                    },
                },
            };
            var result = await controller.Save(new OrganizationBrandingInput { PrimaryColor = "red", SecondaryColor = "#123456" }, CancellationToken.None);
            var obj = Assert.IsType<ObjectResult>(result);
            Assert.Equal(400, obj.StatusCode);
        }
    }
}
