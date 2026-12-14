using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Phase 7H: enquiry analytics.</summary>
    public class EnquiryAnalyticsTests
    {
        private sealed class Clock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
        }

        private static readonly DateTime Now = new(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);
        private static readonly EnquiryActor Admin = new(3, "OrganizationAdmin:3", "A", true, null);

        private static DbContextOptions<ApplicationDbContext> Seed()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            using var db = new ApplicationDbContext(options);
            db.Employees.Add(new Employee { EmployeeId = 7, OrganizationId = 3, FirstName = "Asha", LastName = "K", Email = "asha@kini-test.test" });
            GetInTouch E(int id, int org, string status, int daysAgo, int? emp = null, bool converted = false, DateTime? due = null) => new()
            {
                Id = id, OrganizationId = org, Name = "n", Email = $"e{id}@kini-test.test", Subject = "s", Message = "m",
                Status = status, CreatedDate = Now.AddDays(-daysAgo), AssignedEmployeeId = emp,
                ConvertedAt = converted ? Now.AddDays(-1) : null, NextFollowUpAt = due,
            };
            db.GetInTouches.AddRange(
                E(1, 3, EnquiryStatuses.New, 2),
                E(2, 3, EnquiryStatuses.InProgress, 5, emp: 7, due: Now.AddHours(-1)),
                E(3, 3, EnquiryStatuses.Resolved, 10, emp: 7, converted: true),
                E(4, 3, EnquiryStatuses.Resolved, 60),
                E(5, 4, EnquiryStatuses.New, 1));                       // other institute
            db.SaveChanges();
            return options;
        }

        private static EnquiryAnalyticsDto Run(DbContextOptions<ApplicationDbContext> o, EnquiryActor actor, string? range)
        {
            using var db = new ApplicationDbContext(o);
            return new WebsiteEnquiryWorkService(db, new Clock()).AnalyticsAsync(actor, range).GetAwaiter().GetResult();
        }

        [Fact]
        public void Totals_statuses_and_conversion_rate_for_the_institute_only()
        {
            var a = Run(Seed(), Admin, null);
            Assert.Equal(("all", 4, 1, 1, 2, 1), (a.Range, a.Total, a.New, a.InProgress, a.Resolved, a.Converted));
            Assert.Equal(25.0m, a.ConversionRate);
            Assert.Equal(2, a.Unassigned);
            Assert.Equal(1, a.OverdueFollowUps);
            var asha = Assert.Single(a.ByAssignee!, s => s.EmployeeId == 7);
            Assert.Equal(("Asha K", 2, 1, 1, 50.0m), (asha.Name, asha.Assigned, asha.Converted, asha.Resolved, asha.ConversionRate));
            Assert.Equal("Unassigned", a.ByAssignee!.Last().Name);
        }

        [Fact]
        public void Range_limits_to_enquiries_received_in_it()
        {
            var a = Run(Seed(), Admin, "30d");
            Assert.Equal((3, 1, 33.3m), (a.Total, a.Resolved, a.ConversionRate));
            Assert.Equal("all", Run(Seed(), Admin, "bogus").Range);
        }

        [Fact]
        public void Employee_sees_only_assigned_enquiries_and_no_breakdown()
        {
            var a = Run(Seed(), new EnquiryActor(3, "User:9", "Asha", false, 7), "all");
            Assert.Equal((2, 1, 50.0m), (a.Total, a.Converted, a.ConversionRate));
            Assert.Null(a.ByAssignee);
        }

        [Fact]
        public void No_enquiries_gives_no_rate()
        {
            var a = Run(Seed(), new EnquiryActor(9, "OrganizationAdmin:9", "Z", true, null), "all");
            Assert.Equal(0, a.Total);
            Assert.Null(a.ConversionRate);
            Assert.Empty(a.ByAssignee!);
        }
    }
}
