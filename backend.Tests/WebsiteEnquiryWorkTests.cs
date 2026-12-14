using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Websites;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>Phase 7D: website enquiry assignment, follow-ups and history.</summary>
    public class WebsiteEnquiryWorkTests
    {
        private sealed class Clock : TimeProvider
        {
            public DateTimeOffset Now { get; set; } = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private sealed class Env
        {
            private readonly DbContextOptions<ApplicationDbContext> _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
            public readonly Clock Clock = new();
            public static readonly EnquiryActor AdminA = new(3, "OrganizationAdmin:3", "Institute A (admin)", true, null);
            public static readonly EnquiryActor AdminB = new(4, "OrganizationAdmin:4", "Institute B (admin)", true, null);
            public static EnquiryActor Staff(int employeeId, int org = 3) => new(org, $"User:{100 + employeeId}", $"Staff {employeeId}", false, employeeId);
            public const int Enq1 = 1, Enq2 = 2, EnqB = 3;

            public Env()
            {
                using var db = Db();
                db.Employees.AddRange(
                    new Employee { EmployeeId = 1, OrganizationId = 3, FirstName = "Asha", LastName = "Rao", Email = "asha@kini-test.test", Status = "Active", UserId = 101, Role = "HR" },
                    new Employee { EmployeeId = 2, OrganizationId = 3, FirstName = "Ravi", LastName = "K", Email = "ravi@kini-test.test", Status = "Active", UserId = 102, Role = "Mentor" },
                    new Employee { EmployeeId = 3, OrganizationId = 3, FirstName = "Old", LastName = "Staff", Email = "old@kini-test.test", Status = "Inactive", UserId = 103 },
                    new Employee { EmployeeId = 4, OrganizationId = 3, FirstName = "No", LastName = "Login", Email = "nologin@kini-test.test", Status = "Active", UserId = null },
                    new Employee { EmployeeId = 5, OrganizationId = 4, FirstName = "Other", LastName = "Institute", Email = "b@kini-test.test", Status = "Active", UserId = 105 });
                db.GetInTouches.AddRange(
                    new GetInTouch { Id = Enq1, OrganizationId = 3, Name = "V1", Email = "v1@kini-test.test", Subject = "Fees", Message = "About fees", CreatedDate = Clock.Now.UtcDateTime },
                    new GetInTouch { Id = Enq2, OrganizationId = 3, Name = "V2", Email = "v2@kini-test.test", Subject = "Batch", Message = "About batches", CreatedDate = Clock.Now.UtcDateTime },
                    new GetInTouch { Id = EnqB, OrganizationId = 4, Name = "VB", Email = "vb@kini-test.test", Subject = "B", Message = "For B", CreatedDate = Clock.Now.UtcDateTime });
                db.SaveChanges();
            }

            public ApplicationDbContext Db() => new(_options);
            public T Run<T>(Func<WebsiteEnquiryWorkService, Task<T>> f) { using var db = Db(); return f(new WebsiteEnquiryWorkService(db, Clock)).GetAwaiter().GetResult(); }
        }

        [Fact]
        public void Admin_assigns_and_reassigns_and_it_is_recorded()
        {
            var env = new Env();
            var d = env.Run(s => s.AssignAsync(Env.AdminA, Env.Enq1, 1));
            Assert.Equal("Asha Rao", d.Enquiry.AssignedToName);
            d = env.Run(s => s.AssignAsync(Env.AdminA, Env.Enq1, 2));
            Assert.Equal("Ravi K", d.Enquiry.AssignedToName);
            d = env.Run(s => s.AssignAsync(Env.AdminA, Env.Enq1, null));
            Assert.Null(d.Enquiry.AssignedEmployeeId);
            Assert.Equal(new[] { "Unassigned", "Assigned", "Assigned" }, d.Activity.Select(a => a.Type));
            Assert.Equal("Asha Rao", d.Activity[1].FromValue);
            Assert.Equal("Institute A (admin)", d.Activity[0].ActorName);
        }

        [Theory]
        [InlineData(3)]   // inactive
        [InlineData(4)]   // no login
        [InlineData(5)]   // another institute
        [InlineData(99)]  // doesn't exist
        public void Only_active_staff_of_the_institute_with_a_login_can_be_assigned(int employeeId)
        {
            var env = new Env();
            var ex = Assert.Throws<BillingException>(() => env.Run(s => s.AssignAsync(Env.AdminA, Env.Enq1, employeeId)));
            Assert.Equal(400, ex.StatusCode);
        }

        [Fact]
        public void Assignee_list_has_only_eligible_staff()
        {
            var env = new Env();
            var list = env.Run(s => s.AssigneesAsync(3));
            Assert.Equal(new[] { 1, 2 }, list.Select(x => x.EmployeeId).OrderBy(x => x));
        }

        [Fact]
        public void Employee_sees_and_works_only_on_assigned_enquiries_and_cannot_assign()
        {
            var env = new Env();
            env.Run(s => s.AssignAsync(Env.AdminA, Env.Enq1, 1));
            var page = env.Run(s => s.ListAsync(Env.Staff(1), 1, 20, null, null, null, null));
            Assert.Equal(new[] { Env.Enq1 }, page.Items.Select(i => i.Id));
            Assert.Throws<BillingException>(() => env.Run(s => s.DetailAsync(Env.Staff(1), Env.Enq2)));
            Assert.Throws<BillingException>(() => env.Run(s => s.SetStatusAsync(Env.Staff(2), Env.Enq1, "Resolved", 102)));
            var forbidden = Assert.Throws<BillingException>(() => env.Run(s => s.AssignAsync(Env.Staff(1), Env.Enq1, 2)));
            Assert.Equal(403, forbidden.StatusCode);
            var d = env.Run(s => s.SetStatusAsync(Env.Staff(1), Env.Enq1, "InProgress", 101));
            Assert.Equal("InProgress", d.Enquiry.Status);
            Assert.Equal("Staff 1", d.Activity.First().ActorName);
        }

        [Fact]
        public void Another_institute_cannot_reach_the_enquiry()
        {
            var env = new Env();
            Assert.Throws<BillingException>(() => env.Run(s => s.DetailAsync(Env.AdminB, Env.Enq1)));
            Assert.Throws<BillingException>(() => env.Run(s => s.AssignAsync(Env.AdminB, Env.Enq1, 5)));
            Assert.DoesNotContain(env.Run(s => s.ListAsync(Env.AdminB, 1, 20, null, null, null, null)).Items, i => i.Id == Env.Enq1);
        }

        [Fact]
        public void Owner_login_status_change_does_not_store_the_institute_id_as_a_user()
        {
            var env = new Env();
            env.Run(s => s.SetStatusAsync(Env.AdminA, Env.Enq1, "Resolved", EnquiryActorFactory.UserIdOf(Env.AdminA)));
            using var db = env.Db();
            Assert.Null(db.GetInTouches.Single(e => e.Id == Env.Enq1).StatusUpdatedBy);
            Assert.Contains(db.WebsiteEnquiryActivities, a => a.EnquiryId == Env.Enq1 && a.Type == "StatusChanged" && a.ToValue == "Resolved");
        }

        [Fact]
        public void Follow_ups_drive_upcoming_and_overdue_and_close_cleanly()
        {
            var env = new Env();
            var now = env.Clock.Now.UtcDateTime;
            env.Run(s => s.AddFollowUpAsync(Env.AdminA, Env.Enq1, new EnquiryFollowUpInput { DueAt = now.AddHours(2), Note = "Call back about fees" }));
            env.Run(s => s.AddFollowUpAsync(Env.AdminA, Env.Enq2, new EnquiryFollowUpInput { DueAt = now.AddDays(1), Note = "Send batch dates" }));
            var page = env.Run(s => s.ListAsync(Env.AdminA, 1, 20, null, null, null, "upcoming"));
            Assert.Equal(2, page.FollowUpCounts["upcoming"]);
            Assert.Equal(0, page.FollowUpCounts["overdue"]);

            env.Clock.Now = env.Clock.Now.AddHours(3);   // the first one is now overdue
            page = env.Run(s => s.ListAsync(Env.AdminA, 1, 20, null, null, null, "overdue"));
            Assert.Equal(new[] { Env.Enq1 }, page.Items.Select(i => i.Id));
            Assert.True(page.Items[0].FollowUpOverdue);

            var detail = env.Run(s => s.DetailAsync(Env.AdminA, Env.Enq1));
            var fid = detail.FollowUps.Single().Id;
            detail = env.Run(s => s.CloseFollowUpAsync(Env.AdminA, Env.Enq1, fid, new EnquiryFollowUpCloseInput { Action = "done", Outcome = "Called; sent fee sheet" }));
            Assert.Equal("Done", detail.FollowUps.Single().Status);
            Assert.Null(detail.Enquiry.NextFollowUpAt);
            Assert.Equal(new[] { "FollowUpDone", "FollowUpScheduled" }, detail.Activity.Select(a => a.Type));
            var again = Assert.Throws<BillingException>(() => env.Run(s => s.CloseFollowUpAsync(Env.AdminA, Env.Enq1, fid, new EnquiryFollowUpCloseInput { Action = "cancel" })));
            Assert.Equal(409, again.StatusCode);
        }

        [Fact]
        public void Follow_up_input_is_validated()
        {
            var env = new Env();
            var ex = Assert.Throws<BillingException>(() => env.Run(s => s.AddFollowUpAsync(Env.AdminA, Env.Enq1,
                new EnquiryFollowUpInput { DueAt = env.Clock.Now.UtcDateTime.AddDays(-1), Note = "x" })));
            Assert.Equal(400, ex.StatusCode);
            Assert.True(ex.Errors!.ContainsKey("dueAt"));
            Assert.True(ex.Errors!.ContainsKey("note"));
        }
    }
}
