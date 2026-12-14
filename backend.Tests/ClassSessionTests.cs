using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Providers;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.Interview;
using TalentSphereAPI.Services.ModuleProgress;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Start Class / End Class: server-clock check-in and check-out, one active session per mentor, the completion
    /// report written with the check-out, flags, missed check-outs and verified teaching hours. Org 1: course 10
    /// (module 1001 with topic 2001), batch 100 taught by mentor 1. Class 500 is Monday 2026-12-07 10:00–11:00
    /// online; class 501 is the same day 12:15–13:00 in person.
    /// </summary>
    public class ClassSessionTests
    {
        private sealed class Clock : TimeProvider
        {
            public DateTime Now { get; set; } = new(2026, 12, 7, 9, 0, 0);
            public override DateTimeOffset GetUtcNow() => new(Now, TimeSpan.Zero);
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private static readonly ProgressActor OrgAdmin1 = new(ProgressActorKind.OrganizationAdmin, 1, "OrganizationAdmin:1");
        private static readonly ProgressActor OrgAdmin2 = new(ProgressActorKind.OrganizationAdmin, 2, "OrganizationAdmin:2");
        private static readonly ProgressActor Mentor1 = new(ProgressActorKind.Mentor, 1, "Mentor:1", MentorId: 1);
        private static readonly ProgressActor Mentor2 = new(ProgressActorKind.Mentor, 1, "Mentor:2", MentorId: 2);
        private static readonly SessionClient Laptop = new("10.0.0.1", "Laptop browser");

        private sealed class H
        {
            private readonly string _name = Guid.NewGuid().ToString();
            public readonly Clock Time = new();

            public ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(_name)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options);

            public ClassSessionService Service() => Services().Sessions;

            public (ClassSessionService Sessions, CoursePlanningService Planning) Services()
            {
                var db = Db();
                var progress = new ModuleProgressService(db, Time);
                var live = new LiveClassService(db, Mock.Of<IAttendanceService>(), Mock.Of<INotificationService>(),
                    Mock.Of<IMeetingProviderFactory>(), Mock.Of<IAttendanceProcessor>(), progress);
                return (new ClassSessionService(db, live, progress, Mock.Of<IAttendanceService>(), Time), new CoursePlanningService(db, Time));
            }

            public H()
            {
                using var db = Db();
                db.Organizations.AddRange(
                    new Organization { OrganizationId = 1, OrganizationName = "KINI", Email = "o1@test", Phone = "1", Industry = "Edu", Country = "IN", Website = "x" },
                    new Organization { OrganizationId = 2, OrganizationName = "Other", Email = "o2@test", Phone = "2", Industry = "Edu", Country = "IN", Website = "y" });
                db.Courses.Add(new Course { CourseId = 10, OrganizationId = 1, CourseName = "React", CourseCode = "C10", Duration = "3m", Level = "x", Price = 1, Status = true });
                db.Mentors.AddRange(
                    new Mentor { MentorId = 1, OrganizationId = 1, FirstName = "Asha", LastName = "Rao", Email = "m1@test" },
                    new Mentor { MentorId = 2, OrganizationId = 1, FirstName = "Ben", LastName = "Lee", Email = "m2@test" });
                db.Batches.Add(new Batch
                {
                    BatchId = 100, OrganizationId = 1, CourseId = 10, MentorId = 1, BatchName = "Batch 100", Capacity = 30,
                    Status = BatchStatus.Active, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2027, 2, 1),
                });
                db.CourseModules.Add(new CourseModule
                {
                    ModuleId = 1001, CourseId = 10, ModuleNumber = 1, ModuleName = "Basics",
                    Topics = { new CourseTopic { TopicId = 2001, TopicNumber = 1, TopicName = "JSX", IsMandatory = true } },
                });
                db.CourseSyllabusVersions.Add(new CourseSyllabusVersion
                {
                    SyllabusVersionId = 301, CourseId = 10, OrganizationId = 1, VersionNumber = 1, Status = SyllabusVersionStatus.Published, CreatedBy = "seed",
                    Modules = { new() { ModuleId = 1001, SequenceNumber = 1 } },
                });
                db.LiveClasses.AddRange(
                    new LiveClass
                    {
                        LiveClassId = 500, ClassTitle = "Basics: JSX", CourseId = 10, BatchId = 100, MentorId = 1, ModuleId = 1001, TopicId = 2001,
                        ScheduledDate = new DateTime(2026, 12, 7), StartTime = TimeSpan.FromHours(10), EndTime = TimeSpan.FromHours(11),
                        MeetingPlatform = "Google Meet", MeetingLink = "https://meet.test/abc", Status = "Scheduled",
                    },
                    new LiveClass
                    {
                        LiveClassId = 501, ClassTitle = "Basics lab", CourseId = 10, BatchId = 100, MentorId = 1, ModuleId = 1001,
                        ScheduledDate = new DateTime(2026, 12, 7), StartTime = new TimeSpan(12, 15, 0), EndTime = TimeSpan.FromHours(13),
                        MeetingPlatform = "Offline", DeliveryMode = "Offline", Classroom = "Lab 1", Status = "Scheduled",
                    });
                db.SaveChanges();
            }

            public void At(int hour, int minute) => Time.Now = new DateTime(2026, 12, 7, hour, minute, 0);
        }

        private static EndClassDto Done(string status = "FullyCompleted") => new() { Status = status, TopicIds = { 2001 }, Notes = "Went well", Homework = "Exercise 1" };

        private static async Task<ModuleProgressException> Fails(Func<Task> action) => await Assert.ThrowsAsync<ModuleProgressException>(action);

        [Fact]
        public async Task A_class_can_only_be_started_shortly_before_its_time_and_then_records_the_server_time()
        {
            var h = new H();
            h.At(9, 30);
            var before = await h.Service().GetClassroomAsync(Mentor1, 500);
            Assert.False(before.CanStart);
            Assert.Contains("15 minutes before", before.CannotStartReason);
            Assert.Equal("CANNOT_START", (await Fails(() => h.Service().StartAsync(Mentor1, 500, Laptop))).Code);

            h.At(9, 50);
            var started = await h.Service().StartAsync(Mentor1, 500, Laptop);
            Assert.Equal("Live", started.ClassStatus);
            Assert.Equal(ClassSessionStatus.Active, started.Session!.Status);
            Assert.Equal(new DateTime(2026, 12, 7, 9, 50, 0), started.Session.StartedAtUtc);
            Assert.Empty(started.Session.Flags);
            Assert.True(started.CanEnd);
            Assert.Equal(("React", "Batch 100", "Basics", "JSX"), (started.CourseName, started.BatchName, started.ModuleName, started.TopicName));

            // A second click returns the same running session.
            var again = await h.Service().StartAsync(Mentor1, 500, Laptop);
            Assert.Equal(started.Session.ClassSessionId, again.Session!.ClassSessionId);
            Assert.Equal(started.LiveClassId, (await h.Service().GetActiveAsync(Mentor1))!.LiveClassId);
        }

        [Fact]
        public async Task A_mentor_has_one_active_class_at_a_time()
        {
            var h = new H();
            h.At(10, 0);
            await h.Service().StartAsync(Mentor1, 500, Laptop);
            h.At(12, 0);
            // 12:00: class 501 may start (15 minutes early) and class 500 is still within its 60 minute check-out grace.
            var ex = await Fails(() => h.Service().StartAsync(Mentor1, 501, Laptop));
            Assert.Equal("ACTIVE_SESSION", ex.Code);
            Assert.Contains("Basics: JSX", ex.Message);
        }

        [Fact]
        public async Task Only_the_classes_own_mentor_can_start_it_and_other_institutes_cannot_see_it()
        {
            var h = new H();
            h.At(10, 0);
            Assert.Equal(403, (await Fails(() => h.Service().StartAsync(Mentor2, 500, Laptop))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().StartAsync(OrgAdmin1, 500, Laptop))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Service().GetClassroomAsync(OrgAdmin2, 500))).StatusCode);
            var adminView = await h.Service().GetClassroomAsync(OrgAdmin1, 500);
            Assert.False(adminView.CanStart);
            Assert.Null(adminView.MeetingLink);
        }

        [Fact]
        public async Task End_class_checks_out_writes_the_report_and_counts_verified_hours_once()
        {
            var h = new H();
            h.At(9, 50);
            await h.Service().StartAsync(Mentor1, 500, Laptop);
            h.At(10, 55);
            var ended = await h.Service().EndAsync(Mentor1, 500, Done(), Laptop);

            Assert.Equal("Completed", ended.ClassStatus);
            var s = ended.Session!;
            Assert.Equal((ClassSessionStatus.Ended, SessionVerification.Verified, 65, 65), (s.Status, s.Verification, s.ActualMinutes ?? -1, s.CreditedMinutes));
            Assert.Equal(("Went well", "Exercise 1"), (s.Notes, s.Homework));
            Assert.False(ended.CanEnd);
            Assert.Null(await h.Service().GetActiveAsync(Mentor1));

            // Repeating End Class changes nothing.
            h.At(11, 0);
            await h.Service().EndAsync(Mentor1, 500, Done(), Laptop);

            await using (var db = h.Db())
            {
                Assert.Single(db.ClassCompletionReports.Where(r => r.LiveClassId == 500));
                Assert.Single(db.ClassSessions);
                var completion = db.BatchModuleCompletions.Single(c => c.BatchId == 100 && c.ModuleId == 1001);
                Assert.Equal(ModuleDeliveryStatus.Completed, completion.Status);
            }

            var (sessions, planning) = h.Services();
            var hours = await sessions.TeachingHoursAsync(Mentor1, null, "2026-12-01", "2026-12-31");
            Assert.Equal((65, 0, 1), (hours.VerifiedMinutes, hours.FlaggedMinutes, hours.Sessions));
            Assert.Equal(65, (await planning.GetPlanSummaryAsync(Mentor1, 10, 100)).VerifiedMinutes);
        }

        [Fact]
        public async Task Credited_time_is_capped_near_the_scheduled_length()
        {
            var h = new H();
            h.At(9, 45);
            await h.Service().StartAsync(Mentor1, 500, Laptop);
            h.At(11, 45);
            var s = (await h.Service().EndAsync(Mentor1, 500, Done(), Laptop)).Session!;
            Assert.Equal((120, 75), (s.ActualMinutes ?? -1, s.CreditedMinutes)); // 60 scheduled + 15 overtime
            Assert.Equal(SessionVerification.Verified, s.Verification);
        }

        [Fact]
        public async Task Short_and_late_classes_are_flagged_and_not_counted()
        {
            var h = new H();
            h.At(10, 20);
            var started = await h.Service().StartAsync(Mentor1, 500, Laptop);
            Assert.Contains(SessionFlags.LateStart, started.Session!.Flags);
            h.At(10, 30);
            var s = (await h.Service().EndAsync(Mentor1, 500, Done("PartiallyCompleted"), Laptop)).Session!;
            Assert.Equal(SessionVerification.Flagged, s.Verification);
            Assert.Equal(new[] { SessionFlags.LateStart, SessionFlags.ShortClass }, s.Flags.ToArray());

            var hours = await h.Service().TeachingHoursAsync(Mentor1, null, "2026-12-07", "2026-12-07");
            Assert.Equal((0, 10), (hours.VerifiedMinutes, hours.FlaggedMinutes));
        }

        [Fact]
        public async Task A_missed_check_out_is_closed_and_flagged_so_the_mentor_can_start_the_next_class()
        {
            var h = new H();
            h.At(10, 0);
            await h.Service().StartAsync(Mentor1, 500, Laptop);
            h.At(12, 15); // more than 60 minutes after class 500's 11:00 end
            Assert.Null(await h.Service().GetActiveAsync(Mentor1));
            var next = await h.Service().StartAsync(Mentor1, 501, Laptop);
            Assert.Equal("Live", next.ClassStatus); // in person: no meeting link needed

            var missed = await h.Service().GetClassroomAsync(Mentor1, 500);
            Assert.Equal((ClassSessionStatus.MissedCheckout, SessionVerification.Flagged), (missed.Session!.Status, missed.Session.Verification));
            Assert.True(missed.CanEnd);

            // Ending it later files the report but stays flagged.
            h.At(12, 20);
            var ended = (await h.Service().EndAsync(Mentor1, 500, Done(), Laptop)).Session!;
            Assert.Contains(SessionFlags.MissedCheckout, ended.Flags);
            Assert.Equal(SessionVerification.Flagged, ended.Verification);
        }

        [Fact]
        public async Task A_rejected_report_leaves_the_class_running()
        {
            var h = new H();
            h.At(10, 0);
            await h.Service().StartAsync(Mentor1, 500, Laptop);
            h.At(10, 50);
            Assert.Equal("INVALID_REPORT_STATUS", (await Fails(() => h.Service().EndAsync(Mentor1, 500, Done("NotConducted"), Laptop))).Code);
            Assert.Equal("TOPICS_REQUIRED", (await Fails(() => h.Service().EndAsync(Mentor1, 500, new EndClassDto { Status = "FullyCompleted" }, Laptop))).Code);

            var view = await h.Service().GetClassroomAsync(Mentor1, 500);
            Assert.Equal(ClassSessionStatus.Active, view.Session!.Status);
            await using var db = h.Db();
            Assert.Empty(db.ClassCompletionReports);
        }

        [Fact]
        public async Task End_class_needs_a_started_session()
        {
            var h = new H();
            h.At(10, 30);
            Assert.Equal("NOT_STARTED", (await Fails(() => h.Service().EndAsync(Mentor1, 500, Done(), Laptop))).Code);
        }

        [Fact]
        public async Task Only_institute_admins_change_the_teaching_policy()
        {
            var h = new H();
            var defaults = await h.Service().GetPolicyAsync(Mentor1);
            Assert.False(defaults.IsCustom);
            Assert.Equal(15, defaults.EarlyStartMinutes);

            defaults.EarlyStartMinutes = 30;
            Assert.Equal(403, (await Fails(() => h.Service().SavePolicyAsync(Mentor1, defaults))).StatusCode);
            var saved = await h.Service().SavePolicyAsync(OrgAdmin1, defaults);
            Assert.True(saved.IsCustom);

            // The new policy applies: 09:35 is within 30 minutes of the 10:00 start.
            h.At(9, 35);
            Assert.True((await h.Service().GetClassroomAsync(Mentor1, 500)).CanStart);

            defaults.MinDurationPercent = 150;
            Assert.Equal("INVALID_POLICY", (await Fails(() => h.Service().SavePolicyAsync(OrgAdmin1, defaults))).Code);
            Assert.False((await h.Service().GetPolicyAsync(OrgAdmin2)).IsCustom);
        }

        [Fact]
        public async Task Mentors_only_see_their_own_teaching_hours()
        {
            var h = new H();
            var hours = await h.Service().TeachingHoursAsync(Mentor2, 1, "2026-12-01", "2026-12-31");
            Assert.Equal(2, hours.MentorId);
            Assert.Equal("INVALID_RANGE", (await Fails(() => h.Service().TeachingHoursAsync(OrgAdmin1, null, "2026-12-31", "2026-12-01"))).Code);
        }
    }
}
