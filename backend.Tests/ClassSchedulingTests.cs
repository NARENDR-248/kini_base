using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.Interview;
using TalentSphereAPI.Providers;
using TalentSphereAPI.Services.ModuleProgress;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Scheduling from the planning calendar: availability, leave, holidays, clashes (mentor, batch, room), weekly
    /// series, reschedule with version and reason, cancellation and history. Org 1: course 10 with a published
    /// syllabus (modules 1001, 1002), batch 100 (mentor 1) and batch 101 (mentor 2). Org 2: admin only.
    /// "Now" is Sunday 2026-12-06 12:00, so 2026-12-07 is a Monday.
    /// </summary>
    public class ClassSchedulingTests
    {
        private sealed class FixedTime : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(new DateTime(2026, 12, 6, 12, 0, 0), TimeSpan.Zero);
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private const string Monday = "2026-12-07";
        private static readonly ProgressActor OrgAdmin1 = new(ProgressActorKind.OrganizationAdmin, 1, "OrganizationAdmin:1");
        private static readonly ProgressActor OrgAdmin2 = new(ProgressActorKind.OrganizationAdmin, 2, "OrganizationAdmin:2");
        private static readonly ProgressActor Mentor1 = new(ProgressActorKind.Mentor, 1, "Mentor:1", MentorId: 1);
        private static readonly ProgressActor Mentor2 = new(ProgressActorKind.Mentor, 1, "Mentor:2", MentorId: 2);
        private static readonly ProgressActor Student501 = new(ProgressActorKind.Student, 1, "Student:501", StudentId: 501);

        private sealed class H
        {
            private readonly string _name = Guid.NewGuid().ToString();
            private readonly FixedTime _time = new();
            public readonly Mock<INotificationService> Notifications = new();

            public ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(_name)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options);

            public ClassSchedulingService Service()
            {
                var db = Db();
                var progress = new ModuleProgressService(db, _time);
                var live = new LiveClassService(db, Mock.Of<IAttendanceService>(), Notifications.Object,
                    Mock.Of<IMeetingProviderFactory>(), Mock.Of<IAttendanceProcessor>(), progress);
                return new ClassSchedulingService(db, live, progress, _time);
            }

            public H(bool withAvailability = true)
            {
                using var db = Db();
                db.Organizations.AddRange(
                    new Organization { OrganizationId = 1, OrganizationName = "KINI", Email = "o1@test", Phone = "1", Industry = "Edu", Country = "IN", Website = "x" },
                    new Organization { OrganizationId = 2, OrganizationName = "Other", Email = "o2@test", Phone = "2", Industry = "Edu", Country = "IN", Website = "y" });
                db.Courses.Add(new Course { CourseId = 10, OrganizationId = 1, CourseName = "React", CourseCode = "C10", Duration = "3m", Level = "x", Price = 1, Status = true });
                db.Mentors.AddRange(
                    new Mentor { MentorId = 1, OrganizationId = 1, FirstName = "Asha", LastName = "Rao", Email = "m1@test" },
                    new Mentor { MentorId = 2, OrganizationId = 1, FirstName = "Ben", LastName = "Lee", Email = "m2@test" });
                Batch B(int id, int mentor) => new()
                {
                    BatchId = id, OrganizationId = 1, CourseId = 10, MentorId = mentor, BatchName = $"Batch {id}", Capacity = 30,
                    Status = BatchStatus.Active, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2027, 2, 1),
                };
                db.Batches.AddRange(B(100, 1), B(101, 2));
                db.CourseModules.AddRange(
                    new CourseModule { ModuleId = 1001, CourseId = 10, ModuleNumber = 1, ModuleName = "Basics", Topics = { new CourseTopic { TopicId = 2001, TopicNumber = 1, TopicName = "JSX" } } },
                    new CourseModule { ModuleId = 1002, CourseId = 10, ModuleNumber = 2, ModuleName = "Hooks" });
                db.CourseSyllabusVersions.Add(new CourseSyllabusVersion
                {
                    SyllabusVersionId = 301, CourseId = 10, OrganizationId = 1, VersionNumber = 1, Status = SyllabusVersionStatus.Published, CreatedBy = "seed",
                    Modules = { new() { ModuleId = 1001, SequenceNumber = 1 }, new() { ModuleId = 1002, SequenceNumber = 2 } },
                });
                if (withAvailability)
                {
                    // Both mentors: weekdays 09:00–17:00 with a 13:00–14:00 break.
                    foreach (var mentor in new[] { 1, 2 })
                        for (var day = 1; day <= 5; day++)
                        {
                            db.MentorAvailabilitySlots.Add(new MentorAvailabilitySlot { OrganizationId = 1, MentorId = mentor, DayOfWeek = day, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(17), Kind = AvailabilitySlotKind.Available });
                            db.MentorAvailabilitySlots.Add(new MentorAvailabilitySlot { OrganizationId = 1, MentorId = mentor, DayOfWeek = day, StartTime = TimeSpan.FromHours(13), EndTime = TimeSpan.FromHours(14), Kind = AvailabilitySlotKind.Break });
                        }
                }
                db.SaveChanges();
            }
        }

        private static ScheduleClassDto Class(int batchId = 100, string date = Monday, string start = "10:00", string end = "11:30", int occurrences = 1,
            string mode = "Online", string? room = null) => new()
        {
            BatchId = batchId, ModuleId = 1001, TopicId = 2001, ClassType = "Regular", Date = date, Start = start, End = end,
            DeliveryMode = mode, Classroom = room, MeetingPlatform = mode == "Offline" ? null : "Google Meet", MeetingLink = "https://meet.test/abc",
            Occurrences = occurrences,
        };

        private static async Task<ModuleProgressException> Fails(Func<Task> action) => await Assert.ThrowsAsync<ModuleProgressException>(action);

        private static string Codes(ScheduleCheckResultDto r) => string.Join(",", r.Occurrences.SelectMany(o => o.Issues).Select(i => i.Code));

        // ── Scheduling ───────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task A_class_inside_free_time_is_scheduled_with_its_delivery_details_and_history()
        {
            var h = new H();
            var check = await h.Service().CheckAsync(Mentor1, Class(mode: "Hybrid", room: "Lab 2"));
            Assert.True(check.CanSchedule);
            Assert.Equal("Asha Rao", check.MentorName);
            Assert.Empty(check.Occurrences.Single().Issues);

            var result = await h.Service().ScheduleAsync(Mentor1, Class(mode: "Hybrid", room: "Lab 2"));
            var id = Assert.Single(result.LiveClassIds);

            await using var db = h.Db();
            var c = db.LiveClasses.Single(x => x.LiveClassId == id);
            Assert.Equal(("Hybrid", "Lab 2", "Google Meet", "Basics: JSX", 1), (c.DeliveryMode, c.Classroom, c.MeetingPlatform, c.ClassTitle, c.MentorId));
            Assert.Equal(new DateTime(2026, 12, 7), c.ScheduledDate);
            Assert.Equal("Scheduled", c.Status);
            var history = Assert.Single(db.LiveClassScheduleChanges.Where(x => x.LiveClassId == id));
            Assert.Equal(ScheduleChangeType.Scheduled, history.ChangeType);
            Assert.Equal("Mentor:1", history.ChangedBy);
        }

        [Fact]
        public async Task Offline_classes_need_a_room_and_online_classes_need_a_platform()
        {
            var h = new H();
            Assert.Equal("CLASSROOM_REQUIRED", (await Fails(() => h.Service().CheckAsync(Mentor1, Class(mode: "Offline")))).Code);
            var noPlatform = Class();
            noPlatform.MeetingPlatform = null;
            Assert.Equal("PLATFORM_REQUIRED", (await Fails(() => h.Service().CheckAsync(Mentor1, noPlatform))).Code);

            var id = (await h.Service().ScheduleAsync(Mentor1, Class(mode: "Offline", room: "Room 4"))).LiveClassIds.Single();
            await using var db = h.Db();
            Assert.Equal("Offline", db.LiveClasses.Single(c => c.LiveClassId == id).MeetingPlatform);
        }

        [Fact]
        public async Task Outside_free_time_or_over_a_break_is_blocked_and_nothing_is_created()
        {
            var h = new H();
            Assert.Equal("OUTSIDE_AVAILABILITY", Codes(await h.Service().CheckAsync(Mentor1, Class(start: "18:00", end: "19:00"))));
            Assert.Equal("OUTSIDE_AVAILABILITY", Codes(await h.Service().CheckAsync(Mentor1, Class(start: "12:30", end: "13:30"))));
            Assert.Contains("OUTSIDE_AVAILABILITY", Codes(await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-12")))); // Saturday

            var ex = await Fails(() => h.Service().ScheduleAsync(Mentor1, Class(start: "18:00", end: "19:00")));
            Assert.Equal("SCHEDULE_BLOCKED", ex.Code);
            await using var db = h.Db();
            Assert.Empty(db.LiveClasses);
        }

        [Fact]
        public async Task Only_an_institute_admin_can_override_free_time_and_it_is_flagged()
        {
            var h = new H();
            var late = Class(start: "18:00", end: "19:00");
            late.OverrideAvailability = true;

            Assert.Equal("SCHEDULE_BLOCKED", (await Fails(() => h.Service().ScheduleAsync(Mentor1, late))).Code);

            var result = await h.Service().ScheduleAsync(OrgAdmin1, late);
            Assert.Single(result.LiveClassIds);
            var issue = Assert.Single(result.Occurrences.Single().Issues);
            Assert.Equal(("OUTSIDE_AVAILABILITY", ScheduleIssueSeverity.Warn), (issue.Code, issue.Severity));
        }

        [Fact]
        public async Task Leave_unavailable_time_and_holidays_block_scheduling()
        {
            var h = new H();
            await using (var db = h.Db())
            {
                db.MentorAvailabilityExceptions.Add(new MentorAvailabilityException { OrganizationId = 1, MentorId = 1, Kind = AvailabilityExceptionKind.Leave, StartDate = new DateTime(2026, 12, 8), EndDate = new DateTime(2026, 12, 8) });
                db.MentorAvailabilityExceptions.Add(new MentorAvailabilityException { OrganizationId = 1, MentorId = 1, Kind = AvailabilityExceptionKind.Unavailable, StartDate = new DateTime(2026, 12, 9), EndDate = new DateTime(2026, 12, 9), StartTime = TimeSpan.FromHours(10), EndTime = TimeSpan.FromHours(11) });
                db.HrCalendarEvents.Add(new HrCalendarEvent { OrganizationId = 1, EventType = "HOLIDAY", Title = "Founders' Day", StartDateTime = new DateTime(2026, 12, 10), EndDateTime = new DateTime(2026, 12, 10, 23, 59, 0), AllDay = true });
                db.HrCalendarEvents.Add(new HrCalendarEvent { OrganizationId = 2, EventType = "HOLIDAY", Title = "Other org", StartDateTime = new DateTime(2026, 12, 11), EndDateTime = new DateTime(2026, 12, 11) });
                await db.SaveChangesAsync();
            }

            Assert.Equal("MENTOR_ON_LEAVE", Codes(await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-08"))));
            Assert.Equal("MENTOR_UNAVAILABLE", Codes(await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-09"))));
            Assert.Empty(Codes(await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-09", start: "14:00", end: "15:00"))));
            Assert.Equal("HOLIDAY", Codes(await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-10"))));
            Assert.Empty(Codes(await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-11")))); // another institute's holiday
        }

        [Fact]
        public async Task Times_in_the_past_are_blocked()
        {
            var h = new H();
            Assert.Contains("IN_PAST", Codes(await h.Service().CheckAsync(OrgAdmin1, Class(date: "2026-12-04"))));
        }

        [Fact]
        public async Task A_mentor_without_free_time_set_gets_a_warning_not_a_block()
        {
            var h = new H(withAvailability: false);
            var check = await h.Service().CheckAsync(Mentor1, Class(date: "2026-12-12", start: "20:00", end: "21:00"));
            Assert.True(check.CanSchedule);
            Assert.Equal("NO_AVAILABILITY", Codes(check));
        }

        [Fact]
        public async Task The_mentor_the_batch_and_the_room_can_each_hold_one_class_at_a_time()
        {
            var h = new H();
            await h.Service().ScheduleAsync(Mentor1, Class(start: "10:00", end: "11:00", mode: "Offline", room: "Lab 2"));

            var sameMentor = await h.Service().CheckAsync(Mentor1, Class(start: "10:30", end: "11:30"));
            Assert.Contains("MENTOR_BUSY", Codes(sameMentor));
            Assert.Contains("BATCH_BUSY", Codes(sameMentor));

            var otherBatchSameRoom = await h.Service().CheckAsync(Mentor2, Class(batchId: 101, start: "10:30", end: "11:30", mode: "Offline", room: "lab 2"));
            Assert.Equal("CLASSROOM_BUSY", Codes(otherBatchSameRoom));

            Assert.True((await h.Service().CheckAsync(Mentor2, Class(batchId: 101, start: "10:30", end: "11:30", mode: "Offline", room: "Lab 3"))).CanSchedule);
            Assert.True((await h.Service().CheckAsync(Mentor1, Class(start: "11:00", end: "12:00"))).CanSchedule); // back to back is fine
        }

        [Fact]
        public async Task A_weekly_series_is_all_or_nothing_when_one_week_is_blocked()
        {
            var h = new H();
            await using (var db = h.Db())
            {
                db.MentorAvailabilityExceptions.Add(new MentorAvailabilityException { OrganizationId = 1, MentorId = 1, Kind = AvailabilityExceptionKind.Leave, StartDate = new DateTime(2026, 12, 21), EndDate = new DateTime(2026, 12, 21) });
                await db.SaveChangesAsync();
            }

            var ex = await Fails(() => h.Service().ScheduleAsync(Mentor1, Class(occurrences: 4)));
            Assert.Equal("SCHEDULE_BLOCKED", ex.Code);
            await using (var db = h.Db()) Assert.Empty(db.LiveClasses);

            var result = await h.Service().ScheduleAsync(Mentor1, Class(occurrences: 2));
            Assert.Equal(2, result.LiveClassIds.Count);
            await using var db2 = h.Db();
            var series = db2.LiveClasses.OrderBy(c => c.ScheduledDate).ToList();
            Assert.All(series, c => Assert.Equal(result.SeriesId, c.SeriesId));
            Assert.Equal(new[] { new DateTime(2026, 12, 7), new DateTime(2026, 12, 14) }, series.Select(c => c.ScheduledDate));
        }

        [Fact]
        public async Task Syllabus_rules_still_apply()
        {
            var h = new H();
            Assert.Equal(403, (await Fails(() => h.Service().CheckAsync(Mentor2, Class()))).StatusCode); // module taught by mentor 1 in batch 100
            var revision = Class();
            revision.ClassType = "Revision";
            Assert.Equal("MODULE_NOT_STARTED", (await Fails(() => h.Service().CheckAsync(Mentor1, revision))).Code);
            Assert.Equal(404, (await Fails(() => h.Service().CheckAsync(OrgAdmin2, Class()))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().CheckAsync(Student501, Class()))).StatusCode);
        }

        // ── Reschedule, cancel, history ──────────────────────────────────────────────────────────

        [Fact]
        public async Task Rescheduling_needs_a_reason_and_the_current_version_and_is_recorded()
        {
            var h = new H();
            var id = (await h.Service().ScheduleAsync(Mentor1, Class())).LiveClassIds.Single();
            var move = new RescheduleClassDto { Date = "2026-12-08", Start = "14:00", End = "15:30", Version = 0 };

            Assert.Equal("REASON_REQUIRED", (await Fails(() => h.Service().RescheduleAsync(Mentor1, id, move))).Code);
            move.Reason = "Mentor travelling";
            var stale = new RescheduleClassDto { Date = move.Date, Start = move.Start, End = move.End, Reason = move.Reason, Version = 3 };
            Assert.Equal("CLASS_CHANGED", (await Fails(() => h.Service().RescheduleAsync(Mentor1, id, stale))).Code);

            await h.Service().RescheduleAsync(Mentor1, id, move);

            await using var db = h.Db();
            var c = db.LiveClasses.Single(x => x.LiveClassId == id);
            Assert.Equal((new DateTime(2026, 12, 8), TimeSpan.FromHours(14), 1), (c.ScheduledDate, c.StartTime, c.ScheduleVersion));
            var moved = db.LiveClassScheduleChanges.Single(x => x.LiveClassId == id && x.ChangeType == ScheduleChangeType.Rescheduled);
            Assert.Equal((new DateTime(2026, 12, 7), TimeSpan.FromHours(10), "Mentor travelling"), (moved.FromDate!.Value, moved.FromStartTime!.Value, moved.Reason));
            h.Notifications.Verify(n => n.NotifyClassUpdatedAsync(1, 100, id, It.IsAny<string>(), It.IsAny<List<int>>()), Times.Once);

            // The old version no longer works.
            Assert.Equal("CLASS_CHANGED", (await Fails(() => h.Service().RescheduleAsync(Mentor1, id, move))).Code);
        }

        [Fact]
        public async Task A_class_cannot_be_moved_onto_a_clash_or_outside_free_time_and_check_only_changes_nothing()
        {
            var h = new H();
            var first = (await h.Service().ScheduleAsync(Mentor1, Class(start: "10:00", end: "11:00"))).LiveClassIds.Single();
            var second = (await h.Service().ScheduleAsync(Mentor1, Class(start: "15:00", end: "16:00"))).LiveClassIds.Single();

            var onto = new RescheduleClassDto { Date = Monday, Start = "10:30", End = "11:30", Reason = "test", Version = 0, CheckOnly = true };
            var check = await h.Service().RescheduleAsync(Mentor1, second, onto);
            Assert.False(check.CanSchedule);
            Assert.Contains("MENTOR_BUSY", Codes(check));

            // Moving within its own time (overlapping itself) is fine.
            var nudge = new RescheduleClassDto { Date = Monday, Start = "10:15", End = "11:15", Reason = "later start", Version = 0 };
            Assert.True((await h.Service().RescheduleAsync(Mentor1, first, nudge)).CanSchedule);

            onto.CheckOnly = false;
            Assert.Equal("SCHEDULE_BLOCKED", (await Fails(() => h.Service().RescheduleAsync(Mentor1, second, onto))).Code);
            await using var db = h.Db();
            Assert.Equal(TimeSpan.FromHours(15), db.LiveClasses.Single(c => c.LiveClassId == second).StartTime);
        }

        [Fact]
        public async Task Cancelling_needs_a_reason_keeps_the_class_and_records_it()
        {
            var h = new H();
            var id = (await h.Service().ScheduleAsync(Mentor1, Class())).LiveClassIds.Single();
            Assert.Equal("REASON_REQUIRED", (await Fails(() => h.Service().CancelAsync(Mentor1, id, new CancelClassDto()))).Code);

            await h.Service().CancelAsync(Mentor1, id, new CancelClassDto { Reason = "Mentor unwell" });

            await using (var db = h.Db())
                Assert.Equal("Cancelled", db.LiveClasses.Single(c => c.LiveClassId == id).Status);
            var history = await h.Service().HistoryAsync(Mentor1, id);
            Assert.Equal(new[] { "Scheduled", "Cancelled" }, history.Select(x => x.ChangeType));
            Assert.Equal("Mentor unwell", history[1].Reason);

            var move = new RescheduleClassDto { Date = "2026-12-08", Start = "10:00", End = "11:00", Reason = "again", Version = 1 };
            Assert.Equal("CLASS_NOT_SCHEDULED", (await Fails(() => h.Service().RescheduleAsync(Mentor1, id, move))).Code);
            // The freed slot can be booked again.
            Assert.True((await h.Service().CheckAsync(Mentor1, Class())).CanSchedule);
        }

        [Fact]
        public async Task Only_the_classes_mentor_or_staff_of_the_institute_can_change_a_class()
        {
            var h = new H();
            var id = (await h.Service().ScheduleAsync(Mentor1, Class())).LiveClassIds.Single();
            var move = new RescheduleClassDto { Date = "2026-12-08", Start = "10:00", End = "11:00", Reason = "swap", Version = 0 };

            Assert.Equal(403, (await Fails(() => h.Service().RescheduleAsync(Mentor2, id, move))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().CancelAsync(Mentor2, id, new CancelClassDto { Reason = "nope" }))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Service().RescheduleAsync(OrgAdmin2, id, move))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Service().HistoryAsync(OrgAdmin2, id))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().HistoryAsync(Student501, id))).StatusCode);

            await h.Service().RescheduleAsync(OrgAdmin1, id, move);
        }

        [Fact]
        public async Task A_reported_class_cannot_be_moved()
        {
            var h = new H();
            var id = (await h.Service().ScheduleAsync(Mentor1, Class())).LiveClassIds.Single();
            await using (var db = h.Db())
            {
                db.ClassCompletionReports.Add(new ClassCompletionReport { LiveClassId = id, OrganizationId = 1, BatchId = 100, ModuleId = 1001, MentorId = 1, Status = ClassReportStatus.PartiallyCompleted });
                await db.SaveChangesAsync();
            }
            var move = new RescheduleClassDto { Date = "2026-12-08", Start = "10:00", End = "11:00", Reason = "late", Version = 0 };
            Assert.Equal("CLASS_REPORTED", (await Fails(() => h.Service().RescheduleAsync(Mentor1, id, move))).Code);
        }
    }
}
