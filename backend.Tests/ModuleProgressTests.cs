using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Moq;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CourseSyllabus;
using TalentSphereAPI.DTOs.LiveClass;
using TalentSphereAPI.DTOs.ModuleProgress;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Providers;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.Interview;
using TalentSphereAPI.Services.ModuleProgress;
using TalentSphereAPI.Services.Tenancy;
using Xunit;

namespace TalentSphereAPI.Tests
{
    /// <summary>
    /// Module-based course completion: syllabus versions, scheduling rules, class completion reports, and
    /// curriculum / mentor / student progress. Data: org 1 course 10 has modules 1001 (topics 2001*, 2002*,
    /// 2003 optional), 1002 (2004*) and 1003 (no topics); * = mandatory. Batches 100 (mentor 1) and 101
    /// (mentor 2) both teach course 10; batch 102 teaches course 11, which has no syllabus; org 2 has course 20,
    /// batch 200 and mentor 3. "Now" is 2026-12-06 12:00.
    /// </summary>
    public class ModuleProgressTests
    {
        // ── Harness ──────────────────────────────────────────────────────────────────────────────

        private sealed class FixedTime : TimeProvider
        {
            private readonly DateTimeOffset _now;
            public FixedTime(DateTime local) => _now = new DateTimeOffset(local, TimeSpan.Zero);
            public override DateTimeOffset GetUtcNow() => _now;
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        }

        private sealed class Tenant : ITenantContext
        {
            public Tenant(int org) => OrganizationId = org;
            public int OrganizationId { get; }
        }

        /// <summary>Runs an action once, the first time a context starts saving (to interleave two requests).</summary>
        private sealed class BeforeSave : SaveChangesInterceptor
        {
            private Func<Task>? _action;
            public BeforeSave(Func<Task> action) => _action = action;
            public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
            {
                var action = Interlocked.Exchange(ref _action, null);
                if (action != null) await action();
                return result;
            }
        }

        private sealed class H
        {
            private readonly string _name = Guid.NewGuid().ToString();
            public readonly FixedTime Time = new(new DateTime(2026, 12, 6, 12, 0, 0));
            private int _nextClass = 7000;

            public static readonly ProgressActor OrgAdmin1 = new(ProgressActorKind.OrganizationAdmin, 1, "OrganizationAdmin:1");
            public static readonly ProgressActor OrgAdmin2 = new(ProgressActorKind.OrganizationAdmin, 2, "OrganizationAdmin:2");
            public static readonly ProgressActor Staff1 = new(ProgressActorKind.Staff, 1, "User:77");
            public static readonly ProgressActor Mentor1 = new(ProgressActorKind.Mentor, 1, "Mentor:1", MentorId: 1);
            public static readonly ProgressActor Mentor2 = new(ProgressActorKind.Mentor, 1, "Mentor:2", MentorId: 2);
            public static readonly ProgressActor Mentor3 = new(ProgressActorKind.Mentor, 2, "Mentor:3", MentorId: 3);
            public static readonly ProgressActor Student501 = new(ProgressActorKind.Student, 1, "Student:501", StudentId: 501);
            public static readonly ProgressActor Student502 = new(ProgressActorKind.Student, 1, "Student:502", StudentId: 502);

            public DbContextOptions<ApplicationDbContext> Options(params IInterceptor[] interceptors) =>
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseInMemoryDatabase(_name)
                    .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                    .AddInterceptors(interceptors)
                    .Options;

            public ApplicationDbContext Db(params IInterceptor[] interceptors) => new(Options(interceptors));

            public ModuleProgressService Progress(ApplicationDbContext? db = null) => new(db ?? Db(), Time);
            public SyllabusVersionService Versions(ApplicationDbContext? db = null) => new(db ?? Db());

            public H()
            {
                using var db = Db();
                db.Organizations.AddRange(
                    new Organization { OrganizationId = 1, OrganizationName = "KINI", Email = "o1@test", Phone = "1", Industry = "Edu", Country = "IN", Website = "x" },
                    new Organization { OrganizationId = 2, OrganizationName = "Other", Email = "o2@test", Phone = "2", Industry = "Edu", Country = "IN", Website = "y" });
                Course C(int id, int org) => new() { CourseId = id, OrganizationId = org, CourseName = $"Course {id}", CourseCode = $"C{id}", Duration = "3m", Level = "x", Price = 1, Status = true };
                db.Courses.AddRange(C(10, 1), C(11, 1), C(20, 2));
                db.Employees.AddRange(
                    new Employee { EmployeeId = 11, OrganizationId = 1, UserId = 9001, FirstName = "E11", Email = "e11@test" },
                    new Employee { EmployeeId = 12, OrganizationId = 1, UserId = 9002, FirstName = "E12", Email = "e12@test" },
                    new Employee { EmployeeId = 13, OrganizationId = 2, UserId = 9003, FirstName = "E13", Email = "e13@test" });
                db.Mentors.AddRange(
                    new Mentor { MentorId = 1, OrganizationId = 1, EmployeeId = 11, FirstName = "Asha", LastName = "Rao", Email = "m1@test" },
                    new Mentor { MentorId = 2, OrganizationId = 1, EmployeeId = 12, FirstName = "Ben", LastName = "Lee", Email = "m2@test" },
                    new Mentor { MentorId = 3, OrganizationId = 2, EmployeeId = 13, FirstName = "Cy", LastName = "Do", Email = "m3@test" });
                Batch B(int id, int org, int course, int mentor) => new()
                {
                    BatchId = id, OrganizationId = org, CourseId = course, MentorId = mentor, BatchName = $"Batch {id}", Capacity = 30,
                    Status = BatchStatus.Active, StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2027, 2, 1),
                };
                db.Batches.AddRange(B(100, 1, 10, 1), B(101, 1, 10, 2), B(102, 1, 11, 1), B(200, 2, 20, 3));
                Student S(int id, int org, int course, int batch) => new()
                {
                    StudentId = id, OrganizationId = org, CourseId = course, BatchId = batch, FirstName = $"S{id}", LastName = "Test",
                    Email = $"s{id}@test", Phone = "9", PasswordHash = "x", Status = "Active",
                };
                db.Students.AddRange(S(501, 1, 10, 100), S(502, 1, 10, 100), S(503, 1, 10, 101), S(601, 2, 20, 200));

                CourseTopic T(int id, int number, bool mandatory = true) => new() { TopicId = id, TopicNumber = number, TopicName = $"Topic {id}", IsMandatory = mandatory };
                db.CourseModules.AddRange(
                    new CourseModule { ModuleId = 1001, CourseId = 10, ModuleNumber = 1, ModuleName = "Basics", Topics = { T(2001, 1), T(2002, 2), T(2003, 3, mandatory: false) } },
                    new CourseModule { ModuleId = 1002, CourseId = 10, ModuleNumber = 2, ModuleName = "Hooks", Topics = { T(2004, 1) } },
                    new CourseModule { ModuleId = 1003, CourseId = 10, ModuleNumber = 3, ModuleName = "Project" },
                    new CourseModule { ModuleId = 1009, CourseId = 20, ModuleNumber = 1, ModuleName = "Other", Topics = { T(2009, 1) } });
                db.CourseSyllabusVersions.AddRange(
                    new CourseSyllabusVersion
                    {
                        SyllabusVersionId = 301, CourseId = 10, OrganizationId = 1, VersionNumber = 1, Status = SyllabusVersionStatus.Published, CreatedBy = "seed",
                        Modules = { new() { ModuleId = 1001, SequenceNumber = 1 }, new() { ModuleId = 1002, SequenceNumber = 2 }, new() { ModuleId = 1003, SequenceNumber = 3 } },
                    },
                    new CourseSyllabusVersion
                    {
                        SyllabusVersionId = 309, CourseId = 20, OrganizationId = 2, VersionNumber = 1, Status = SyllabusVersionStatus.Published, CreatedBy = "seed",
                        Modules = { new() { ModuleId = 1009, SequenceNumber = 1 } },
                    });
                db.SaveChanges();
            }

            /// <summary>Adds a class (default: yesterday, ended) with Pending attendance rows for the batch's students.</summary>
            public int AddClass(int batchId, int moduleId, int mentorId, string type = "Regular", string status = "Completed", int dayOffset = -1, int startHour = 10)
            {
                using var db = Db();
                var batch = db.Batches.Single(b => b.BatchId == batchId);
                var id = ++_nextClass;
                db.LiveClasses.Add(new LiveClass
                {
                    LiveClassId = id, ClassTitle = $"Class {id}", CourseId = batch.CourseId, BatchId = batchId, MentorId = mentorId, ModuleId = moduleId,
                    ClassType = type, Status = status, MeetingPlatform = "Zoom", MeetingLink = "https://zoom.test/j/1",
                    ScheduledDate = new DateTime(2026, 12, 6).AddDays(dayOffset), StartTime = TimeSpan.FromHours(startHour), EndTime = TimeSpan.FromHours(startHour + 1),
                });
                foreach (var s in db.Students.Where(s => s.BatchId == batchId).ToList())
                    db.Attendances.Add(new Attendance { StudentId = s.StudentId, LiveClassId = id, Status = AttendanceStatus.Pending });
                db.SaveChanges();
                return id;
            }

            public void MarkAttendance(int liveClassId, int studentId, AttendanceStatus status)
            {
                using var db = Db();
                db.Attendances.Single(a => a.LiveClassId == liveClassId && a.StudentId == studentId).Status = status;
                db.SaveChanges();
            }

            public void AttendAll(int liveClassId)
            {
                using var db = Db();
                foreach (var a in db.Attendances.Where(a => a.LiveClassId == liveClassId)) a.Status = AttendanceStatus.Present;
                db.SaveChanges();
            }

            public Task<ClassReportDto> Report(int liveClassId, string status, ProgressActor? actor = null, params int[] topics) =>
                Progress().SubmitReportAsync(actor ?? Mentor1, liveClassId, new SubmitClassReportDto { Status = status, TopicIds = topics.ToList(), Remarks = "ok" });

            public LiveClassService LiveClasses(ApplicationDbContext? db = null)
            {
                db ??= Db();
                return new LiveClassService(db, Mock.Of<IAttendanceService>(), Mock.Of<INotificationService>(),
                    Mock.Of<IMeetingProviderFactory>(), Mock.Of<IAttendanceProcessor>(), Progress(db));
            }
        }

        private const string Fully = ClassReportStatus.FullyCompleted;
        private const string Partly = ClassReportStatus.PartiallyCompleted;
        private const string NotHeld = ClassReportStatus.NotConducted;

        private static async Task<ModuleProgressException> Fails(Func<Task> action) => await Assert.ThrowsAsync<ModuleProgressException>(action);

        private static async Task<BatchProgressDto> Batch(H h, int batchId) => await h.Progress().GetBatchProgressAsync(H.OrgAdmin1, batchId);

        private static string StatusOf(BatchProgressDto b, int moduleId) => b.Modules.Single(m => m.ModuleId == moduleId).Status;

        // ── Normal, partial and multi-class completion ───────────────────────────────────────────

        [Fact]
        public async Task Fully_completed_class_covering_all_mandatory_topics_completes_the_module()
        {
            var h = new H();
            var c = h.AddClass(100, 1002, 1);
            var report = await h.Report(c, Fully, null, 2004);

            Assert.Equal(ModuleDeliveryStatus.Completed, report.ModuleStatusAfter);
            var b = await Batch(h, 100);
            Assert.Equal(ModuleDeliveryStatus.Completed, StatusOf(b, 1002));
            Assert.Equal(1, b.CurriculumProgress.Completed);
            Assert.Equal(3, b.CurriculumProgress.Total);
            Assert.Equal(33.3m, b.CurriculumProgressPercentage);

            await using var db = h.Db();
            var completion = db.BatchModuleCompletions.Single(x => x.BatchId == 100 && x.ModuleId == 1002);
            Assert.True(completion.IsCompleted);
            Assert.Equal(1, completion.CompletedByMentorId);
            Assert.Equal(301, db.Batches.Single(x => x.BatchId == 100).SyllabusVersionId); // pinned by the first report
            Assert.Contains(db.ModuleProgressAuditLogs, a => a.Action == "StatusChanged" && a.EntityId == 1002);
        }

        [Fact]
        public async Task Partially_completed_class_keeps_the_module_in_progress_and_schedulable()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1);
            var report = await h.Report(c, Partly, null, 2001);

            Assert.Equal(ModuleDeliveryStatus.InProgress, report.ModuleStatusAfter);
            var b = await Batch(h, 100);
            Assert.Equal(0, b.CurriculumProgress.Completed);
            Assert.Equal(1, b.InProgressModules);

            var options = await h.Progress().GetModuleOptionsAsync(H.Mentor1, 100, "Regular");
            var module = Assert.Single(options.Modules, m => m.ModuleId == 1001);
            Assert.True(module.Topics.Single(t => t.TopicId == 2001).IsCovered);
            Assert.False(module.Topics.Single(t => t.TopicId == 2002).IsCovered);
        }

        [Fact]
        public async Task Several_classes_can_deliver_one_module_and_optional_topics_are_not_required()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1001, 1), Partly, null, 2001);
            await h.Report(h.AddClass(100, 1001, 1, startHour: 14), Fully, null, 2002);

            var b = await Batch(h, 100);
            var m = b.Modules.Single(x => x.ModuleId == 1001);
            Assert.Equal(ModuleDeliveryStatus.Completed, m.Status);
            Assert.Equal(2, m.ClassesHeld);
            Assert.Equal(2, m.RequiredTopics);
            Assert.Equal(2, m.CoveredTopics);
        }

        [Fact]
        public async Task Fully_completed_is_refused_while_mandatory_topics_are_missing_and_nothing_is_saved()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1);
            var ex = await Fails(() => h.Report(c, Fully, null, 2001, 2003));

            Assert.Equal(400, ex.StatusCode);
            Assert.Equal("MANDATORY_TOPICS_MISSING", ex.Code);
            Assert.Contains("Topic 2002", ex.Message);
            await using var db = h.Db();
            Assert.Empty(db.ClassCompletionReports);
            Assert.Empty(db.BatchModuleCompletions);
        }

        [Fact]
        public async Task A_module_without_topics_completes_with_a_fully_completed_report()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1003, 1), Fully);
            Assert.Equal(ModuleDeliveryStatus.Completed, StatusOf(await Batch(h, 100), 1003));
        }

        // ── Scheduling rules ─────────────────────────────────────────────────────────────────────

        [Fact]
        public async Task Completed_modules_are_excluded_from_regular_scheduling_but_offered_for_revision()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1002, 1), Fully, null, 2004);
            var progress = h.Progress();

            var regular = await progress.GetModuleOptionsAsync(H.Mentor1, 100, "Regular");
            Assert.DoesNotContain(regular.Modules, m => m.ModuleId == 1002);
            Assert.Equal(new[] { 1001, 1003 }, regular.Modules.Select(m => m.ModuleId));

            var revision = await progress.GetModuleOptionsAsync(H.Mentor1, 100, "Revision");
            Assert.Equal(new[] { 1002 }, revision.Modules.Select(m => m.ModuleId)); // pending modules cannot be revised

            var ex = await Fails(() => progress.ValidateScheduleAsync(H.Mentor1, 100, 10, 1002, null, "Regular"));
            Assert.Equal("MODULE_ALREADY_COMPLETED", ex.Code);
            Assert.Equal(1, await progress.ValidateScheduleAsync(H.Mentor1, 100, 10, 1002, 2004, "Revision"));

            var notStarted = await Fails(() => progress.ValidateScheduleAsync(H.Mentor1, 100, 10, 1001, null, "Revision"));
            Assert.Equal("MODULE_NOT_STARTED", notStarted.Code);
        }

        [Fact]
        public async Task Schedule_validation_rejects_bad_topics_types_and_modules_outside_the_syllabus()
        {
            var h = new H();
            var p = h.Progress();
            Assert.Equal("TOPIC_NOT_IN_MODULE", (await Fails(() => p.ValidateScheduleAsync(H.Mentor1, 100, 10, 1001, 2004, "Regular"))).Code);
            Assert.Equal("INVALID_CLASS_TYPE", (await Fails(() => p.ValidateScheduleAsync(H.Mentor1, 100, 10, 1001, null, "Workshop"))).Code);
            Assert.Equal("MODULE_NOT_IN_SYLLABUS", (await Fails(() => p.ValidateScheduleAsync(H.Mentor1, 100, 10, 1009, null, "Regular"))).Code);
            Assert.Equal("BATCH_COURSE_MISMATCH", (await Fails(() => p.ValidateScheduleAsync(H.Mentor1, 100, 20, 1001, null, "Regular"))).Code);
        }

        [Fact]
        public async Task Live_class_service_uses_the_module_mentor_and_enforces_the_rules_when_scheduling()
        {
            var h = new H();
            await h.Progress().AssignModuleMentorAsync(H.OrgAdmin1, 100, 1001, 2);
            var dto = new CreateLiveClassDto
            {
                ClassTitle = "Basics 1", CourseId = 10, BatchId = 100, ModuleId = 1001, TopicId = 2001, ClassType = "regular",
                ScheduledDate = new DateTime(2026, 12, 8), StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(10),
                MeetingPlatform = "Zoom", MeetingLink = "https://zoom.test/j/123",
            };

            // Mentor 1 teaches the batch but module 1001 is now Mentor 2's.
            var forbidden = await Fails(() => h.LiveClasses().CreateAsync(dto, H.Mentor1));
            Assert.Equal(403, forbidden.StatusCode);

            var created = await h.LiveClasses().CreateAsync(dto, H.Mentor2);
            Assert.Equal(2, created.MentorId);
            Assert.Equal("Regular", created.ClassType);
            Assert.Equal(2001, created.TopicId);

            // Organization admins may schedule any module; the class still goes to the module's mentor.
            dto.ScheduledDate = new DateTime(2026, 12, 9);
            Assert.Equal(2, (await h.LiveClasses().CreateAsync(dto, H.OrgAdmin1)).MentorId);

            // Another organization cannot see the batch at all.
            await Assert.ThrowsAsync<KeyNotFoundException>(() => h.LiveClasses().CreateAsync(dto, H.OrgAdmin2));
        }

        // ── Revision, cancellation, rescheduling ─────────────────────────────────────────────────

        [Fact]
        public async Task Revision_classes_never_change_curriculum_or_mentor_progress()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1001, 1), Partly, null, 2001);
            var before = await Batch(h, 100);

            var revision = h.AddClass(100, 1001, 1, type: "Revision", startHour: 15);
            var report = await h.Report(revision, Fully, null, 2001, 2002);

            Assert.Equal(ModuleDeliveryStatus.InProgress, report.ModuleStatusAfter);
            var after = await Batch(h, 100);
            Assert.Equal(before.CurriculumProgress.Percentage, after.CurriculumProgress.Percentage);
            Assert.Equal(ModuleDeliveryStatus.InProgress, StatusOf(after, 1001));
            Assert.Equal(1, after.Modules.Single(m => m.ModuleId == 1001).CoveredTopics); // only the Regular class counts
            var mentor = await h.Progress().GetMentorProgressAsync(H.Mentor1);
            Assert.Equal(0, mentor.CompletedModules);
        }

        [Fact]
        public async Task Cancelled_and_rescheduled_classes_do_not_change_progress_and_cancelled_classes_cannot_be_reported()
        {
            var h = new H();
            var future = h.AddClass(100, 1001, 1, status: "Scheduled", dayOffset: 2);
            var service = h.LiveClasses();

            var update = new UpdateLiveClassDto
            {
                ClassTitle = "Moved", CourseId = 10, BatchId = 100, ModuleId = 1001, ClassType = "Regular",
                ScheduledDate = new DateTime(2026, 12, 10), StartTime = TimeSpan.FromHours(9), EndTime = TimeSpan.FromHours(10),
                MeetingPlatform = "Zoom", MeetingLink = "https://zoom.test/j/1",
            };
            Assert.True(await service.UpdateAsync(future, update, H.Mentor1));
            Assert.True(await h.LiveClasses().CancelClassAsync(future, H.Mentor1));

            var b = await Batch(h, 100);
            Assert.All(b.Modules, m => Assert.Equal(ModuleDeliveryStatus.Pending, m.Status));
            Assert.Equal(0m, b.CurriculumProgressPercentage);

            var ex = await Fails(() => h.Report(future, Partly, null, 2001));
            Assert.Equal("CLASS_NOT_REPORTABLE", ex.Code);
        }

        [Fact]
        public async Task A_class_cannot_be_reported_before_it_starts()
        {
            var h = new H();
            var later = h.AddClass(100, 1001, 1, status: "Scheduled", dayOffset: 0, startHour: 15);
            var ex = await Fails(() => h.Report(later, Partly, null, 2001));
            Assert.Equal(409, ex.StatusCode);
            Assert.Equal("CLASS_NOT_REPORTABLE", ex.Code);
        }

        [Fact]
        public async Task Reported_classes_can_no_longer_be_changed_cancelled_or_deleted()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1, status: "Scheduled");
            await h.Report(c, Partly, null, 2001);
            Assert.Equal("CLASS_REPORTED", (await Fails(() => h.LiveClasses().CancelClassAsync(c, H.Mentor1))).Code);
            Assert.Equal("CLASS_REPORTED", (await Fails(() => h.LiveClasses().DeleteAsync(c, H.OrgAdmin1))).Code);
        }

        [Fact]
        public async Task Not_conducted_classes_record_no_topics_and_no_progress()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1);
            Assert.Equal("TOPICS_NOT_ALLOWED", (await Fails(() => h.Report(c, NotHeld, null, 2001))).Code);
            Assert.Equal("TOPICS_REQUIRED", (await Fails(() => h.Report(c, Partly))).Code);

            var report = await h.Report(c, NotHeld);
            Assert.Equal(ModuleDeliveryStatus.Pending, report.ModuleStatusAfter);
            Assert.Equal(0, (await Batch(h, 100)).CurriculumProgress.Completed);
        }

        // ── Duplicates and concurrency ───────────────────────────────────────────────────────────

        [Fact]
        public async Task A_second_report_for_the_same_class_is_rejected()
        {
            var h = new H();
            var c = h.AddClass(100, 1002, 1);
            await h.Report(c, Fully, null, 2004);
            var ex = await Fails(() => h.Report(c, Fully, null, 2004));
            Assert.Equal(409, ex.StatusCode);
            Assert.Equal("REPORT_ALREADY_SUBMITTED", ex.Code);
            await using var db = h.Db();
            Assert.Single(db.ClassCompletionReports);
        }

        [Fact]
        public async Task Concurrent_reports_for_the_same_module_cannot_both_win()
        {
            var h = new H();
            // Module row exists (an earlier partial class), as it does once delivery has started.
            await h.Report(h.AddClass(100, 1001, 1, startHour: 8), Partly, null, 2001);
            var first = h.AddClass(100, 1001, 1, startHour: 10);
            var second = h.AddClass(100, 1001, 1, startHour: 14);

            // Request A has read the module state; request B completes before A saves.
            ClassReportDto? fromB = null;
            var interleave = new BeforeSave(async () =>
            {
                fromB = await h.Progress().SubmitReportAsync(H.Mentor1, second, new SubmitClassReportDto { Status = Fully, TopicIds = { 2002 } });
            });
            var a = h.Progress(h.Db(interleave));
            var ex = await Fails(() => a.SubmitReportAsync(H.Mentor1, first, new SubmitClassReportDto { Status = Fully, TopicIds = { 2002 } }));

            Assert.Equal(409, ex.StatusCode);
            Assert.Equal("CONCURRENT_UPDATE", ex.Code);
            Assert.Equal(ModuleDeliveryStatus.Completed, fromB!.ModuleStatusAfter);
            await using var db = h.Db();
            Assert.Equal(2, db.ClassCompletionReports.Count()); // the 08:00 report and B's; A wrote nothing
            Assert.DoesNotContain(db.ClassCompletionReports, r => r.LiveClassId == first);
            Assert.Equal(ModuleDeliveryStatus.Completed, StatusOf(await Batch(h, 100), 1001));
        }

        [Fact]
        public async Task Completion_rows_use_an_optimistic_concurrency_token()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1001, 1), Partly, null, 2001);
            await using var a = h.Db();
            await using var b = h.Db();
            var rowA = a.BatchModuleCompletions.Single();
            var rowB = b.BatchModuleCompletions.Single();
            rowA.ConcurrencyVersion++;
            rowA.Status = ModuleDeliveryStatus.Completed;
            await a.SaveChangesAsync();
            rowB.ConcurrencyVersion++;
            rowB.Status = ModuleDeliveryStatus.InProgress;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync());
        }

        // ── Batches, mentors, students ───────────────────────────────────────────────────────────

        [Fact]
        public async Task Batches_of_the_same_course_progress_independently()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1002, 1), Fully, null, 2004);

            Assert.Equal(33.3m, (await Batch(h, 100)).CurriculumProgressPercentage);
            var other = await Batch(h, 101);
            Assert.Equal(0m, other.CurriculumProgressPercentage);
            Assert.Equal(ModuleDeliveryStatus.Pending, StatusOf(other, 1002));
            Assert.Contains((await h.Progress().GetModuleOptionsAsync(H.Mentor2, 101, "Regular")).Modules, m => m.ModuleId == 1002);
        }

        [Fact]
        public async Task Mentor_reassignment_moves_the_module_and_its_credit_to_the_new_mentor()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1002, 1), Fully, null, 2004);
            var before = await h.Progress().GetMentorProgressAsync(H.Mentor1);
            Assert.Equal(3, before.AssignedModules);
            Assert.Equal(1, before.CompletedModules);

            await h.Progress().AssignModuleMentorAsync(H.OrgAdmin1, 100, 1002, 2);
            await h.Progress().AssignModuleMentorAsync(H.OrgAdmin1, 100, 1001, 2);

            var m1 = await h.Progress().GetMentorProgressAsync(H.Mentor1);
            Assert.Equal(1, m1.AssignedModules); // only 1003 left
            Assert.Equal(0, m1.CompletedModules);
            var m2 = await h.Progress().GetMentorProgressAsync(H.Mentor2);
            Assert.Equal(5, m2.AssignedModules); // batch 101 (3) + 1001, 1002 of batch 100
            Assert.Equal(1, m2.CompletedModules);
            Assert.Equal(20m, m2.MentorProgressPercentage);

            Assert.DoesNotContain((await h.Progress().GetModuleOptionsAsync(H.Mentor1, 100, "Regular")).Modules, m => m.ModuleId == 1001);
            Assert.Equal(403, (await Fails(() => h.Progress().ValidateScheduleAsync(H.Mentor1, 100, 10, 1001, null, "Regular"))).StatusCode);

            await using var db = h.Db();
            Assert.Equal(2, db.ModuleProgressAuditLogs.Count(a => a.Action == "MentorAssigned"));
        }

        [Fact]
        public async Task Mentor_assignment_rejects_mentors_of_other_organizations_and_non_admins()
        {
            var h = new H();
            Assert.Equal("MENTOR_NOT_FOUND", (await Fails(() => h.Progress().AssignModuleMentorAsync(H.OrgAdmin1, 100, 1001, 3))).Code);
            Assert.Equal(403, (await Fails(() => h.Progress().AssignModuleMentorAsync(H.Mentor1, 100, 1001, 2))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Progress().AssignModuleMentorAsync(H.Staff1, 100, 1001, 2))).StatusCode);
        }

        [Fact]
        public async Task Absent_students_are_not_credited_until_they_attend_a_class_covering_the_topics()
        {
            var h = new H();
            var c = h.AddClass(100, 1002, 1);
            h.MarkAttendance(c, 501, AttendanceStatus.Present);
            h.MarkAttendance(c, 502, AttendanceStatus.Absent);
            await h.Report(c, Fully, null, 2004);

            var s501 = await h.Progress().GetStudentProgressAsync(H.Student501);
            var s502 = await h.Progress().GetStudentProgressAsync(H.Student502);
            Assert.Equal(33.3m, s501.CurriculumProgressPercentage);
            Assert.Equal(33.3m, s501.StudentProgressPercentage);
            Assert.Equal(33.3m, s502.CurriculumProgressPercentage);
            Assert.Equal(0m, s502.StudentProgressPercentage);
            Assert.Equal(new[] { "Topic 2004" }, s502.Modules.Single(m => m.ModuleId == 1002).MissingTopics);

            // A revision class makes up for it — without changing curriculum progress.
            var revision = h.AddClass(100, 1002, 1, type: "Revision", startHour: 15);
            h.MarkAttendance(revision, 502, AttendanceStatus.Late);
            await h.Report(revision, Partly, null, 2004);

            var again = await h.Progress().GetStudentProgressAsync(H.Student502);
            Assert.Equal(33.3m, again.StudentProgressPercentage);
            Assert.Equal(33.3m, again.CurriculumProgressPercentage);
            await using var db = h.Db();
            Assert.Equal(ModuleDeliveryStatus.Completed, db.StudentModuleProgresses.Single(p => p.StudentId == 502 && p.ModuleId == 1002).Status);
        }

        [Fact]
        public async Task Student_progress_needs_the_batch_to_complete_the_module_not_just_attendance()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1);
            h.AttendAll(c);
            await h.Report(c, Partly, null, 2001, 2002); // every mandatory topic taught, but not marked fully completed

            var s = await h.Progress().GetStudentProgressAsync(H.Student501);
            Assert.Equal(0m, s.StudentProgressPercentage);
            Assert.Equal(ModuleDeliveryStatus.InProgress, s.Modules.Single(m => m.ModuleId == 1001).MyStatus);
        }

        [Fact]
        public async Task Excused_and_left_early_do_not_count_as_attendance()
        {
            var h = new H();
            var c = h.AddClass(100, 1002, 1);
            h.MarkAttendance(c, 501, AttendanceStatus.Excused);
            h.MarkAttendance(c, 502, AttendanceStatus.LeftEarly);
            await h.Report(c, Fully, null, 2004);
            var b = await Batch(h, 100);
            Assert.All(b.Students, s => Assert.Equal(0, s.Progress.Completed));
            Assert.Equal(0m, b.AverageStudentProgress);
        }

        [Fact]
        public async Task Mentor_progress_lists_upcoming_classes_and_pending_reports()
        {
            var h = new H();
            var past = h.AddClass(100, 1001, 1, status: "Scheduled");
            var upcoming = h.AddClass(100, 1001, 1, status: "Scheduled", dayOffset: 1);
            var reported = h.AddClass(100, 1002, 1, startHour: 8);
            await h.Report(reported, Fully, null, 2004);

            var m = await h.Progress().GetMentorProgressAsync(H.Mentor1);
            Assert.Equal(new[] { past }, m.PendingReports.Select(p => p.LiveClassId));
            Assert.Contains(m.UpcomingClasses, u => u.LiveClassId == upcoming);
            Assert.Equal(33.3m, m.MentorProgressPercentage);
            Assert.Equal(1, m.CompletedModules);
            Assert.Equal(2, m.PendingModules);
        }

        [Fact]
        public async Task Report_attendance_counts_only_the_batch_active_students()
        {
            var h = new H();
            using (var db = h.Db())
            {
                // A removed and an inactive student still in the batch (attendance rows get created for them).
                db.Students.AddRange(
                    new Student { StudentId = 504, OrganizationId = 1, CourseId = 10, BatchId = 100, FirstName = "Gone", LastName = "Test", Email = "s504@test", Phone = "9", PasswordHash = "x", Status = "Active", IsDeleted = true },
                    new Student { StudentId = 505, OrganizationId = 1, CourseId = 10, BatchId = 100, FirstName = "Paused", LastName = "Test", Email = "s505@test", Phone = "9", PasswordHash = "x", Status = "Inactive" });
                db.SaveChanges();
            }
            var c = h.AddClass(100, 1001, 1);
            h.MarkAttendance(c, 501, AttendanceStatus.Present);
            h.MarkAttendance(c, 504, AttendanceStatus.Present);

            var attendance = (await h.Progress().GetReportContextAsync(H.Mentor1, c)).Attendance;
            Assert.Equal(2, attendance.Total);
            Assert.Equal(1, attendance.Present);
            Assert.Equal(1, attendance.Pending);

            await h.Report(c, Partly, null, 2001);
            Assert.Equal(2, (await h.Progress().GetReportContextAsync(H.Mentor1, c)).Report!.Attendance.Total);
        }

        [Fact]
        public void Stored_timestamps_are_returned_as_utc()
        {
            // MySQL hands DATETIME values back with Kind=Unspecified; they must serialize with "Z".
            var stored = new DateTime(2026, 12, 6, 8, 59, 1, DateTimeKind.Unspecified);
            var utc = ProgressTime.AsUtc(stored);
            Assert.Equal(DateTimeKind.Utc, utc.Kind);
            Assert.Equal(stored.Ticks, utc.Ticks);
            Assert.EndsWith("Z", System.Text.Json.JsonSerializer.Serialize(utc).Trim('"'));
            Assert.Null(ProgressTime.AsUtc((DateTime?)null));
        }

        // ── Authorization and isolation ──────────────────────────────────────────────────────────

        [Fact]
        public async Task Mentors_only_report_and_read_classes_they_teach()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1);
            Assert.Equal(404, (await Fails(() => h.Report(c, Partly, H.Mentor2, 2001))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Progress().GetReportContextAsync(H.Mentor2, c))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Progress().GetBatchProgressAsync(H.Mentor2, 100))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Report(c, Partly, H.Staff1, 2001))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Report(c, Partly, H.Student501, 2001))).StatusCode);

            // An organization admin may report on the mentor's behalf.
            Assert.Equal(ModuleDeliveryStatus.InProgress, (await h.Report(c, Partly, H.OrgAdmin1, 2001)).ModuleStatusAfter);
        }

        [Fact]
        public async Task Students_only_see_their_own_progress()
        {
            var h = new H();
            Assert.Equal(403, (await Fails(() => h.Progress().GetBatchProgressAsync(H.Student501, 100))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Progress().GetOrganizationProgressAsync(H.Student501, null))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Progress().GetModuleOptionsAsync(H.Student501, 100, "Regular"))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Progress().GetStudentProgressAsync(H.Mentor1))).StatusCode);
            var mine = await h.Progress().GetStudentProgressAsync(H.Student501);
            Assert.Equal(501, mine.StudentId);
            Assert.Equal(100, mine.BatchId);
        }

        [Fact]
        public async Task Organizations_never_see_or_change_each_others_data()
        {
            var h = new H();
            var c = h.AddClass(100, 1001, 1);
            var p = h.Progress();
            Assert.Equal(404, (await Fails(() => p.GetBatchProgressAsync(H.OrgAdmin2, 100))).StatusCode);
            Assert.Equal(404, (await Fails(() => p.GetReportContextAsync(H.OrgAdmin2, c))).StatusCode);
            Assert.Equal(404, (await Fails(() => p.SubmitReportAsync(H.Mentor3, c, new SubmitClassReportDto { Status = Partly, TopicIds = { 2001 } }))).StatusCode);
            Assert.Equal(404, (await Fails(() => p.ValidateScheduleAsync(H.Mentor3, 100, 10, 1001, null, "Regular"))).StatusCode);
            Assert.Equal(404, (await Fails(() => p.CloseBatchAsync(H.OrgAdmin2, 100, new CloseBatchDto { Force = true, Reason = "Not my batch at all" }))).StatusCode);
            Assert.Equal(404, (await Fails(() => h.Versions().ListAsync(H.OrgAdmin2, 10))).StatusCode);

            var org2 = await p.GetOrganizationProgressAsync(H.OrgAdmin2, null);
            Assert.Equal(new[] { 200 }, org2.Courses.SelectMany(x => x.Batches).Select(b => b.BatchId));

            // Live classes: org 2 cannot list, read, change, cancel or delete org 1's class.
            var (items, total) = await h.LiveClasses().GetAllAsync(new LiveClassQueryParameters { Page = 1, PageSize = 50 }, H.OrgAdmin2);
            Assert.Empty(items);
            Assert.Equal(0, total);
            Assert.Null(await h.LiveClasses().GetByIdAsync(c, H.OrgAdmin2));
            Assert.False(await h.LiveClasses().CancelClassAsync(c, H.OrgAdmin2));
            Assert.False(await h.LiveClasses().DeleteAsync(c, H.Mentor3));
            Assert.False(await h.LiveClasses().StartClassAsync(c, H.OrgAdmin2));
            Assert.Empty(await h.LiveClasses().GetTodaysClassesAsync(H.OrgAdmin2));
            await using var db = h.Db();
            Assert.Equal("Completed", db.LiveClasses.Single(x => x.LiveClassId == c).Status);
        }

        [Fact]
        public async Task Live_class_lists_are_scoped_to_the_callers_own_classes()
        {
            var h = new H();
            var b100 = h.AddClass(100, 1001, 1);
            var b101 = h.AddClass(101, 1001, 2);
            var query = new LiveClassQueryParameters { Page = 1, PageSize = 50 };

            var (admin, _) = await h.LiveClasses().GetAllAsync(query, H.OrgAdmin1);
            Assert.Equal(new[] { b100, b101 }.OrderBy(x => x), admin.Select(x => x.LiveClassId).OrderBy(x => x));
            var (mentor2, _) = await h.LiveClasses().GetAllAsync(query, H.Mentor2);
            Assert.Equal(new[] { b101 }, mentor2.Select(x => x.LiveClassId));
            var (student, _) = await h.LiveClasses().GetAllAsync(query, H.Student501);
            Assert.Equal(new[] { b100 }, student.Select(x => x.LiveClassId));

            // A mentor of the same organization who does not teach the class cannot change it.
            Assert.Equal(403, (await Fails(() => h.LiveClasses().CancelClassAsync(b100, H.Mentor2))).StatusCode);
        }

        [Fact]
        public async Task Progress_actor_resolver_derives_role_and_organization_from_the_token()
        {
            var h = new H();
            await using var db = h.Db();
            var resolver = new ProgressActorResolver(new InterviewAccessGuard(db), new OrganizationActorResolver(db));
            static ClaimsPrincipal User(string role, string id, string org) => new(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Role, role), new Claim(ClaimTypes.NameIdentifier, id), new Claim("OrganizationId", org),
            }, "test"));

            var mentor = await resolver.ResolveAsync(User("Mentor", "9001", "1"));
            Assert.Equal(ProgressActorKind.Mentor, mentor.Kind);
            Assert.Equal(1, mentor.MentorId);

            // A mentor token claiming another organization is refused.
            await Fails(() => resolver.ResolveAsync(User("Mentor", "9001", "2")));
            var admin = await resolver.ResolveAsync(User("OrganizationAdmin", "1", "1"));
            Assert.True(admin.IsOrganizationAdmin);
            await Fails(() => resolver.ResolveAsync(User("OrganizationAdmin", "1", "2")));
            Assert.Equal(403, (await Fails(() => resolver.ResolveAsync(User("SuperAdmin", "1", "1")))).StatusCode);
        }

        // ── Zero modules, 100 % and closing a batch ──────────────────────────────────────────────

        [Fact]
        public async Task A_course_without_an_approved_syllabus_has_zero_progress_and_cannot_be_scheduled()
        {
            var h = new H();
            var b = await Batch(h, 102);
            Assert.False(b.CurriculumProgress.HasModules);
            Assert.Equal(0m, b.CurriculumProgressPercentage);
            Assert.Null(b.SyllabusVersionId);
            Assert.False(b.IsCurriculumComplete);

            var options = await h.Progress().GetModuleOptionsAsync(H.Mentor1, 102, "Regular");
            Assert.Empty(options.Modules);
            Assert.NotNull(options.EmptyReason);
            Assert.Equal("NO_APPROVED_SYLLABUS", (await Fails(() => h.Progress().ValidateScheduleAsync(H.Mentor1, 102, 11, 1001, null, "Regular"))).Code);
            Assert.Equal("CURRICULUM_INCOMPLETE", (await Fails(() => h.Progress().CloseBatchAsync(H.OrgAdmin1, 102, new CloseBatchDto()))).Code);
        }

        [Fact]
        public async Task Delivering_every_module_reaches_100_percent_and_the_batch_can_be_closed()
        {
            var h = new H();
            var classes = new[] { h.AddClass(100, 1001, 1, startHour: 8), h.AddClass(100, 1002, 1, startHour: 10), h.AddClass(100, 1003, 1, startHour: 14) };
            foreach (var c in classes) h.MarkAttendance(c, 501, AttendanceStatus.Present);
            await h.Report(classes[0], Fully, null, 2001, 2002);
            Assert.Equal("CURRICULUM_INCOMPLETE", (await Fails(() => h.Progress().CloseBatchAsync(H.OrgAdmin1, 100, new CloseBatchDto()))).Code);
            await h.Report(classes[1], Fully, null, 2004);
            await h.Report(classes[2], Fully);

            var b = await Batch(h, 100);
            Assert.Equal(100m, b.CurriculumProgressPercentage);
            Assert.True(b.IsCurriculumComplete);
            Assert.Empty((await h.Progress().GetModuleOptionsAsync(H.Mentor1, 100, "Regular")).Modules);

            var s501 = await h.Progress().GetStudentProgressAsync(H.Student501);
            Assert.Equal(100m, s501.StudentProgressPercentage);
            Assert.True(s501.IsEnrollmentComplete);
            var m1 = await h.Progress().GetMentorProgressAsync(H.Mentor1);
            Assert.True(m1.IsAssignmentComplete);

            // Closing needs an org admin; not every student has to have completed (502 never attended).
            Assert.Equal(403, (await Fails(() => h.Progress().CloseBatchAsync(H.Mentor1, 100, new CloseBatchDto()))).StatusCode);
            var closed = await h.Progress().CloseBatchAsync(H.OrgAdmin1, 100, new CloseBatchDto());
            Assert.Equal("Completed", closed.BatchStatus);
            Assert.Equal(0m, closed.Students.Single(s => s.Id == 502).Progress.Percentage);
            Assert.Equal("BATCH_ALREADY_CLOSED", (await Fails(() => h.Progress().CloseBatchAsync(H.OrgAdmin1, 100, new CloseBatchDto()))).Code);
            Assert.Equal("BATCH_CLOSED", (await Fails(() => h.Progress().ValidateScheduleAsync(H.OrgAdmin1, 100, 10, 1002, null, "Revision"))).Code);
        }

        [Fact]
        public async Task A_batch_can_be_closed_early_only_with_a_reason()
        {
            var h = new H();
            Assert.Equal("REASON_REQUIRED", (await Fails(() => h.Progress().CloseBatchAsync(H.OrgAdmin1, 101, new CloseBatchDto { Force = true, Reason = "short" }))).Code);
            var closed = await h.Progress().CloseBatchAsync(H.OrgAdmin1, 101, new CloseBatchDto { Force = true, Reason = "Cohort merged into batch 100." });
            Assert.Equal("Completed", closed.BatchStatus);
            await using var db = h.Db();
            Assert.Contains(db.ModuleProgressAuditLogs, a => a.Action == "ClosedEarly" && a.EntityId == 101 && a.Details!.Contains("Cohort merged"));
        }

        [Fact]
        public async Task Organization_overview_reports_course_batch_mentor_and_student_progress()
        {
            var h = new H();
            var c = h.AddClass(100, 1002, 1);
            h.MarkAttendance(c, 501, AttendanceStatus.Present);
            await h.Report(c, Fully, null, 2004);

            var o = await h.Progress().GetOrganizationProgressAsync(H.OrgAdmin1, null);
            var course10 = o.Courses.Single(x => x.CourseId == 10);
            Assert.Equal(new[] { 100, 101 }, course10.Batches.Select(b => b.BatchId));
            Assert.Equal(16.7m, course10.AverageCurriculumProgress); // (33.3 + 0) / 2
            Assert.Equal(1, o.CompletedModules);
            Assert.Equal(5, o.PendingModules);
            Assert.Equal(16.7m, o.AverageMentorProgress); // mentor 1: 1/3, mentor 2: 0/3
            Assert.Equal(11.1m, o.AverageStudentProgress); // 33.3, 0, 0
            var batch100 = course10.Batches.Single(b => b.BatchId == 100);
            Assert.Equal(16.7m, batch100.AverageStudentProgress);
            Assert.Null(o.Courses.Single(x => x.CourseId == 11).AverageCurriculumProgress); // no modules → excluded from averages

            var filtered = await h.Progress().GetOrganizationProgressAsync(H.Staff1, 11);
            Assert.Equal(new[] { 11 }, filtered.Courses.Select(x => x.CourseId));
        }

        // ── Syllabus versions and the non-destructive syllabus save ──────────────────────────────

        [Fact]
        public async Task Syllabus_versions_follow_draft_approval_publish_and_pinned_batches_keep_theirs()
        {
            var h = new H();
            await h.Report(h.AddClass(100, 1002, 1), Fully, null, 2004); // pins batch 100 to version 1
            var versions = h.Versions();

            var draft = await versions.CreateDraftAsync(H.Mentor1, 10, new CreateSyllabusVersionDto { Notes = "Drop project" });
            Assert.Equal(2, draft.VersionNumber);
            Assert.Equal(SyllabusVersionStatus.Draft, draft.Status);
            Assert.Equal("OPEN_DRAFT_EXISTS", (await Fails(() => h.Versions().CreateDraftAsync(H.Mentor1, 10, new()))).Code);

            await h.Versions().UpdateDraftAsync(H.Mentor1, 10, draft.SyllabusVersionId, new UpdateSyllabusVersionDto { ModuleIds = { 1002, 1001 } });
            Assert.Equal("MODULE_NOT_IN_COURSE", (await Fails(() => h.Versions().UpdateDraftAsync(H.Mentor1, 10, draft.SyllabusVersionId, new UpdateSyllabusVersionDto { ModuleIds = { 1009 } }))).Code);
            await h.Versions().SubmitAsync(H.Mentor1, 10, draft.SyllabusVersionId);

            Assert.Equal(403, (await Fails(() => h.Versions().ApproveAsync(H.Mentor1, 10, draft.SyllabusVersionId))).StatusCode);
            Assert.Equal(403, (await Fails(() => h.Versions().ApproveAsync(H.Staff1, 10, draft.SyllabusVersionId))).StatusCode);
            var published = await h.Versions().ApproveAsync(H.OrgAdmin1, 10, draft.SyllabusVersionId);
            Assert.Equal(SyllabusVersionStatus.Published, published.Status);

            var list = await h.Versions().ListAsync(H.Mentor1, 10);
            Assert.Equal(SyllabusVersionStatus.Superseded, list.Single(v => v.VersionNumber == 1).Status);

            // Batch 100 was pinned to version 1 and keeps 3 modules; batch 101 (not pinned) follows version 2.
            Assert.Equal(3, (await Batch(h, 100)).CurriculumProgress.Total);
            var b101 = await Batch(h, 101);
            Assert.Equal(2, b101.SyllabusVersionNumber);
            Assert.Equal(new[] { 1002, 1001 }, b101.Modules.Select(m => m.ModuleId));

            // Moving batch 100 to version 2 keeps the completion of the shared module 1002.
            await h.Versions().AssignBatchVersionAsync(H.OrgAdmin1, 100, published.SyllabusVersionId);
            var moved = await Batch(h, 100);
            Assert.Equal(2, moved.CurriculumProgress.Total);
            Assert.Equal(50m, moved.CurriculumProgressPercentage);
            Assert.Equal(403, (await Fails(() => h.Versions().AssignBatchVersionAsync(H.Mentor1, 100, 301))).StatusCode);
            Assert.Equal("VERSION_NOT_PUBLISHED", (await Fails(() => h.Versions().AssignBatchVersionAsync(H.OrgAdmin1, 100, 301))).Code);
        }

        [Fact]
        public async Task Saving_the_syllabus_updates_in_place_and_archives_referenced_modules()
        {
            var h = new H();
            h.AddClass(100, 1003, 1); // module 1003 is referenced by a class
            await using var db = h.Db();
            var repo = new CourseSyllabusRepository(db, new Tenant(1));

            var saved = await repo.CreateOrReplaceAsync(10, new CreateCourseSyllabusDto
            {
                Modules =
                {
                    new CreateCourseModuleDto
                    {
                        ModuleNumber = 1, ModuleName = "Basics (renamed)", EstimatedDurationMinutes = 240,
                        Topics =
                        {
                            new CreateCourseTopicDto { TopicNumber = 1, TopicName = "Topic 2001" },
                            new CreateCourseTopicDto { TopicNumber = 2, TopicName = "Topic 2002", IsMandatory = false },
                            new CreateCourseTopicDto { TopicNumber = 4, TopicName = "Brand new" },
                        },
                    },
                    new CreateCourseModuleDto { ModuleNumber = 2, ModuleName = "Hooks", Topics = { new CreateCourseTopicDto { TopicNumber = 1, TopicName = "Topic 2004" } } },
                    new CreateCourseModuleDto { ModuleNumber = 4, ModuleName = "New module" },
                },
            });

            Assert.Equal(new[] { 1001, 1002 }, saved.Modules.Take(2).Select(m => m.ModuleId));
            Assert.Equal("Basics (renamed)", saved.Modules[0].ModuleName);
            Assert.Equal(240, saved.Modules[0].EstimatedDurationMinutes);
            Assert.Equal(new[] { 2001, 2002 }, saved.Modules[0].Topics.Take(2).Select(t => t.TopicId));
            Assert.False(saved.Modules[0].Topics[1].IsMandatory);
            Assert.DoesNotContain(saved.Modules[0].Topics, t => t.TopicId == 2003); // unreferenced → deleted
            Assert.DoesNotContain(saved.Modules, m => m.ModuleId == 1003); // hidden from the syllabus

            await using var check = h.Db();
            Assert.True(check.CourseModules.Single(m => m.ModuleId == 1003).IsArchived); // referenced → archived, not deleted
            Assert.False(check.CourseTopics.Any(t => t.TopicId == 2003));
            Assert.Equal(3, check.CourseModules.Count(m => m.CourseId == 10 && !m.IsArchived));
        }

        [Fact]
        public async Task The_first_saved_syllabus_becomes_version_one_published_only_for_organization_admins()
        {
            var h = new H();
            await using (var db = h.Db())
            {
                db.CourseModules.Add(new CourseModule { ModuleId = 1101, CourseId = 11, ModuleNumber = 1, ModuleName = "Intro" });
                await db.SaveChangesAsync();
            }

            await h.Versions().EnsureInitialVersionAsync(H.Mentor1, 11);
            var pending = Assert.Single(await h.Versions().ListAsync(H.OrgAdmin1, 11));
            Assert.Equal(SyllabusVersionStatus.PendingApproval, pending.Status);
            Assert.Null((await Batch(h, 102)).SyllabusVersionId); // nothing published yet

            await h.Versions().ApproveAsync(H.OrgAdmin1, 11, pending.SyllabusVersionId);
            var b = await Batch(h, 102);
            Assert.Equal(1, b.CurriculumProgress.Total);

            await h.Versions().EnsureInitialVersionAsync(H.OrgAdmin1, 11); // no second version 1
            Assert.Single(await h.Versions().ListAsync(H.OrgAdmin1, 11));
        }
    }
}
