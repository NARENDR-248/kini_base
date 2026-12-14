using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Super Admin Phase 3: organization profile fields, edit, archive and restore,
    /// list filters, details tabs that stay inside one organization, and a CSV
    /// export that can't run spreadsheet formulas.
    /// Seeded by TestHarness: organization 1 "KINI" and 2 "Other".
    /// </summary>
    public class SuperAdminPhase3Tests
    {
        private const int SuperAdminId = 7;

        private static OrganizationLifecycleService Service(TestHarness h)
        {
            var services = new ServiceCollection();
            services.AddScoped(_ => h.FreshContext());
            var guard = new OrganizationAccessGuard(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
                new MemoryCache(new MemoryCacheOptions()));
            var email = new Mock<IEmailService>();
            email.Setup(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).Returns(Task.CompletedTask);
            var db = h.FreshContext();
            return new OrganizationLifecycleService(db, email.Object, new PlatformAuditLogger(db, new HttpContextAccessor()), guard,
                Microsoft.Extensions.Options.Options.Create(new PublicEnrollmentOptions { FrontendBaseUrl = "https://app.test" }),
                NullLogger<OrganizationLifecycleService>.Instance);
        }

        private static OrganizationUpdateDto Profile(string email = "owner@java.test", string? code = null) => new()
        {
            OrganizationName = "Java Masters Academy",
            OwnerName = "Asha Rao",
            Email = email,
            Phone = "9876543210",
            AlternatePhone = "040 1234 5678",
            City = "Hyderabad",
            State = "Telangana",
            PinCode = "500 081",
            OrganizationType = "Training Institute",
            Description = "Java and Spring courses",
            OrganizationCode = code,
            TimeZone = "Asia/Kolkata",
            Currency = "inr",
        };

        private static async Task<OrganizationLifecycleException> Fails(Func<Task> action) =>
            await Assert.ThrowsAsync<OrganizationLifecycleException>(action);

        [Fact]
        public async Task Create_stores_profile_fields_and_issues_a_unique_code()
        {
            using var h = new TestHarness();
            var created = await Service(h).CreateAsync(Profile(), SuperAdminId);

            var saved = await h.FreshContext().Organizations.AsNoTracking().SingleAsync(o => o.OrganizationId == created.OrganizationId);
            Assert.Equal($"ORG-{saved.OrganizationId:D4}", saved.OrganizationCode);
            Assert.Equal("04012345678", saved.AlternatePhone);
            Assert.Equal("500081", saved.PinCode);
            Assert.Equal("INR", saved.Currency);
            Assert.Equal("Training Institute", saved.OrganizationType);
            Assert.Equal(OrganizationStatus.Active, saved.Status);

            // A code another organization already uses is refused.
            var e = await Fails(() => Service(h).CreateAsync(Profile("second@java.test", saved.OrganizationCode), SuperAdminId));
            Assert.Equal(409, e.StatusCode);
            Assert.Equal("CODE_IN_USE", e.Code);

            // Optional "Pending approval" start: no activation link yet.
            var pending = await Service(h).CreateAsync(new OrganizationUpdateDto
            {
                OrganizationName = "Later Academy", OwnerName = "Ravi K", Email = "later@test.test", Phone = "9876543211", InitialStatus = "PendingApproval"
            }, SuperAdminId);
            Assert.Equal("PendingApproval", pending.Status);
        }

        [Fact]
        public async Task Public_registration_cannot_choose_an_organization_code()
        {
            using var h = new TestHarness();
            var applied = await Service(h).ApplyAsync(Profile(code: "KINI"));
            Assert.Equal($"ORG-{applied.OrganizationId:D4}", (await h.FreshContext().Organizations.FindAsync(applied.OrganizationId))!.OrganizationCode);
        }

        [Fact]
        public async Task Validation_rejects_bad_time_zone_currency_code_and_website()
        {
            using var h = new TestHarness();
            var dto = Profile();
            dto.TimeZone = "Mars/Olympus";
            dto.Currency = "RUPEES";
            dto.OrganizationCode = "bad code!";
            dto.Website = "javascript:alert(1)";
            var e = await Fails(() => Service(h).CreateAsync(dto, SuperAdminId));
            Assert.Equal(400, e.StatusCode);
            Assert.Contains("timeZone", e.Errors!.Keys);
            Assert.Contains("currency", e.Errors.Keys);
            Assert.Contains("organizationCode", e.Errors.Keys);
            Assert.Contains("website", e.Errors.Keys);
        }

        [Fact]
        public async Task Edit_saves_changes_and_audits_field_names_but_not_values()
        {
            using var h = new TestHarness();
            var dto = Profile("org@test");
            dto.OrganizationName = "KINI Renamed";
            dto.City = "Vizag";
            var updated = await Service(h).UpdateAsync(1, dto, SuperAdminId);

            Assert.Equal("KINI Renamed", updated.OrganizationName);
            var log = await h.FreshContext().PlatformAuditLogs.AsNoTracking().SingleAsync(l => l.Action == "Organization.Updated");
            Assert.Equal("1", log.TargetId);
            Assert.Contains("city", log.Details);
            Assert.DoesNotContain("Vizag", log.Details);
            Assert.DoesNotContain("9876543210", log.Details);

            // Email of another organization is refused.
            Assert.Equal("EMAIL_IN_USE", (await Fails(() => Service(h).UpdateAsync(1, Profile("o2@test"), SuperAdminId))).Code);
        }

        [Fact]
        public async Task Archive_hides_the_organization_blocks_edits_and_restore_brings_it_back()
        {
            using var h = new TestHarness();
            await Service(h).ArchiveAsync(2, "Institute closed down", SuperAdminId);

            var archived = await h.FreshContext().Organizations.AsNoTracking().SingleAsync(o => o.OrganizationId == 2);
            Assert.Equal(OrganizationStatus.Archived, archived.Status);
            Assert.NotNull(archived.ArchivedAt);
            Assert.Equal(1, await h.FreshContext().Courses.CountAsync(c => c.OrganizationId == 2));   // data kept

            var list = await Service(h).ListAsync(new OrganizationListQuery());
            Assert.DoesNotContain(list.Data, o => o.OrganizationId == 2);
            Assert.Equal(1, list.StatusCounts["Archived"]);
            Assert.Single((await Service(h).ListAsync(new OrganizationListQuery { Status = "Archived" })).Data);

            Assert.Equal("ORGANIZATION_ARCHIVED", (await Fails(() => Service(h).UpdateAsync(2, Profile("o2@test"), SuperAdminId))).Code);
            Assert.Equal("INVALID_STATUS_TRANSITION", (await Fails(() => Service(h).ArchiveAsync(2, "Again please", SuperAdminId))).Code);

            var restored = await Service(h).ReactivateAsync(2, SuperAdminId);
            Assert.Equal("Active", restored.Status);
            Assert.Null(restored.ArchivedAt);
            Assert.True(await h.FreshContext().PlatformAuditLogs.AnyAsync(l => l.Action == "Organization.Restored" && l.TargetId == "2"));
        }

        [Fact]
        public async Task List_filters_by_city_and_type_and_sorts_by_name()
        {
            using var h = new TestHarness();
            await Service(h).CreateAsync(Profile(), SuperAdminId);   // Hyderabad, Training Institute

            var byCity = await Service(h).ListAsync(new OrganizationListQuery { City = "Hyderabad" });
            Assert.Equal("Java Masters Academy", Assert.Single(byCity.Data).OrganizationName);
            Assert.Single((await Service(h).ListAsync(new OrganizationListQuery { Type = "Training Institute" })).Data);

            var sorted = await Service(h).ListAsync(new OrganizationListQuery { SortBy = "name", SortDir = "desc" });
            Assert.Equal(new[] { "Other", "KINI", "Java Masters Academy" }, sorted.Data.Select(o => o.OrganizationName));

            Assert.Equal("INVALID_SORT", (await Fails(() => Service(h).ListAsync(new OrganizationListQuery { SortBy = "PasswordHash" }))).Code);
        }

        [Fact]
        public async Task Details_tabs_only_show_that_organizations_records_and_no_secrets()
        {
            using var h = new TestHarness();
            h.Db.Mentors.Add(new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 1, FirstName = "Mia", LastName = "M", Email = "mia@test", Phone = "1", PasswordHash = "hash-mentor", Status = true });
            h.Db.Students.AddRange(
                new Student { StudentId = 1, OrganizationId = 1, FirstName = "Anu", LastName = "A", Email = "anu@test", Phone = "1", CourseId = 10, BatchId = 100, Status = "Active", PasswordHash = "secret-hash-1" },
                new Student { StudentId = 2, OrganizationId = 2, FirstName = "Bob", LastName = "B", Email = "bob@test", Phone = "2", CourseId = 20, BatchId = 200, Status = "Active", PasswordHash = "secret-hash-2" });
            h.Db.SaveChanges();

            var students = await Service(h).GetTabAsync(1, "students", null, 1, 20);
            var json = JsonSerializer.Serialize(students.Data);
            Assert.Equal(1, students.TotalRecords);
            Assert.Contains("anu@test", json);
            Assert.DoesNotContain("bob@test", json);
            Assert.DoesNotContain("secret-hash", json);
            Assert.DoesNotContain("PasswordHash", json);

            var stats = await Service(h).GetStatisticsAsync(1);
            Assert.Equal(1, stats.Students);
            Assert.Equal(2, stats.Courses);
            Assert.Equal(1, stats.Mentors);

            Assert.Equal(1, (await Service(h).GetTabAsync(1, "batches", null, 1, 20)).TotalRecords);
            Assert.Equal(404, (await Fails(() => Service(h).GetTabAsync(1, "payments", null, 1, 20))).StatusCode);
            Assert.Equal(404, (await Fails(() => Service(h).GetStatisticsAsync(999))).StatusCode);
        }

        [Theory]
        [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
        [InlineData("+91 98765", "\"'+91 98765\"")]
        [InlineData("-1", "\"'-1\"")]
        [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
        [InlineData("Plain, name", "\"Plain, name\"")]
        [InlineData(null, "\"\"")]
        public void Csv_cells_are_quoted_and_formulas_neutralised(string? value, string expected) =>
            Assert.Equal(expected, OrganizationLifecycleService.Csv(value));

        [Fact]
        public async Task Export_writes_the_filtered_rows_and_is_audited()
        {
            using var h = new TestHarness();
            var dto = Profile();
            dto.OrganizationName = "=cmd|' /C calc'!A0";
            await Service(h).CreateAsync(dto, SuperAdminId);

            var (fileName, content, rows) = await Service(h).ExportCsvAsync(new OrganizationListQuery { City = "Hyderabad" }, SuperAdminId);
            var text = Encoding.UTF8.GetString(content);
            Assert.EndsWith(".csv", fileName);
            Assert.Equal(1, rows);
            Assert.StartsWith("\"Code\",\"Organization\"", text.TrimStart('﻿'));
            Assert.Contains("\"'=cmd|' /C calc'!A0\"", text);
            Assert.DoesNotContain("KINI", text);

            var log = await h.FreshContext().PlatformAuditLogs.AsNoTracking().SingleAsync(l => l.Action == "Organization.Exported");
            Assert.Contains("1 organizations exported", log.Details);
            Assert.Contains("city=Hyderabad", log.Details);
        }
    }
}
