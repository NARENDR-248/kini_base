using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.ModuleProgress;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Institute oversight of teaching: overview and workload figures, flagged-session decisions, time corrections,
    /// additional work and mentor availability for a day. "Now" is Wednesday 2026-12-09 12:00 institute time, which
    /// is UTC+5:30 here so local/UTC mix-ups fail. Org 1 has mentors 1 and 2; org 2 is another institute.
    /// </summary>
    public class TeachingReviewTests
    {
        private static readonly TimeZoneInfo India = TimeZoneInfo.CreateCustomTimeZone("test-ist", TimeSpan.FromMinutes(330), "IST", "IST");

        private sealed class Clock : TimeProvider
        {
            public override DateTimeOffset GetUtcNow() => new(new DateTime(2026, 12, 9, 6, 30, 0), TimeSpan.Zero);
            public override TimeZoneInfo LocalTimeZone => India;
        }

        private static readonly ProgressActor Admin1 = new(ProgressActorKind.OrganizationAdmin, 1, "OrganizationAdmin:1");
        private static readonly ProgressActor Hr1 = new(ProgressActorKind.Staff, 1, "User:7");
        private static readonly ProgressActor Admin2 = new(ProgressActorKind.OrganizationAdmin, 2, "OrganizationAdmin:2");
        private static readonly ProgressActor Mentor1 = new(ProgressActorKind.Mentor, 1, "Mentor:1", MentorId: 1);
        private static readonly ProgressActor Mentor2 = new(ProgressActorKind.Mentor, 1, "Mentor:2", MentorId: 2);
        private static readonly ProgressActor Student = new(ProgressActorKind.Student, 1, "Student:5", StudentId: 5);

        private static DateTime Utc(int day, int localHour, int localMinute) =>
            new DateTime(2026, 12, day, localHour, localMinute, 0).AddMinutes(-330);

        /// <summary>
        /// Monday 7 Dec, mentor 1: 500 (10:00–11:00) verified 60 min; 501 (12:00–13:00) flagged, 20 min;
        /// 502 (15:00–16:00) reported without check-in; 503 (17:00–18:00) never started = missed.
        /// Tuesday: 504 cancelled. Friday 11 Dec: 505 upcoming. Mentor 2, Monday: 510 not conducted.
        /// </summary>
        private sealed class H
        {
            private readonly string _name = Guid.NewGuid().ToString();
            public ApplicationDbContext Db() => new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(_name).Options);
            public TeachingReviewService Service() => new(Db(), new Clock());

            public H()
            {
                using var db = Db();
                foreach (var org in new[] { 1, 2 })
                {
                    db.Organizations.Add(new Organization { OrganizationId = org, OrganizationName = $"Org {org}", Email = $"o{org}@test", Phone = $"{org}", Industry = "Edu", Country = "IN", Website = "x" });
                    db.Courses.Add(new Course { CourseId = org * 10, OrganizationId = org, CourseName = $"Course {org}", CourseCode = $"C{org}", Duration = "3m", Level = "x", Price = 1, Status = true });
                }
                Mentor M(int id, int org, string name) => new() { MentorId = id, OrganizationId = org, FirstName = name, LastName = "T", Email = $"m{id}@test" };
                db.Mentors.AddRange(M(1, 1, "Asha"), M(2, 1, "Ben"), M(3, 2, "Other"));
                Batch B(int id, int org, int mentor) => new()
                {
                    BatchId = id, OrganizationId = org, CourseId = org * 10, MentorId = mentor, BatchName = $"Batch {id}", Capacity = 30,
                    Status = BatchStatus.Active, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2027, 2, 1),
                };
                db.Batches.AddRange(B(100, 1, 1), B(101, 1, 2), B(200, 2, 3));
                db.CourseModules.Add(new CourseModule { ModuleId = 1001, CourseId = 10, ModuleNumber = 1, ModuleName = "Basics" });

                LiveClass C(int id, int day, int hour, string status, int batch = 100, int mentor = 1) => new()
                {
                    LiveClassId = id, ClassTitle = $"Class {id}", CourseId = batch == 200 ? 20 : 10, BatchId = batch, MentorId = mentor, ModuleId = 1001,
                    ScheduledDate = new DateTime(2026, 12, day), StartTime = TimeSpan.FromHours(hour), EndTime = TimeSpan.FromHours(hour + 1),
                    MeetingPlatform = "Google Meet", Status = status,
                };
                db.LiveClasses.AddRange(C(500, 7, 10, "Completed"), C(501, 7, 12, "Completed"), C(502, 7, 15, "Completed"), C(503, 7, 17, "Scheduled"),
                    C(504, 8, 10, "Cancelled"), C(505, 11, 10, "Scheduled"), C(510, 7, 10, "Completed", 101, 2), C(600, 7, 10, "Completed", 200, 3));

                ClassCompletionReport R(int cls, string status, int batch = 100, int mentor = 1) => new()
                {
                    LiveClassId = cls, BatchId = batch, OrganizationId = 1, ModuleId = 1001, MentorId = mentor, Status = status, SubmittedBy = "seed",
                };
                db.ClassCompletionReports.AddRange(R(500, ClassReportStatus.FullyCompleted), R(501, ClassReportStatus.PartiallyCompleted),
                    R(502, ClassReportStatus.FullyCompleted), R(510, ClassReportStatus.NotConducted, 101, 2));

                ClassSession S(int id, int cls, DateTime start, int minutes, string verification, string? flags, int org = 1, int mentor = 1) => new()
                {
                    ClassSessionId = id, OrganizationId = org, LiveClassId = cls, MentorId = mentor, Status = ClassSessionStatus.Ended, Verification = verification,
                    Flags = flags, StartedAtUtc = start, EndedAtUtc = start.AddMinutes(minutes), ScheduledMinutes = 60, ActualMinutes = minutes,
                    CreditedMinutes = minutes, StartedBy = "seed",
                };
                db.ClassSessions.AddRange(S(1, 500, Utc(7, 10, 0), 60, SessionVerification.Verified, null),
                    S(2, 501, Utc(7, 12, 0), 20, SessionVerification.Flagged, SessionFlags.ShortClass),
                    S(9, 600, Utc(7, 10, 0), 60, SessionVerification.Flagged, SessionFlags.LateStart, 2, 3));

                // Mentor 1 is free on Mondays 09:00–12:00; mentor 2 has set nothing.
                db.MentorAvailabilitySlots.Add(new MentorAvailabilitySlot { OrganizationId = 1, MentorId = 1, DayOfWeek = 1, StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(12), Kind = AvailabilitySlotKind.Available });
                db.SaveChanges();
            }
        }

        private static readonly ReviewDecisionDto Approve = new() { Approve = true };
        private static ReviewDecisionDto Reject(string? note = "Not enough evidence") => new() { Approve = false, Note = note };
        private static CreateSessionCorrectionDto Times(string start, string end) => new() { Start = start, End = end, Reason = "Forgot to check in" };
        private static Task<InstituteOverviewDto> Week(H h, ProgressActor? actor = null, int? mentorId = null, int? batchId = null) =>
            h.Service().OverviewAsync(actor ?? Admin1, "2026-12-07", "2026-12-13", mentorId, null, batchId);
        private static async Task<ModuleProgressException> Fails(Func<Task> action) => await Assert.ThrowsAsync<ModuleProgressException>(action);

        // ── Overview ─────────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Overview_counts_outcomes_and_only_verified_teaching_time()
        {
            var o = await Week(new H());
            Assert.Equal((3, 2, 1, 1, 0), (o.Completed, o.Missed, o.Cancelled, o.Upcoming, o.InProgress));
            Assert.Equal((60, 1), (o.VerifiedMinutes, o.PendingReviews));
            Assert.DoesNotContain(o.Classes, c => c.LiveClassId == 600); // other institute

            var asha = o.Mentors.Single(m => m.MentorId == 1);
            Assert.Equal((3, 1, 1, 1), (asha.CompletedClasses, asha.MissedClasses, asha.CancelledClasses, asha.UpcomingClasses));
            Assert.Equal((80, 60, 20, 60), (asha.ActualMinutes, asha.VerifiedMinutes, asha.UnverifiedMinutes, asha.TotalApprovedMinutes));
            Assert.Equal(300, asha.ScheduledMinutes); // five classes, the cancelled one left out
            Assert.Equal(new[] { 1, 2 }, o.Mentors.Select(m => m.MentorId).ToArray());

            Assert.Equal(new[] { 2 }, (await Week(new H(), batchId: 101)).Mentors.Select(m => m.MentorId).ToArray());
        }

        [Fact]
        public async Task Institute_views_and_decisions_are_closed_to_mentors_and_students()
        {
            var h = new H();
            foreach (var actor in new[] { Mentor1, Student })
            {
                Assert.Equal(403, (await Fails(() => Week(h, actor))).StatusCode);
                Assert.Equal(403, (await Fails(() => h.Service().QueueAsync(actor))).StatusCode);
                Assert.Equal(403, (await Fails(() => h.Service().MentorDayAsync(actor, "2026-12-07", null, null))).StatusCode);
                Assert.Equal(403, (await Fails(() => h.Service().ReviewSessionAsync(actor, 2, Approve))).StatusCode);
                Assert.Equal(403, (await Fails(() => h.Service().ReviewCorrectionAsync(actor, 1, Approve))).StatusCode);
                Assert.Equal(403, (await Fails(() => h.Service().ReviewWorkLogAsync(actor, 1, Approve))).StatusCode);
            }
            Assert.Equal(403, (await Fails(() => h.Service().MyWorkLogsAsync(Student, "2026-12-01", "2026-12-31"))).StatusCode);
            Assert.Equal("INVALID_RANGE", (await Fails(() => h.Service().OverviewAsync(Admin1, "2026-01-01", "2026-12-31", null, null, null))).Code);
        }

        // ── Flagged sessions ─────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task A_flagged_session_counts_after_approval_and_the_decision_is_audited()
        {
            var h = new H();
            Assert.Equal(2, Assert.Single((await h.Service().QueueAsync(Hr1)).Sessions).ClassSessionId);
            Assert.Equal("INVALID_MINUTES", (await Fails(() => h.Service().ReviewSessionAsync(Hr1, 2, new ReviewDecisionDto { Approve = true, CreditedMinutes = 21 }))).Code);

            await h.Service().ReviewSessionAsync(Hr1, 2, new ReviewDecisionDto { Approve = true, CreditedMinutes = 15, Note = "Ended early, agreed" });
            Assert.Equal(75, (await Week(h)).VerifiedMinutes);
            Assert.Empty((await h.Service().QueueAsync(Admin1)).Sessions);
            await using var db = h.Db();
            var audit = Assert.Single(db.ModuleProgressAuditLogs);
            Assert.Equal(("ClassSession", 2, "Verified", "User:7", 1), (audit.EntityType, audit.EntityId, audit.Action, audit.Actor, audit.OrganizationId));
        }

        [Fact]
        public async Task Rejecting_needs_a_note_and_other_institutes_cannot_decide()
        {
            var h = new H();
            Assert.Equal("NOTE_REQUIRED", (await Fails(() => h.Service().ReviewSessionAsync(Admin1, 2, Reject(null)))).Code);
            Assert.Equal(404, (await Fails(() => h.Service().ReviewSessionAsync(Admin2, 2, Approve))).StatusCode);
            await h.Service().ReviewSessionAsync(Admin1, 2, Reject());
            var o = await Week(h);
            Assert.Equal((60, 0), (o.VerifiedMinutes, o.Mentors.Single(m => m.MentorId == 1).UnverifiedMinutes));
        }

        [Fact]
        public async Task A_running_class_cannot_be_reviewed()
        {
            var h = new H();
            await using (var db = h.Db())
            {
                db.ClassSessions.Single(s => s.ClassSessionId == 2).Status = ClassSessionStatus.MissedCheckout;
                db.SaveChanges();
            }
            Assert.Equal("NOT_ENDED", (await Fails(() => h.Service().ReviewSessionAsync(Admin1, 2, Approve))).Code);
        }

        // ── Corrections ──────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task An_approved_correction_replaces_the_times_and_keeps_the_originals()
        {
            var h = new H();
            var request = await h.Service().RequestCorrectionAsync(Mentor1, 501, Times("12:00", "12:55"));
            Assert.Equal((Utc(7, 12, 0), 55, ReviewStatus.Pending), (request.RequestedStartUtc, request.RequestedMinutes, request.Status));
            Assert.Equal(60, (await Week(h)).VerifiedMinutes); // nothing changes before approval
            Assert.Equal("CORRECTION_PENDING", (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 501, Times("12:00", "12:50")))).Code);

            await h.Service().ReviewCorrectionAsync(Admin1, request.CorrectionId, Approve);
            Assert.Equal(115, (await Week(h)).VerifiedMinutes);
            var mine = Assert.Single(await h.Service().MyCorrectionsAsync(Mentor1));
            Assert.Equal((ReviewStatus.Approved, Utc(7, 12, 20)), (mine.Status, mine.RecordedEndUtc!.Value));
            Assert.Equal("ALREADY_DECIDED", (await Fails(() => h.Service().ReviewCorrectionAsync(Hr1, request.CorrectionId, Reject()))).Code);
        }

        [Fact]
        public async Task A_reported_class_without_check_in_gets_a_session_when_approved()
        {
            var h = new H();
            var request = await h.Service().RequestCorrectionAsync(Mentor1, 502, Times("15:00", "17:00"));
            Assert.Null(request.RecordedStartUtc);
            await h.Service().ReviewCorrectionAsync(Admin1, request.CorrectionId, Approve);
            await using var db = h.Db();
            var s = db.ClassSessions.Single(x => x.LiveClassId == 502);
            Assert.Equal((120, 75, SessionVerification.Verified), (s.ActualMinutes ?? 0, s.CreditedMinutes, s.Verification)); // 60 + 15 overtime
        }

        [Fact]
        public async Task Corrections_are_limited_to_own_held_classes_and_never_overlap()
        {
            var h = new H();
            Assert.Equal(403, (await Fails(() => h.Service().RequestCorrectionAsync(Mentor2, 501, Times("12:00", "12:55")))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 600, Times("12:00", "12:55")))).StatusCode);
            Assert.Equal("NOT_HELD", (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 503, Times("17:00", "18:00")))).Code);
            Assert.Equal("CLASS_CANCELLED", (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 504, Times("10:00", "11:00")))).Code);
            Assert.Equal("IN_FUTURE", (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 505, Times("10:00", "11:00")))).Code);
            Assert.Equal("OVERLAPS_SESSION", (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 501, Times("10:30", "12:30")))).Code);
            Assert.Equal("INVALID_TIME", (await Fails(() => h.Service().RequestCorrectionAsync(Mentor1, 501, Times("12:30", "12:00")))).Code);

            var request = await h.Service().RequestCorrectionAsync(Mentor1, 501, Times("12:00", "12:55"));
            Assert.Equal(404, (await Fails(() => h.Service().ReviewCorrectionAsync(Admin2, request.CorrectionId, Approve))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Service().WithdrawCorrectionAsync(Mentor2, request.CorrectionId))).StatusCode);
            await h.Service().WithdrawCorrectionAsync(Mentor1, request.CorrectionId);
            Assert.Equal("ALREADY_DECIDED", (await Fails(() => h.Service().ReviewCorrectionAsync(Admin1, request.CorrectionId, Approve))).Code);
        }

        // ── Additional work ──────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Additional_work_counts_only_once_approved()
        {
            var h = new H();
            CreateWorkLogDto Work(string activity = "AssessmentEvaluation", string date = "2026-12-08", int minutes = 90) =>
                new() { Activity = activity, Date = date, Minutes = minutes, Description = "Marked module 1 tests" };
            Assert.Equal("IN_FUTURE", (await Fails(() => h.Service().AddWorkLogAsync(Mentor1, Work(date: "2026-12-10")))).Code);
            Assert.Equal("INVALID_ACTIVITY", (await Fails(() => h.Service().AddWorkLogAsync(Mentor1, Work("Lunch")))).Code);
            Assert.Equal("INVALID_MINUTES", (await Fails(() => h.Service().AddWorkLogAsync(Mentor1, Work(minutes: 0)))).Code);
            Assert.Equal(403, (await Fails(() => h.Service().AddWorkLogAsync(Admin1, Work()))).StatusCode);

            var log = await h.Service().AddWorkLogAsync(Mentor1, Work());
            var other = await h.Service().AddWorkLogAsync(Mentor1, Work("ContentPreparation", minutes: 30));
            Assert.Equal(60, (await Week(h, mentorId: 1)).Mentors.Single().TotalApprovedMinutes);
            Assert.Equal(404, (await Fails(() => h.Service().ReviewWorkLogAsync(Admin2, log.WorkLogId, Approve))).StatusCode);

            await h.Service().ReviewWorkLogAsync(Hr1, log.WorkLogId, Approve);
            await h.Service().ReviewWorkLogAsync(Hr1, other.WorkLogId, Reject());
            var row = (await Week(h, mentorId: 1)).Mentors.Single();
            Assert.Equal((90, 0, 60, 150), (row.AssessmentMinutes, row.PreparationMinutes, row.VerifiedMinutes, row.TotalApprovedMinutes));
            Assert.Equal("ALREADY_DECIDED", (await Fails(() => h.Service().WithdrawWorkLogAsync(Mentor1, log.WorkLogId))).Code);

            // Additional work isn't linked to a batch, so a batch report leaves it out and says so.
            var batch = await Week(h, batchId: 100);
            Assert.False(batch.IncludesAdditionalWork);
            Assert.Equal(60, batch.Mentors.Single().TotalApprovedMinutes);
            Assert.Empty(await h.Service().MyWorkLogsAsync(Mentor2, "2026-12-01", "2026-12-31"));
        }

        // ── Availability ─────────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Mentor_day_shows_who_is_free_at_a_time()
        {
            var h = new H();
            var day = await h.Service().MentorDayAsync(Admin1, "2026-12-07", "09:00", "10:00");
            Assert.Equal(new[] { 1, 2 }, day.Mentors.Select(m => m.MentorId).ToArray());
            Assert.True(day.Mentors[0].FreeForTime);
            Assert.Equal(4, day.Mentors[0].Classes.Count);
            Assert.False(day.Mentors[1].HasAvailability);
            Assert.False(day.Mentors[1].FreeForTime);

            Assert.False((await h.Service().MentorDayAsync(Admin1, "2026-12-07", "10:30", "11:30")).Mentors[0].FreeForTime); // teaching 10–11
            Assert.Null((await h.Service().MentorDayAsync(Admin1, "2026-12-07", null, null)).Mentors[0].FreeForTime);
        }
    }
}
