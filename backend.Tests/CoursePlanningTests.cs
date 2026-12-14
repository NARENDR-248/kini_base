using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.ModuleProgress;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Course planning: mentor availability (validation, conflicts with scheduled classes, isolation) and the plan
    /// summary. Org 1: course 10 (modules 1001, 1002), batches 100 (mentor 1) and 101 (mentor 2). Org 2: mentor 3.
    /// "Now" is 2026-12-06 12:00 UTC.
    /// </summary>
    public class CoursePlanningTests
    {
        private sealed class FixedTime : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(new DateTime(2026, 12, 6, 12, 0, 0), TimeSpan.Zero);
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private static readonly DateTime Today = new(2026, 12, 6);
        private static readonly ProgressActor OrgAdmin1 = new(ProgressActorKind.OrganizationAdmin, 1, "OrganizationAdmin:1");
        private static readonly ProgressActor OrgAdmin2 = new(ProgressActorKind.OrganizationAdmin, 2, "OrganizationAdmin:2");
        private static readonly ProgressActor Staff1 = new(ProgressActorKind.Staff, 1, "User:77");
        private static readonly ProgressActor Mentor1 = new(ProgressActorKind.Mentor, 1, "Mentor:1", MentorId: 1);
        private static readonly ProgressActor Mentor3 = new(ProgressActorKind.Mentor, 2, "Mentor:3", MentorId: 3);
        private static readonly ProgressActor Student501 = new(ProgressActorKind.Student, 1, "Student:501", StudentId: 501);

        private sealed class H
        {
            private readonly string _name = Guid.NewGuid().ToString();
            private int _nextClass = 7000;

            public ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(_name).Options);
            public CoursePlanningService Service() => new(Db(), new FixedTime());

            public H()
            {
                using var db = Db();
                db.Organizations.AddRange(
                    new Organization { OrganizationId = 1, OrganizationName = "KINI", Email = "o1@test", Phone = "1", Industry = "Edu", Country = "IN", Website = "x" },
                    new Organization { OrganizationId = 2, OrganizationName = "Other", Email = "o2@test", Phone = "2", Industry = "Edu", Country = "IN", Website = "y" });
                db.Courses.AddRange(
                    new Course { CourseId = 10, OrganizationId = 1, CourseName = "React", CourseCode = "C10", Duration = "3m", Level = "x", Price = 1, Status = true },
                    new Course { CourseId = 20, OrganizationId = 2, CourseName = "Other", CourseCode = "C20", Duration = "3m", Level = "x", Price = 1, Status = true });
                db.Mentors.AddRange(
                    new Mentor { MentorId = 1, OrganizationId = 1, FirstName = "Asha", LastName = "Rao", Email = "m1@test" },
                    new Mentor { MentorId = 2, OrganizationId = 1, FirstName = "Ben", LastName = "Lee", Email = "m2@test" },
                    new Mentor { MentorId = 3, OrganizationId = 2, FirstName = "Cy", LastName = "Do", Email = "m3@test" });
                Batch B(int id, int org, int course, int mentor) => new()
                {
                    BatchId = id, OrganizationId = org, CourseId = course, MentorId = mentor, BatchName = $"Batch {id}", Capacity = 30,
                    Status = BatchStatus.Active, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2027, 2, 1),
                };
                db.Batches.AddRange(B(100, 1, 10, 1), B(101, 1, 10, 2), B(200, 2, 20, 3));
                db.CourseModules.AddRange(
                    new CourseModule
                    {
                        ModuleId = 1001, CourseId = 10, ModuleNumber = 1, ModuleName = "Basics", PlannedClassCount = 4, EstimatedDurationMinutes = 360,
                        Topics = { new CourseTopic { TopicId = 2001, TopicNumber = 1, TopicName = "JSX" } },
                    },
                    new CourseModule { ModuleId = 1002, CourseId = 10, ModuleNumber = 2, ModuleName = "Hooks", PlannedClassCount = 2 },
                    new CourseModule { ModuleId = 1003, CourseId = 10, ModuleNumber = 3, ModuleName = "Project" });
                db.SaveChanges();
            }

            public int AddClass(int batchId, int moduleId, int mentorId, int dayOffset, int startHour, string status = "Scheduled", string type = "Regular")
            {
                using var db = Db();
                var batch = db.Batches.Single(b => b.BatchId == batchId);
                var id = ++_nextClass;
                db.LiveClasses.Add(new LiveClass
                {
                    LiveClassId = id, ClassTitle = $"Class {id}", CourseId = batch.CourseId, BatchId = batchId, MentorId = mentorId, ModuleId = moduleId,
                    ClassType = type, Status = status, MeetingPlatform = "Zoom", MeetingLink = "https://zoom.test/j/1",
                    ScheduledDate = Today.AddDays(dayOffset), StartTime = TimeSpan.FromHours(startHour), EndTime = TimeSpan.FromHours(startHour + 1.5),
                });
                db.SaveChanges();
                return id;
            }

            public void Report(int liveClassId, string status)
            {
                using var db = Db();
                var c = db.LiveClasses.Single(x => x.LiveClassId == liveClassId);
                db.ClassCompletionReports.Add(new ClassCompletionReport
                {
                    LiveClassId = c.LiveClassId, OrganizationId = 1, BatchId = c.BatchId, ModuleId = c.ModuleId, MentorId = c.MentorId, Status = status,
                });
                db.SaveChanges();
            }
        }

        private static AvailabilityDayDto Day(DayOfWeek day, params (string Start, string End, string Kind)[] slots) => new()
        {
            DayOfWeek = (int)day,
            Slots = slots.Select(s => new AvailabilitySlotDto { Start = s.Start, End = s.End, Kind = s.Kind }).ToList(),
        };

        private static SaveWeeklyAvailabilityDto Week(params AvailabilityDayDto[] days) => new() { Days = days.ToList() };

        private static async Task<ModuleProgressException> Fails(Func<Task> action) => await Assert.ThrowsAsync<ModuleProgressException>(action);

        // ── Weekly availability ──────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Mentor_saves_weekly_free_time_with_a_break_and_reads_it_back()
        {
            var h = new H();
            await h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(
                Day(DayOfWeek.Monday, ("09:00", "13:00", "Available"), ("11:00", "11:15", "Break"), ("15:00", "18:00", "Available"))));

            var a = await h.Service().GetAvailabilityAsync(Mentor1, null);
            var monday = a.Days.Single(d => d.DayOfWeek == (int)DayOfWeek.Monday);
            Assert.Equal(3, monday.Slots.Count);
            Assert.Contains(monday.Slots, s => s is { Start: "11:00", End: "11:15", Kind: "Break" });
            Assert.Empty(a.Days.Single(d => d.DayOfWeek == (int)DayOfWeek.Tuesday).Slots);

            await using var db = h.Db();
            Assert.Contains(db.ModuleProgressAuditLogs, l => l.EntityType == "MentorAvailability");
        }

        [Fact]
        public async Task Saving_replaces_the_previous_week()
        {
            var h = new H();
            await h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(Day(DayOfWeek.Monday, ("09:00", "12:00", "Available"))));
            await h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(Day(DayOfWeek.Friday, ("14:00", "17:00", "Available"))));

            await using var db = h.Db();
            var slot = Assert.Single(db.MentorAvailabilitySlots.Where(s => s.MentorId == 1));
            Assert.Equal((int)DayOfWeek.Friday, slot.DayOfWeek);
        }

        [Theory]
        [InlineData("09:00", "09:10", null, null)]           // shorter than 15 minutes
        [InlineData("12:00", "09:00", null, null)]           // ends before it starts
        [InlineData("09:00", "12:00", "11:00", "14:00")]     // second free slot overlaps the first
        public async Task Invalid_slots_are_refused(string start, string end, string? start2, string? end2)
        {
            var h = new H();
            var slots = new List<(string, string, string)> { (start, end, "Available") };
            if (start2 != null) slots.Add((start2, end2!, "Available"));

            var ex = await Fails(() => h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(Day(DayOfWeek.Monday, slots.ToArray()))));
            Assert.Equal(400, ex.StatusCode);
            await using var db = h.Db();
            Assert.Empty(db.MentorAvailabilitySlots);
        }

        [Fact]
        public async Task A_break_outside_free_time_is_refused()
        {
            var h = new H();
            var ex = await Fails(() => h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(
                Day(DayOfWeek.Monday, ("09:00", "12:00", "Available"), ("13:00", "13:30", "Break")))));
            Assert.Equal(400, ex.StatusCode);
        }

        // ── Conflicts with scheduled classes: warn, never cancel ─────────────────────────────────

        [Fact]
        public async Task Availability_that_leaves_out_a_scheduled_class_needs_acknowledgement_and_keeps_the_class()
        {
            var h = new H();
            var classDate = Today.AddDays(1);
            var classId = h.AddClass(100, 1001, 1, dayOffset: 1, startHour: 10); // 10:00–11:30 tomorrow
            var week = Week(Day(classDate.DayOfWeek, ("14:00", "18:00", "Available")));

            var ex = await Fails(() => h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, week));
            Assert.Equal(409, ex.StatusCode);
            Assert.Equal("AVAILABILITY_CONFLICTS", ex.Code);
            await using (var db = h.Db()) Assert.Empty(db.MentorAvailabilitySlots);

            week.AcknowledgeConflicts = true;
            var saved = await h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, week);
            var conflict = Assert.Single(saved.Conflicts);
            Assert.Equal(classId, conflict.LiveClassId);

            await using var db2 = h.Db();
            Assert.Equal("Scheduled", db2.LiveClasses.Single(c => c.LiveClassId == classId).Status);
        }

        [Fact]
        public async Task A_class_inside_free_time_is_not_a_conflict_but_one_over_a_break_is()
        {
            var h = new H();
            var date = Today.AddDays(2);
            h.AddClass(100, 1001, 1, dayOffset: 2, startHour: 9); // 09:00–10:30
            var ok = await h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(Day(date.DayOfWeek, ("08:00", "13:00", "Available"))));
            Assert.Empty(ok.Conflicts);

            var ex = await Fails(() => h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(
                Day(date.DayOfWeek, ("08:00", "13:00", "Available"), ("10:00", "10:15", "Break")))));
            Assert.Equal(409, ex.StatusCode);
        }

        [Fact]
        public async Task Cancelled_and_other_mentors_classes_do_not_conflict()
        {
            var h = new H();
            h.AddClass(100, 1001, 1, dayOffset: 1, startHour: 10, status: "Cancelled");
            h.AddClass(101, 1001, 2, dayOffset: 1, startHour: 10);
            var saved = await h.Service().SaveWeeklyAvailabilityAsync(Mentor1, null, Week(Day(Today.AddDays(1).DayOfWeek, ("14:00", "18:00", "Available"))));
            Assert.Empty(saved.Conflicts);
        }

        [Fact]
        public async Task Leave_over_a_scheduled_class_needs_acknowledgement()
        {
            var h = new H();
            h.AddClass(100, 1001, 1, dayOffset: 3, startHour: 10);
            var leave = new CreateAvailabilityExceptionDto { Kind = "Leave", StartDate = Today.AddDays(3).ToString("yyyy-MM-dd"), Reason = "Personal" };

            var ex = await Fails(() => h.Service().AddExceptionAsync(Mentor1, null, leave));
            Assert.Equal(409, ex.StatusCode);

            leave.AcknowledgeConflicts = true;
            var saved = await h.Service().AddExceptionAsync(Mentor1, null, leave);
            Assert.Single(saved.Exceptions);
            Assert.Single(saved.Conflicts);

            var removed = await h.Service().RemoveExceptionAsync(Mentor1, saved.Exceptions[0].ExceptionId);
            Assert.Empty(removed.Exceptions);
            Assert.Empty(removed.Conflicts);
        }

        [Fact]
        public async Task Exceptions_in_the_past_are_refused()
        {
            var h = new H();
            var ex = await Fails(() => h.Service().AddExceptionAsync(Mentor1, null,
                new CreateAvailabilityExceptionDto { Kind = "Unavailable", StartDate = Today.AddDays(-2).ToString("yyyy-MM-dd") }));
            Assert.Equal(400, ex.StatusCode);
        }

        // ── Who can see and change availability ──────────────────────────────────────────────────

        [Fact]
        public async Task A_mentor_cannot_read_or_change_another_mentors_availability()
        {
            var h = new H();
            Assert.Equal(403, (await Fails(() => h.Service().GetAvailabilityAsync(Mentor1, 2))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().SaveWeeklyAvailabilityAsync(Mentor1, 2, Week()))).StatusCode);
        }

        [Fact]
        public async Task Institute_admin_manages_own_mentors_only()
        {
            var h = new H();
            await h.Service().SaveWeeklyAvailabilityAsync(OrgAdmin1, 2, Week(Day(DayOfWeek.Monday, ("09:00", "12:00", "Available"))));
            Assert.Single((await h.Service().GetAvailabilityAsync(OrgAdmin1, 2)).Days.Single(d => d.DayOfWeek == 1).Slots);

            Assert.Equal(404, (await Fails(() => h.Service().GetAvailabilityAsync(OrgAdmin2, 2))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().GetAvailabilityAsync(Mentor3, 1))).StatusCode);
        }

        [Fact]
        public async Task Students_and_staff_cannot_change_availability()
        {
            var h = new H();
            Assert.Equal(403, (await Fails(() => h.Service().GetAvailabilityAsync(Student501, 1))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().SaveWeeklyAvailabilityAsync(Staff1, 1, Week()))).StatusCode);
        }

        // ── Plan summary ─────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Summary_counts_planned_scheduled_and_held_classes_from_real_data()
        {
            var h = new H();
            var held = h.AddClass(100, 1001, 1, dayOffset: -3, startHour: 10, status: "Completed");
            h.Report(held, ClassReportStatus.PartiallyCompleted);
            var notHeld = h.AddClass(100, 1001, 1, dayOffset: -2, startHour: 10, status: "Completed");
            h.Report(notHeld, ClassReportStatus.NotConducted);
            h.AddClass(100, 1001, 1, dayOffset: 1, startHour: 10);                       // scheduled
            h.AddClass(100, 1002, 1, dayOffset: 2, startHour: 10);                       // scheduled
            h.AddClass(100, 1002, 1, dayOffset: 4, startHour: 10, status: "Cancelled");   // ignored
            h.AddClass(100, 1002, 1, dayOffset: 5, startHour: 10, type: "Revision");      // ignored

            var s = await h.Service().GetPlanSummaryAsync(Mentor1, 10, 100);

            Assert.Equal(3, s.TotalModules);
            Assert.Equal(6, s.TotalPlannedClasses);
            Assert.Equal(1, s.ModulesWithoutPlan);
            Assert.Equal(2, s.ScheduledClasses);
            Assert.Equal(1, s.CompletedClasses);
            Assert.Equal(3, s.RemainingUnscheduledClasses); // 1001: 4-1-1 = 2, 1002: 2-1 = 1
            Assert.Equal(50m, s.SchedulingPercentage);       // (2 + 1) / 6
            Assert.Equal(90, s.DeliveredMinutes);
            Assert.Equal(360, s.EstimatedMinutes);
            Assert.Equal(0, s.VerifiedMinutes); // no checked-out sessions yet
            Assert.NotNull(s.CompletionPercentage);

            var basics = s.Modules.Single(m => m.ModuleId == 1001);
            Assert.Equal(PlanModuleStatus.InProgress, basics.Status);
            Assert.Equal(PlanModuleStatus.Scheduled, s.Modules.Single(m => m.ModuleId == 1002).Status);
            Assert.Equal(PlanModuleStatus.NotStarted, s.Modules.Single(m => m.ModuleId == 1003).Status);
        }

        [Fact]
        public async Task Summary_without_a_batch_has_no_completion_percentage()
        {
            var h = new H();
            var s = await h.Service().GetPlanSummaryAsync(OrgAdmin1, 10, null);
            Assert.Null(s.CompletionPercentage);
            Assert.Equal(0m, s.SchedulingPercentage);
            Assert.Equal(6, s.RemainingUnscheduledClasses);
        }

        [Fact]
        public async Task Summary_is_limited_to_the_callers_batches_and_organization()
        {
            var h = new H();
            h.AddClass(101, 1001, 2, dayOffset: 1, startHour: 10); // mentor 2's batch

            var mine = await h.Service().GetPlanSummaryAsync(Mentor1, 10, null);
            Assert.Equal(0, mine.ScheduledClasses);
            Assert.Equal(404, (await Fails(() => h.Service().GetPlanSummaryAsync(Mentor1, 10, 101))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Service().GetPlanSummaryAsync(OrgAdmin2, 10, null))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Service().GetPlanSummaryAsync(Student501, 10, null))).StatusCode);
        }
    }
}
