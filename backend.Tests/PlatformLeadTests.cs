using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TalentSphereAPI.Controllers;
using TalentSphereAPI.DTOs;
using TalentSphereAPI.Models;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Access;
using TalentSphereAPI.Services.Billing;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Phase 6A.2: demo and contact leads from /platform are Kini EduHub's (OrganizationId NULL, platform
    /// Source). The Super Admin list shows only those, never an institute's website enquiries or pre-M1 rows.
    /// </summary>
    public class PlatformLeadTests
    {
        private static PlatformLeadService Service(TestHarness h) => new(h.FreshContext(), NullLogger<PlatformLeadService>.Instance);

        private static PlatformEnquiryDto Demo() => new()
        {
            Kind = "demo", Name = "Asha Rao", Email = "asha@example.test", Mobile = "+91 98765 43210",
            InstituteName = "Rao Coaching Centre", City = "Mysuru", Students = 140, InstituteType = "coaching centre", Message = "Java and SQL batches.",
        };

        [Fact]
        public async Task Demo_request_is_stored_as_a_platform_lead_with_no_institute()
        {
            using var h = new TestHarness();
            Assert.True(await Service(h).CreateAsync(Demo()));

            var row = await h.FreshContext().GetInTouches.SingleAsync();
            Assert.Null(row.OrganizationId);
            Assert.Equal(EnquirySources.PlatformDemo, row.Source);
            Assert.Equal("9876543210", row.MobileNumber);
            Assert.Equal("Demo request: Rao Coaching Centre, Mysuru", row.Subject);
            Assert.Contains("Students: 140", row.Message);
            Assert.Contains("Type: Coaching centre", row.Message);
            Assert.Contains("Java and SQL batches.", row.Message);
        }

        [Fact]
        public async Task Spam_trap_stores_nothing()
        {
            using var h = new TestHarness();
            var dto = Demo();
            dto.Website = "http://spam.test";
            Assert.False(await Service(h).CreateAsync(dto));
            Assert.Equal(0, await h.FreshContext().GetInTouches.CountAsync());
        }

        [Fact]
        public async Task Invalid_fields_are_rejected_with_field_errors()
        {
            using var h = new TestHarness();
            var ex = await Assert.ThrowsAsync<BillingException>(() => Service(h).CreateAsync(new PlatformEnquiryDto
            {
                Kind = "contact", Name = "A", Email = "not-an-email", Mobile = "12345", Message = "",
            }));
            Assert.Equal(400, ex.StatusCode);
            Assert.Equal(new[] { "email", "message", "mobile", "name" }, ex.Errors!.Keys.OrderBy(k => k).ToArray());

            var kind = await Assert.ThrowsAsync<BillingException>(() => Service(h).CreateAsync(new PlatformEnquiryDto { Kind = "sales", Name = "Asha", Email = "a@b.test", Mobile = "9876543210" }));
            Assert.True(kind.Errors!.ContainsKey("kind"));

            var type = await Assert.ThrowsAsync<BillingException>(() => Service(h).CreateAsync(new PlatformEnquiryDto { Name = "Asha", Email = "a@b.test", Mobile = "9876543210", InstituteName = "Rao", InstituteType = "Casino" }));
            Assert.Equal(new[] { "instituteType" }, type.Errors!.Keys.ToArray());
            Assert.Equal(0, await h.FreshContext().GetInTouches.CountAsync());
        }

        [Fact]
        public async Task Leads_list_shows_only_platform_leads()
        {
            using var h = new TestHarness();
            var svc = Service(h);
            await svc.CreateAsync(Demo());
            await svc.CreateAsync(new PlatformEnquiryDto { Kind = "contact", Name = "Ravi", Email = "ravi@example.test", Mobile = "9123456780", Message = "Do you support GST invoices?" });
            var db = h.FreshContext();
            db.GetInTouches.Add(new GetInTouch { Name = "KINI visitor", Email = "v@example.test", MobileNumber = "9000000001", Subject = "Course", Message = "x", OrganizationId = 1, Source = EnquirySources.InstituteSite });
            db.GetInTouches.Add(new GetInTouch { Name = "Old row", Email = "o@example.test", MobileNumber = "9000000002", Subject = "Old", Message = "x" });
            await db.SaveChangesAsync();

            var all = await Service(h).ListAsync(null, null, 1, 20);
            Assert.Equal(2, all.TotalRecords);
            Assert.DoesNotContain(all.Data, l => l.Name is "KINI visitor" or "Old row");

            var demos = await Service(h).ListAsync(EnquirySources.PlatformDemo, null, 1, 20);
            Assert.Equal("Asha Rao", Assert.Single(demos.Data).Name);

            var search = await Service(h).ListAsync(null, "ravi@", 1, 20);
            Assert.Equal(EnquirySources.PlatformContact, Assert.Single(search.Data).Source);
        }

        [Fact]
        public async Task Main_site_contact_form_is_stored_as_the_site_institutes_enquiry()
        {
            using var h = new TestHarness();
            var controller = new GetInTouchController(new GetInTouchRepository(h.FreshContext()),
                Microsoft.Extensions.Options.Options.Create(new PublicSiteOptions { OrganizationId = 1 }));
            await controller.Create(new GetInTouchDto { Name = "Visitor", Email = "visitor@example.test", MobileNumber = "9000000003", Subject = "Batches", Message = "When is the next batch?" });

            var row = await h.FreshContext().GetInTouches.SingleAsync();
            Assert.Equal(1, row.OrganizationId);
            Assert.Equal(EnquirySources.InstituteSite, row.Source);
            Assert.Empty((await Service(h).ListAsync(null, null, 1, 20)).Data);   // not a Kini EduHub lead
        }

        [Theory]
        [InlineData(nameof(GetInTouchController.GetAll))]
        [InlineData(nameof(GetInTouchController.GetById))]
        public void Reading_contact_submissions_needs_super_admin_with_organizations_view(string action)
        {
            var method = typeof(GetInTouchController).GetMethod(action)!;
            var authorize = method.GetCustomAttribute<AuthorizeAttribute>();
            Assert.Equal(JwtService.SuperAdminRole, authorize?.Roles);
            Assert.NotNull(method.GetCustomAttribute<PlatformPermissionAttribute>());
        }

        [Fact]
        public void Leads_list_needs_super_admin()
        {
            var authorize = typeof(SuperAdminLeadsController).GetCustomAttribute<AuthorizeAttribute>();
            Assert.Equal(JwtService.SuperAdminRole, authorize?.Roles);
            Assert.NotNull(typeof(SuperAdminLeadsController).GetMethod(nameof(SuperAdminLeadsController.List))!.GetCustomAttribute<PlatformPermissionAttribute>());
        }
    }
}
