using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services.ModuleProgress;

namespace TalentSphereAPI.Services.CoursePlanning
{
    public interface ICoursePlanningService
    {
        Task<PlanningContextDto> GetContextAsync(ProgressActor actor, int? mentorId, CancellationToken ct = default);
        Task<PlanSummaryDto> GetPlanSummaryAsync(ProgressActor actor, int courseId, int? batchId, CancellationToken ct = default);
        Task<MentorAvailabilityDto> GetAvailabilityAsync(ProgressActor actor, int? mentorId, CancellationToken ct = default);
        Task<MentorAvailabilityDto> SaveWeeklyAvailabilityAsync(ProgressActor actor, int? mentorId, SaveWeeklyAvailabilityDto dto, CancellationToken ct = default);
        Task<MentorAvailabilityDto> AddExceptionAsync(ProgressActor actor, int? mentorId, CreateAvailabilityExceptionDto dto, CancellationToken ct = default);
        Task<MentorAvailabilityDto> RemoveExceptionAsync(ProgressActor actor, int exceptionId, CancellationToken ct = default);
        Task<PlanningCalendarDto> GetCalendarAsync(ProgressActor actor, int? mentorId, string from, string to, int? courseId, int? batchId, CancellationToken ct = default);
    }

    /// <summary>
    /// Course planning: the plan summary for a course/batch and mentor availability. Every figure comes from the
    /// database; the caller's organization and role come from the token. Availability only decides when classes can
    /// be scheduled. It is never attendance or working time, and changing it never cancels a class.
    /// </summary>
    public class CoursePlanningService : ICoursePlanningService
    {
        private const string TimeFormat = "hh\\:mm";
        private const int MaxSlotsPerDay = 10;
        private const int MinSlotMinutes = 15;
        private const int ConflictHorizonDays = 120;

        private static readonly string[] ActiveClassStatuses = { "Scheduled", "Live" };

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _time;

        public CoursePlanningService(ApplicationDbContext db, TimeProvider? time = null)
        {
            _db = db;
            _time = time ?? TimeProvider.System;
        }

        private DateTime Today => _time.GetLocalNow().DateTime.Date;

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Access
        // ══════════════════════════════════════════════════════════════════════════════════════════

        private static void RejectStudents(ProgressActor actor)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Course planning is available to mentors and institute staff.");
        }

        /// <summary>The mentor a request is about. Mentors only ever get themselves; the organization side must name one.</summary>
        private async Task<Mentor> TargetMentorAsync(ProgressActor actor, int? mentorId, CancellationToken ct)
        {
            RejectStudents(actor);
            int id;
            if (actor.Kind == ProgressActorKind.Mentor)
            {
                if (mentorId is int requested && requested != actor.MentorId)
                    throw ModuleProgressException.Forbidden("Mentors can only see and change their own availability.");
                id = actor.MentorId ?? throw ModuleProgressException.Forbidden("Your mentor profile was not found.");
            }
            else
            {
                id = mentorId ?? throw ModuleProgressException.Invalid("MENTOR_REQUIRED", "Choose a mentor.");
            }

            return await _db.Mentors.AsNoTracking()
                       .FirstOrDefaultAsync(m => m.MentorId == id && m.OrganizationId == actor.OrganizationId && !m.IsDeleted, ct)
                   ?? throw ModuleProgressException.NotFound("Mentor");
        }

        private static void RequireAvailabilityEdit(ProgressActor actor)
        {
            if (actor.Kind is not (ProgressActorKind.Mentor or ProgressActorKind.OrganizationAdmin))
                throw ModuleProgressException.Forbidden("Only the mentor or an institute admin can change availability.");
        }

        /// <summary>Batches the mentor teaches: as batch mentor or through a module assignment.</summary>
        private IQueryable<Batch> MentorBatches(int organizationId, int mentorId) =>
            _db.Batches.AsNoTracking().Where(b =>
                b.OrganizationId == organizationId &&
                (b.MentorId == mentorId || _db.BatchModuleAssignments.Any(a => a.BatchId == b.BatchId && a.MentorId == mentorId)));

        private static string Name(Mentor m) => $"{m.FirstName} {m.LastName}".Trim();

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Context
        // ══════════════════════════════════════════════════════════════════════════════════════════

        public async Task<PlanningContextDto> GetContextAsync(ProgressActor actor, int? mentorId, CancellationToken ct = default)
        {
            RejectStudents(actor);
            var dto = new PlanningContextDto
            {
                ActorKind = actor.Kind.ToString(),
                CanChooseMentor = actor.IsOrganizationSide,
                CanEditAvailability = actor.Kind is ProgressActorKind.Mentor or ProgressActorKind.OrganizationAdmin,
            };

            List<Batch> batches;
            if (actor.Kind == ProgressActorKind.Mentor)
            {
                var me = await TargetMentorAsync(actor, null, ct);
                dto.MentorId = me.MentorId;
                dto.MentorName = Name(me);
                batches = await MentorBatches(actor.OrganizationId, me.MentorId).ToListAsync(ct);
            }
            else
            {
                dto.Mentors = await _db.Mentors.AsNoTracking()
                    .Where(m => m.OrganizationId == actor.OrganizationId && !m.IsDeleted)
                    .OrderBy(m => m.FirstName).ThenBy(m => m.LastName)
                    .Select(m => new PlanningMentorDto { MentorId = m.MentorId, Name = (m.FirstName + " " + m.LastName).Trim() })
                    .ToListAsync(ct);
                if (mentorId is int chosen)
                {
                    var mentor = await TargetMentorAsync(actor, chosen, ct);
                    dto.MentorId = mentor.MentorId;
                    dto.MentorName = Name(mentor);
                    batches = await MentorBatches(actor.OrganizationId, mentor.MentorId).ToListAsync(ct);
                }
                else
                {
                    batches = await _db.Batches.AsNoTracking().Where(b => b.OrganizationId == actor.OrganizationId).ToListAsync(ct);
                }
            }

            var courseIds = batches.Select(b => b.CourseId).Distinct().ToList();
            var courses = await _db.Courses.AsNoTracking()
                .Where(c => c.OrganizationId == actor.OrganizationId && !c.IsArchived &&
                            (courseIds.Contains(c.CourseId) || (actor.IsOrganizationSide && mentorId == null)))
                .OrderBy(c => c.CourseName)
                .ToListAsync(ct);

            dto.Courses = courses.Select(c => new PlanningCourseDto
            {
                CourseId = c.CourseId,
                CourseName = c.CourseName,
                CourseCode = c.CourseCode,
                Batches = batches.Where(b => b.CourseId == c.CourseId)
                    .OrderByDescending(b => b.Status == BatchStatus.Active).ThenBy(b => b.StartDate)
                    .Select(b => new PlanningBatchDto
                    {
                        BatchId = b.BatchId, BatchName = b.BatchName, Status = b.Status.ToString(), StartDate = b.StartDate, EndDate = b.EndDate,
                    }).ToList(),
            }).ToList();
            return dto;
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Plan summary
        // ══════════════════════════════════════════════════════════════════════════════════════════

        public async Task<PlanSummaryDto> GetPlanSummaryAsync(ProgressActor actor, int courseId, int? batchId, CancellationToken ct = default)
        {
            RejectStudents(actor);
            var course = await _db.Courses.AsNoTracking()
                             .FirstOrDefaultAsync(c => c.CourseId == courseId && c.OrganizationId == actor.OrganizationId, ct)
                         ?? throw ModuleProgressException.NotFound("Course");

            // Which batches the numbers cover: the chosen one, or every batch the caller can see on this course.
            List<Batch> batches;
            if (actor.Kind == ProgressActorKind.Mentor)
            {
                var mentorId = actor.MentorId ?? throw ModuleProgressException.Forbidden("Your mentor profile was not found.");
                batches = await MentorBatches(actor.OrganizationId, mentorId).Where(b => b.CourseId == courseId).ToListAsync(ct);
                if (batches.Count == 0)
                    throw ModuleProgressException.NotFound("Course");
            }
            else
            {
                batches = await _db.Batches.AsNoTracking()
                    .Where(b => b.OrganizationId == actor.OrganizationId && b.CourseId == courseId).ToListAsync(ct);
            }

            Batch? batch = null;
            if (batchId is int id)
            {
                batch = batches.FirstOrDefault(b => b.BatchId == id) ?? throw ModuleProgressException.NotFound("Batch");
                batches = new List<Batch> { batch };
            }

            // Modules: the batch's syllabus version when it has one (same source as curriculum progress), else the
            // course's current modules.
            ModuleProgressService.BatchState? state = null;
            if (batch != null)
                state = (await new ModuleProgressService(_db, _time).LoadBatchStatesAsync(new[] { batch }, ct)).Single();

            var courseModules = await _db.CourseModules.AsNoTracking()
                .Where(m => m.CourseId == courseId)
                .Include(m => m.Topics)
                .ToListAsync(ct);
            var moduleById = courseModules.ToDictionary(m => m.ModuleId);

            List<(CourseModule Module, int Sequence)> modules = state?.Version != null
                ? state.Modules.Where(s => moduleById.ContainsKey(s.ModuleId)).Select(s => (moduleById[s.ModuleId], s.Sequence)).ToList()
                : courseModules.Where(m => !m.IsArchived).OrderBy(m => m.ModuleNumber).Select(m => (m, m.ModuleNumber)).ToList();
            var moduleIds = modules.Select(m => m.Module.ModuleId).ToList();

            // Regular classes for these batches and modules. Cancelled classes and revision classes don't count toward the plan.
            var batchIds = batches.Select(b => b.BatchId).ToList();
            var classes = await _db.LiveClasses.AsNoTracking()
                .Where(c => batchIds.Contains(c.BatchId) && c.CourseId == courseId && moduleIds.Contains(c.ModuleId) &&
                            c.Status != "Cancelled" && c.ClassType != ClassTypes.Revision)
                .Select(c => new { c.LiveClassId, c.BatchId, c.ModuleId, c.Status, c.StartTime, c.EndTime })
                .ToListAsync(ct);
            var classIds = classes.Select(c => c.LiveClassId).ToList();
            var reports = await _db.ClassCompletionReports.AsNoTracking()
                .Where(r => classIds.Contains(r.LiveClassId))
                .Select(r => new { r.ClassCompletionReportId, r.LiveClassId, r.Status })
                .ToListAsync(ct);
            var reportByClass = reports.ToDictionary(r => r.LiveClassId);

            var completions = batch == null
                ? new Dictionary<int, string>()
                : state!.Modules.ToDictionary(m => m.ModuleId, m => m.Status);
            var covered = batch == null
                ? new HashSet<int>()
                : state!.Modules.SelectMany(m => m.CoveredTopicIds).ToHashSet();

            var dto = new PlanSummaryDto
            {
                CourseId = course.CourseId,
                CourseName = course.CourseName,
                BatchId = batch?.BatchId,
                BatchName = batch?.BatchName,
                SyllabusVersionNumber = state?.Version?.VersionNumber,
            };

            int plannedForPercent = 0, deliveredOrScheduledForPercent = 0;
            foreach (var (module, sequence) in modules)
            {
                var moduleClasses = classes.Where(c => c.ModuleId == module.ModuleId).ToList();
                var held = moduleClasses.Where(c => reportByClass.TryGetValue(c.LiveClassId, out var r) && r.Status != ClassReportStatus.NotConducted).ToList();
                // Not reported yet: still an active schedule (including classes that ended but await their report).
                var scheduled = moduleClasses.Count(c => !reportByClass.ContainsKey(c.LiveClassId) && (ActiveClassStatuses.Contains(c.Status) || c.Status == "Completed"));
                var deliveredMinutes = held.Sum(c => Minutes(c.StartTime, c.EndTime));
                var topics = module.Topics.Where(t => !t.IsArchived).OrderBy(t => t.TopicNumber).ToList();

                var status = completions.TryGetValue(module.ModuleId, out var delivery) && delivery == ModuleDeliveryStatus.Completed
                    ? PlanModuleStatus.Completed
                    : delivery == ModuleDeliveryStatus.InProgress || held.Count > 0
                        ? PlanModuleStatus.InProgress
                        : scheduled > 0 ? PlanModuleStatus.Scheduled : PlanModuleStatus.NotStarted;
                // Without a batch, completion is per batch and can't be shown for the course as a whole.
                if (batch == null && status == PlanModuleStatus.Completed) status = PlanModuleStatus.InProgress;

                dto.Modules.Add(new PlanModuleDto
                {
                    ModuleId = module.ModuleId,
                    ModuleNumber = module.ModuleNumber,
                    Sequence = sequence,
                    ModuleName = module.ModuleName,
                    Description = module.Description,
                    PlannedClasses = module.PlannedClassCount,
                    EstimatedMinutes = module.EstimatedDurationMinutes,
                    ScheduledClasses = scheduled,
                    CompletedClasses = held.Count,
                    DeliveredMinutes = deliveredMinutes,
                    Status = status,
                    TotalTopics = topics.Count,
                    CoveredTopics = topics.Count(t => covered.Contains(t.TopicId)),
                    Topics = topics.Select(t => new PlanTopicDto
                    {
                        TopicId = t.TopicId, TopicNumber = t.TopicNumber, TopicName = t.TopicName, IsMandatory = t.IsMandatory, Covered = covered.Contains(t.TopicId),
                    }).ToList(),
                });

                dto.ScheduledClasses += scheduled;
                dto.CompletedClasses += held.Count;
                dto.DeliveredMinutes += deliveredMinutes;
                dto.EstimatedMinutes += module.EstimatedDurationMinutes ?? 0;
                if (module.PlannedClassCount is int planned and > 0)
                {
                    dto.TotalPlannedClasses += planned;
                    dto.RemainingUnscheduledClasses += Math.Max(0, planned - scheduled - held.Count);
                    plannedForPercent += planned;
                    deliveredOrScheduledForPercent += Math.Min(planned, scheduled + held.Count);
                }
                else
                {
                    dto.ModulesWithoutPlan++;
                }
            }

            dto.TotalModules = dto.Modules.Count;
            dto.CompletedModules = dto.Modules.Count(m => m.Status == PlanModuleStatus.Completed);
            dto.CompletionPercentage = batch != null && dto.TotalModules > 0 ? Percent(dto.CompletedModules, dto.TotalModules) : null;
            dto.SchedulingPercentage = plannedForPercent > 0 ? Percent(deliveredOrScheduledForPercent, plannedForPercent) : null;
            // Verified teaching time: class check-in/out sessions verified for these batches (revision classes included).
            dto.VerifiedMinutes = await (
                from s in _db.ClassSessions.AsNoTracking()
                join c in _db.LiveClasses on s.LiveClassId equals c.LiveClassId
                where batchIds.Contains(c.BatchId) && c.CourseId == courseId && s.OrganizationId == actor.OrganizationId &&
                      s.Verification == SessionVerification.Verified
                select s.CreditedMinutes).SumAsync(ct);

            return dto;
        }

        private static int Minutes(TimeSpan start, TimeSpan end) => end > start ? (int)(end - start).TotalMinutes : 0;

        private static decimal Percent(int part, int total) =>
            Math.Round(part * 100m / total, 1, MidpointRounding.AwayFromZero);

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Calendar
        // ══════════════════════════════════════════════════════════════════════════════════════════

        /// <summary>The mentor's classes (any status) and the institute's holidays between two dates, at most 62 days.</summary>
        public async Task<PlanningCalendarDto> GetCalendarAsync(ProgressActor actor, int? mentorId, string from, string to, int? courseId, int? batchId, CancellationToken ct = default)
        {
            var mentor = await TargetMentorAsync(actor, mentorId, ct);
            var start = ParseDate(from, "from");
            var end = ParseDate(to, "to");
            if (end < start) throw ModuleProgressException.Invalid("INVALID_DATE", "The end date can't be before the start date.");
            if ((end - start).TotalDays > 62) throw ModuleProgressException.Invalid("INVALID_DATE", "Ask for at most 62 days at a time.");

            var rows = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches.AsNoTracking() on c.BatchId equals b.BatchId
                join co in _db.Courses.AsNoTracking() on c.CourseId equals co.CourseId
                join m in _db.CourseModules.AsNoTracking() on c.ModuleId equals m.ModuleId into mj
                from m in mj.DefaultIfEmpty()
                join t in _db.CourseTopics.AsNoTracking() on c.TopicId equals t.TopicId into tj
                from t in tj.DefaultIfEmpty()
                where c.MentorId == mentor.MentorId && b.OrganizationId == actor.OrganizationId &&
                      c.ScheduledDate >= start && c.ScheduledDate <= end &&
                      (courseId == null || c.CourseId == courseId) && (batchId == null || c.BatchId == batchId)
                orderby c.ScheduledDate, c.StartTime
                select new
                {
                    c.LiveClassId, c.ClassTitle, c.CourseId, co.CourseName, c.BatchId, b.BatchName, c.ModuleId,
                    ModuleNumber = m == null ? (int?)null : m.ModuleNumber, ModuleName = m == null ? null : m.ModuleName,
                    TopicName = t == null ? null : t.TopicName,
                    c.ScheduledDate, c.StartTime, c.EndTime, c.Status, c.ClassType, c.MeetingPlatform,
                    c.TopicId, c.DeliveryMode, c.Classroom, c.SeriesId, c.ScheduleVersion,
                }).ToListAsync(ct);

            var ids = rows.Select(r => r.LiveClassId).ToList();
            var reports = await _db.ClassCompletionReports.AsNoTracking()
                .Where(r => ids.Contains(r.LiveClassId))
                .ToDictionaryAsync(r => r.LiveClassId, r => r.Status, ct);

            var endExclusive = end.AddDays(1);
            var holidays = await _db.HrCalendarEvents.AsNoTracking()
                .Where(e => e.OrganizationId == actor.OrganizationId && !e.IsDeleted && e.EventType == "HOLIDAY" &&
                            e.StartDateTime < endExclusive && e.EndDateTime >= start)
                .OrderBy(e => e.StartDateTime)
                .Select(e => new { e.Title, e.StartDateTime, e.EndDateTime })
                .ToListAsync(ct);

            return new PlanningCalendarDto
            {
                MentorId = mentor.MentorId,
                From = DateText(start),
                To = DateText(end),
                Classes = rows.Select(r => new PlanningClassDto
                {
                    LiveClassId = r.LiveClassId, ClassTitle = r.ClassTitle, CourseId = r.CourseId, CourseName = r.CourseName,
                    BatchId = r.BatchId, BatchName = r.BatchName, ModuleId = r.ModuleId, ModuleNumber = r.ModuleNumber, ModuleName = r.ModuleName,
                    TopicName = r.TopicName, Date = DateText(r.ScheduledDate), Start = TimeText(r.StartTime), End = TimeText(r.EndTime),
                    Status = r.Status, ClassType = r.ClassType, MeetingPlatform = r.MeetingPlatform,
                    ReportStatus = reports.GetValueOrDefault(r.LiveClassId),
                    TopicId = r.TopicId, DeliveryMode = r.DeliveryMode, Classroom = r.Classroom, SeriesId = r.SeriesId, Version = r.ScheduleVersion,
                    // Also once its time has passed: a class that never started can be moved to a new time or cancelled.
                    CanChange = r.Status == "Scheduled" && !reports.ContainsKey(r.LiveClassId),
                }).ToList(),
                Holidays = holidays.Select(h => new PlanningHolidayDto
                {
                    Title = h.Title, StartDate = DateText(h.StartDateTime), EndDate = DateText(h.EndDateTime),
                }).ToList(),
            };
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Availability
        // ══════════════════════════════════════════════════════════════════════════════════════════

        public async Task<MentorAvailabilityDto> GetAvailabilityAsync(ProgressActor actor, int? mentorId, CancellationToken ct = default)
        {
            var mentor = await TargetMentorAsync(actor, mentorId, ct);
            return await AvailabilityDtoAsync(mentor, ct);
        }

        public async Task<MentorAvailabilityDto> SaveWeeklyAvailabilityAsync(ProgressActor actor, int? mentorId, SaveWeeklyAvailabilityDto dto, CancellationToken ct = default)
        {
            RequireAvailabilityEdit(actor);
            var mentor = await TargetMentorAsync(actor, mentorId, ct);
            var slots = ParseWeek(dto?.Days ?? new List<AvailabilityDayDto>());

            var exceptions = await ExceptionsAsync(mentor, ct);
            var conflicts = await ConflictsAsync(mentor, slots, exceptions, ct);
            if (conflicts.Count > 0 && dto?.AcknowledgeConflicts != true)
                throw ConflictError(conflicts);

            var existing = await _db.MentorAvailabilitySlots
                .Where(s => s.OrganizationId == actor.OrganizationId && s.MentorId == mentor.MentorId).ToListAsync(ct);
            _db.MentorAvailabilitySlots.RemoveRange(existing);
            var now = DateTime.UtcNow;
            foreach (var s in slots)
            {
                s.OrganizationId = actor.OrganizationId;
                s.MentorId = mentor.MentorId;
                s.UpdatedAtUtc = now;
                s.UpdatedBy = actor.Key;
                _db.MentorAvailabilitySlots.Add(s);
            }
            Audit(actor, mentor.MentorId, "WeeklyAvailabilityUpdated", new { slots = slots.Count, conflicts = conflicts.Select(c => c.LiveClassId) });
            await _db.SaveChangesAsync(ct);
            return await AvailabilityDtoAsync(mentor, ct);
        }

        public async Task<MentorAvailabilityDto> AddExceptionAsync(ProgressActor actor, int? mentorId, CreateAvailabilityExceptionDto dto, CancellationToken ct = default)
        {
            RequireAvailabilityEdit(actor);
            var mentor = await TargetMentorAsync(actor, mentorId, ct);
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "Enter the exception details.");

            var kind = AvailabilityExceptionKind.All.FirstOrDefault(k => string.Equals(k, dto.Kind?.Trim(), StringComparison.OrdinalIgnoreCase))
                       ?? throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "Choose Unavailable, Leave or ExtraAvailability.");
            var start = ParseDate(dto.StartDate, "startDate");
            var end = string.IsNullOrWhiteSpace(dto.EndDate) ? start : ParseDate(dto.EndDate, "endDate");
            if (end < start) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "The end date can't be before the start date.");
            if (end < Today) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "The dates are in the past.");
            if ((end - start).TotalDays > 366) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "An exception can cover at most a year.");

            TimeSpan? from = null, to = null;
            var hasStart = !string.IsNullOrWhiteSpace(dto.Start);
            var hasEnd = !string.IsNullOrWhiteSpace(dto.End);
            if (hasStart != hasEnd) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "Give both a start and an end time, or neither for the whole day.");
            if (hasStart)
            {
                if (kind == AvailabilityExceptionKind.Leave) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "Leave always covers whole days.");
                from = ParseTime(dto.Start!, "start");
                to = ParseTime(dto.End!, "end");
                if ((to.Value - from.Value).TotalMinutes < MinSlotMinutes)
                    throw ModuleProgressException.Invalid("INVALID_EXCEPTION", $"The end time must be at least {MinSlotMinutes} minutes after the start time.");
            }
            else if (kind == AvailabilityExceptionKind.ExtraAvailability)
            {
                throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "Extra availability needs a start and end time.");
            }

            var reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim();
            if (reason?.Length > 300) throw ModuleProgressException.Invalid("INVALID_EXCEPTION", "Keep the reason under 300 characters.");

            var entity = new MentorAvailabilityException
            {
                OrganizationId = actor.OrganizationId,
                MentorId = mentor.MentorId,
                Kind = kind,
                StartDate = start,
                EndDate = end,
                StartTime = from,
                EndTime = to,
                Reason = reason,
                CreatedBy = actor.Key,
                CreatedAtUtc = DateTime.UtcNow,
            };

            if (kind != AvailabilityExceptionKind.ExtraAvailability)
            {
                var slots = await SlotsAsync(mentor, ct);
                var exceptions = await ExceptionsAsync(mentor, ct);
                exceptions.Add(entity);
                var conflicts = await ConflictsAsync(mentor, slots, exceptions, ct, onlyBetween: (start, end));
                if (conflicts.Count > 0 && !dto.AcknowledgeConflicts)
                    throw ConflictError(conflicts);
            }

            _db.MentorAvailabilityExceptions.Add(entity);
            Audit(actor, mentor.MentorId, "AvailabilityExceptionAdded", new { kind, start = DateText(start), end = DateText(end), from = TimeText(from), to = TimeText(to) });
            await _db.SaveChangesAsync(ct);
            return await AvailabilityDtoAsync(mentor, ct);
        }

        public async Task<MentorAvailabilityDto> RemoveExceptionAsync(ProgressActor actor, int exceptionId, CancellationToken ct = default)
        {
            RequireAvailabilityEdit(actor);
            var entity = await _db.MentorAvailabilityExceptions
                             .FirstOrDefaultAsync(e => e.MentorAvailabilityExceptionId == exceptionId && e.OrganizationId == actor.OrganizationId, ct)
                         ?? throw ModuleProgressException.NotFound("Availability exception");
            var mentor = await TargetMentorAsync(actor, entity.MentorId, ct);
            _db.MentorAvailabilityExceptions.Remove(entity);
            Audit(actor, mentor.MentorId, "AvailabilityExceptionRemoved", new { entity.Kind, start = DateText(entity.StartDate), end = DateText(entity.EndDate) });
            await _db.SaveChangesAsync(ct);
            return await AvailabilityDtoAsync(mentor, ct);
        }

        // ── Parsing and validation ──────────────────────────────────────────────────────────────

        internal static TimeSpan ParseTime(string value, string field)
        {
            if (!TimeSpan.TryParseExact(value?.Trim(), TimeFormat, CultureInfo.InvariantCulture, out var t) || t < TimeSpan.Zero || t >= TimeSpan.FromDays(1))
                throw ModuleProgressException.Invalid("INVALID_TIME", $"\"{value}\" is not a valid time for {field}. Use HH:mm, for example 09:30.");
            return t;
        }

        internal static DateTime ParseDate(string value, string field)
        {
            if (!DateTime.TryParseExact(value?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                throw ModuleProgressException.Invalid("INVALID_DATE", $"\"{value}\" is not a valid date for {field}. Use yyyy-MM-dd.");
            return d.Date;
        }

        private static string DayName(int day) => ((DayOfWeek)day).ToString();
        internal static string TimeText(TimeSpan t) => t.ToString(TimeFormat, CultureInfo.InvariantCulture);
        private static string? TimeText(TimeSpan? t) => t is TimeSpan v ? TimeText(v) : null;
        internal static string DateText(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        /// <summary>
        /// Validates a week: per day, available slots must not overlap, and each break must sit inside one available
        /// slot without overlapping another break.
        /// </summary>
        internal static List<MentorAvailabilitySlot> ParseWeek(List<AvailabilityDayDto> days)
        {
            var result = new List<MentorAvailabilitySlot>();
            if (days.Select(d => d.DayOfWeek).Distinct().Count() != days.Count)
                throw ModuleProgressException.Invalid("INVALID_AVAILABILITY", "Each day can only appear once.");

            foreach (var day in days)
            {
                if (day.DayOfWeek is < 0 or > 6)
                    throw ModuleProgressException.Invalid("INVALID_AVAILABILITY", "Days are numbered 0 (Sunday) to 6 (Saturday).");
                var slots = day.Slots ?? new List<AvailabilitySlotDto>();
                if (slots.Count > MaxSlotsPerDay)
                    throw ModuleProgressException.Invalid("INVALID_AVAILABILITY", $"{DayName(day.DayOfWeek)}: at most {MaxSlotsPerDay} time slots.");

                var parsed = slots.Select(s =>
                {
                    var kind = AvailabilitySlotKind.All.FirstOrDefault(k => string.Equals(k, s.Kind?.Trim(), StringComparison.OrdinalIgnoreCase))
                               ?? throw ModuleProgressException.Invalid("INVALID_AVAILABILITY", $"{DayName(day.DayOfWeek)}: a slot must be Available or Break.");
                    var start = ParseTime(s.Start, "start");
                    var end = ParseTime(s.End, "end");
                    if ((end - start).TotalMinutes < MinSlotMinutes)
                        throw ModuleProgressException.Invalid("INVALID_AVAILABILITY",
                            $"{DayName(day.DayOfWeek)} {s.Start}–{s.End}: the end must be at least {MinSlotMinutes} minutes after the start.");
                    return new MentorAvailabilitySlot { DayOfWeek = day.DayOfWeek, StartTime = start, EndTime = end, Kind = kind };
                }).OrderBy(s => s.StartTime).ToList();

                var available = parsed.Where(s => s.Kind == AvailabilitySlotKind.Available).ToList();
                var breaks = parsed.Where(s => s.Kind == AvailabilitySlotKind.Break).ToList();
                for (var i = 1; i < available.Count; i++)
                    if (available[i].StartTime < available[i - 1].EndTime)
                        throw ModuleProgressException.Invalid("INVALID_AVAILABILITY",
                            $"{DayName(day.DayOfWeek)}: {TimeText(available[i - 1].StartTime)}–{TimeText(available[i - 1].EndTime)} and {TimeText(available[i].StartTime)}–{TimeText(available[i].EndTime)} overlap.");
                for (var i = 1; i < breaks.Count; i++)
                    if (breaks[i].StartTime < breaks[i - 1].EndTime)
                        throw ModuleProgressException.Invalid("INVALID_AVAILABILITY", $"{DayName(day.DayOfWeek)}: two breaks overlap.");
                foreach (var b in breaks)
                    if (!available.Any(a => a.StartTime <= b.StartTime && b.EndTime <= a.EndTime))
                        throw ModuleProgressException.Invalid("INVALID_AVAILABILITY",
                            $"{DayName(day.DayOfWeek)}: the break {TimeText(b.StartTime)}–{TimeText(b.EndTime)} must sit inside an available slot.");

                result.AddRange(parsed);
            }
            return result;
        }

        // ── Conflicts ───────────────────────────────────────────────────────────────────────────

        /// <summary>Teachable intervals on a date: weekly slots minus breaks, plus extra time, minus unavailability.</summary>
        internal static List<(TimeSpan Start, TimeSpan End)> AvailableOn(DateTime date, IReadOnlyCollection<MentorAvailabilitySlot> slots, IReadOnlyCollection<MentorAvailabilityException> exceptions)
        {
            var day = (int)date.DayOfWeek;
            var open = slots.Where(s => s.DayOfWeek == day && s.Kind == AvailabilitySlotKind.Available)
                .Select(s => (s.StartTime, s.EndTime)).ToList();
            var onDate = exceptions.Where(e => e.StartDate.Date <= date.Date && date.Date <= e.EndDate.Date).ToList();
            open.AddRange(onDate.Where(e => e.Kind == AvailabilityExceptionKind.ExtraAvailability && e.StartTime != null && e.EndTime != null)
                .Select(e => (e.StartTime!.Value, e.EndTime!.Value)));

            var closed = slots.Where(s => s.DayOfWeek == day && s.Kind == AvailabilitySlotKind.Break)
                .Select(s => (s.StartTime, s.EndTime)).ToList();
            foreach (var e in onDate.Where(e => e.Kind != AvailabilityExceptionKind.ExtraAvailability))
                closed.Add(e.StartTime is TimeSpan f && e.EndTime is TimeSpan t ? (f, t) : (TimeSpan.Zero, TimeSpan.FromDays(1)));

            // Merge the open intervals, then cut out the closed ones.
            var merged = new List<(TimeSpan Start, TimeSpan End)>();
            foreach (var (s, e) in open.OrderBy(x => x.Item1))
            {
                if (merged.Count > 0 && s <= merged[^1].End) merged[^1] = (merged[^1].Start, e > merged[^1].End ? e : merged[^1].End);
                else merged.Add((s, e));
            }
            foreach (var (cs, ce) in closed)
            {
                var next = new List<(TimeSpan, TimeSpan)>();
                foreach (var (s, e) in merged)
                {
                    if (ce <= s || cs >= e) { next.Add((s, e)); continue; }
                    if (cs > s) next.Add((s, cs));
                    if (ce < e) next.Add((ce, e));
                }
                merged = next;
            }
            return merged;
        }

        /// <summary>
        /// Upcoming classes (today onward, within the horizon) of the mentor that don't fit inside the given
        /// availability. A mentor with no weekly pattern yet has no conflicts: availability starts applying once set.
        /// </summary>
        private async Task<List<AvailabilityConflictDto>> ConflictsAsync(
            Mentor mentor, List<MentorAvailabilitySlot> slots, List<MentorAvailabilityException> exceptions, CancellationToken ct,
            (DateTime From, DateTime To)? onlyBetween = null)
        {
            if (slots.Count == 0 && exceptions.All(e => e.Kind == AvailabilityExceptionKind.ExtraAvailability))
                return new List<AvailabilityConflictDto>();

            var windowStart = Today;
            var windowEnd = windowStart.AddDays(ConflictHorizonDays);
            if (onlyBetween is { } range)
            {
                windowStart = range.From > windowStart ? range.From : windowStart;
                windowEnd = range.To;
            }

            var classes = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches.AsNoTracking() on c.BatchId equals b.BatchId
                where c.MentorId == mentor.MentorId && b.OrganizationId == mentor.OrganizationId &&
                      ActiveClassStatuses.Contains(c.Status) && c.ScheduledDate >= windowStart && c.ScheduledDate <= windowEnd
                orderby c.ScheduledDate, c.StartTime
                select new { c.LiveClassId, c.ClassTitle, b.BatchName, c.ScheduledDate, c.StartTime, c.EndTime }).ToListAsync(ct);

            var noWeekly = slots.Count == 0;
            var result = new List<AvailabilityConflictDto>();
            foreach (var c in classes)
            {
                bool fits;
                if (noWeekly)
                {
                    // Only blocked-out exceptions apply.
                    fits = !exceptions.Any(e => e.Kind != AvailabilityExceptionKind.ExtraAvailability &&
                                                e.StartDate.Date <= c.ScheduledDate.Date && c.ScheduledDate.Date <= e.EndDate.Date &&
                                                (e.StartTime == null || (e.StartTime < c.EndTime && c.StartTime < e.EndTime)));
                }
                else
                {
                    fits = AvailableOn(c.ScheduledDate, slots, exceptions).Any(w => w.Start <= c.StartTime && c.EndTime <= w.End);
                }
                if (!fits)
                    result.Add(new AvailabilityConflictDto
                    {
                        LiveClassId = c.LiveClassId, ClassTitle = c.ClassTitle, BatchName = c.BatchName,
                        Date = DateText(c.ScheduledDate), Start = TimeText(c.StartTime), End = TimeText(c.EndTime),
                    });
            }
            return result;
        }

        private static ModuleProgressException ConflictError(List<AvailabilityConflictDto> conflicts) =>
            new(409, "AVAILABILITY_CONFLICTS",
                conflicts.Count == 1
                    ? "1 scheduled class falls outside this availability. It won't be cancelled; reschedule it, or save anyway to keep it."
                    : $"{conflicts.Count} scheduled classes fall outside this availability. They won't be cancelled; reschedule them, or save anyway to keep them.",
                conflicts);

        // ── Reads ───────────────────────────────────────────────────────────────────────────────

        private Task<List<MentorAvailabilitySlot>> SlotsAsync(Mentor mentor, CancellationToken ct) =>
            _db.MentorAvailabilitySlots.AsNoTracking()
                .Where(s => s.OrganizationId == mentor.OrganizationId && s.MentorId == mentor.MentorId)
                .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToListAsync(ct);

        private Task<List<MentorAvailabilityException>> ExceptionsAsync(Mentor mentor, CancellationToken ct)
        {
            var today = Today;
            return _db.MentorAvailabilityExceptions.AsNoTracking()
                .Where(e => e.OrganizationId == mentor.OrganizationId && e.MentorId == mentor.MentorId && e.EndDate >= today)
                .OrderBy(e => e.StartDate).ToListAsync(ct);
        }

        private async Task<MentorAvailabilityDto> AvailabilityDtoAsync(Mentor mentor, CancellationToken ct)
        {
            var slots = await SlotsAsync(mentor, ct);
            var exceptions = await ExceptionsAsync(mentor, ct);
            return new MentorAvailabilityDto
            {
                MentorId = mentor.MentorId,
                MentorName = Name(mentor),
                HasWeeklyPattern = slots.Count > 0,
                UpdatedAtUtc = slots.Count > 0 ? slots.Max(s => s.UpdatedAtUtc) : null,
                // Monday first, as the planning page shows it.
                Days = new[] { 1, 2, 3, 4, 5, 6, 0 }.Select(d => new AvailabilityDayDto
                {
                    DayOfWeek = d,
                    Slots = slots.Where(s => s.DayOfWeek == d)
                        .Select(s => new AvailabilitySlotDto { Start = TimeText(s.StartTime), End = TimeText(s.EndTime), Kind = s.Kind }).ToList(),
                }).ToList(),
                Exceptions = exceptions.Select(e => new AvailabilityExceptionDto
                {
                    ExceptionId = e.MentorAvailabilityExceptionId, Kind = e.Kind, StartDate = DateText(e.StartDate), EndDate = DateText(e.EndDate),
                    Start = TimeText(e.StartTime), End = TimeText(e.EndTime), Reason = e.Reason,
                }).ToList(),
                Conflicts = await ConflictsAsync(mentor, slots, exceptions, ct),
            };
        }

        private void Audit(ProgressActor actor, int mentorId, string action, object details) =>
            _db.ModuleProgressAuditLogs.Add(new ModuleProgressAuditLog
            {
                OrganizationId = actor.OrganizationId,
                EntityType = "MentorAvailability",
                EntityId = mentorId,
                Action = action,
                Details = JsonSerializer.Serialize(details),
                Actor = actor.Key,
                AtUtc = DateTime.UtcNow,
            });
    }
}
