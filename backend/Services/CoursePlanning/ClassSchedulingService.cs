using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services.ModuleProgress;
using TalentSphereAPI.DTOs.LiveClass;
using static TalentSphereAPI.Services.CoursePlanning.CoursePlanningService;

namespace TalentSphereAPI.Services.CoursePlanning
{
    public interface IClassSchedulingService
    {
        Task<ScheduleCheckResultDto> CheckAsync(ProgressActor actor, ScheduleClassDto dto, CancellationToken ct = default);
        Task<ScheduleResultDto> ScheduleAsync(ProgressActor actor, ScheduleClassDto dto, CancellationToken ct = default);
        Task<ScheduleCheckResultDto> RescheduleAsync(ProgressActor actor, int liveClassId, RescheduleClassDto dto, CancellationToken ct = default);
        Task CancelAsync(ProgressActor actor, int liveClassId, CancelClassDto dto, CancellationToken ct = default);
        Task<List<ScheduleChangeDto>> HistoryAsync(ProgressActor actor, int liveClassId, CancellationToken ct = default);
    }

    /// <summary>
    /// Scheduling from the course planning calendar. It adds the planning rules (mentor availability, leave,
    /// institute holidays, classroom bookings, double-booking under concurrent requests) in front of
    /// <see cref="ILiveClassService"/>, which still creates the class, its meeting, attendance rows and
    /// notifications and applies the syllabus rules. Every schedule change is recorded in
    /// <see cref="LiveClassScheduleChange"/>.
    /// </summary>
    public class ClassSchedulingService : IClassSchedulingService
    {
        private const int MaxOccurrences = 26;
        private const int MinClassMinutes = 15;
        private const int MaxClassMinutes = 8 * 60;
        private const string Cancelled = "Cancelled";

        private readonly ApplicationDbContext _db;
        private readonly ILiveClassService _liveClasses;
        private readonly IModuleProgressService _progress;
        private readonly TimeProvider _time;

        public ClassSchedulingService(ApplicationDbContext db, ILiveClassService liveClasses, IModuleProgressService progress, TimeProvider? time = null)
        {
            _db = db;
            _liveClasses = liveClasses;
            _progress = progress;
            _time = time ?? TimeProvider.System;
        }

        private DateTime Now => _time.GetLocalNow().DateTime;

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // New classes
        // ══════════════════════════════════════════════════════════════════════════════════════════

        private sealed record Plan(
            Batch Batch, int ModuleId, int? TopicId, string ClassType, string Title, string? Description,
            string DeliveryMode, string? Classroom, string Platform, string? MeetingLink, string? MeetingPassword, bool Recording,
            List<(DateTime Date, TimeSpan Start, TimeSpan End)> Occurrences, int MentorId, string MentorName, bool AllowOutsideAvailability);

        private async Task<Plan> PlanAsync(ProgressActor actor, ScheduleClassDto dto, CancellationToken ct)
        {
            RejectStudents(actor);
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_SCHEDULE", "Nothing to schedule.");

            var batch = await _db.Batches.AsNoTracking()
                            .FirstOrDefaultAsync(b => b.BatchId == dto.BatchId && b.OrganizationId == actor.OrganizationId, ct)
                        ?? throw ModuleProgressException.NotFound("Batch");

            var classType = ClassTypes.Normalize(dto.ClassType)
                            ?? throw ModuleProgressException.Invalid("INVALID_SCHEDULE", "The class type must be Regular or Revision.");

            var mode = DeliveryModes.All.FirstOrDefault(m => string.Equals(m, dto.DeliveryMode?.Trim(), StringComparison.OrdinalIgnoreCase))
                       ?? throw ModuleProgressException.Invalid("INVALID_SCHEDULE", "The delivery mode must be Online, Offline or Hybrid.");
            var classroom = string.IsNullOrWhiteSpace(dto.Classroom) ? null : dto.Classroom.Trim();
            if (classroom?.Length > 100) throw ModuleProgressException.Invalid("INVALID_SCHEDULE", "The classroom name is too long.");
            if (mode != DeliveryModes.Online && classroom == null)
                throw ModuleProgressException.Invalid("CLASSROOM_REQUIRED", "Choose a classroom for an offline or hybrid class.");
            if (mode == DeliveryModes.Online) classroom = null;

            string platform;
            if (mode == DeliveryModes.Offline)
            {
                platform = DeliveryModes.Offline;
            }
            else
            {
                platform = dto.MeetingPlatform?.Trim() ?? string.Empty;
                if (platform.Length == 0 || platform.Equals(DeliveryModes.Offline, StringComparison.OrdinalIgnoreCase))
                    throw ModuleProgressException.Invalid("PLATFORM_REQUIRED", "Choose a meeting platform for an online or hybrid class.");
            }

            var date = ParseDate(dto.Date, "date");
            var start = ParseTime(dto.Start, "start");
            var end = ParseTime(dto.End, "end");
            CheckLength(start, end);
            if (dto.Occurrences is < 1 or > MaxOccurrences)
                throw ModuleProgressException.Invalid("INVALID_SCHEDULE", $"A weekly series can have 1 to {MaxOccurrences} classes.");

            // Syllabus rules (approved version, module/topic, Regular vs Revision, the caller's module assignment).
            // Returns the mentor who teaches this module for the batch.
            var mentorId = await _progress.ValidateScheduleAsync(actor, batch.BatchId, batch.CourseId, dto.ModuleId, dto.TopicId, classType, ct);
            var mentor = await _db.Mentors.AsNoTracking().FirstOrDefaultAsync(m => m.MentorId == mentorId, ct)
                         ?? throw ModuleProgressException.NotFound("Mentor");

            var title = dto.ClassTitle?.Trim();
            if (string.IsNullOrEmpty(title))
            {
                var module = await _db.CourseModules.AsNoTracking().Where(m => m.ModuleId == dto.ModuleId).Select(m => m.ModuleName).FirstOrDefaultAsync(ct);
                var topic = dto.TopicId is int topicId
                    ? await _db.CourseTopics.AsNoTracking().Where(t => t.TopicId == topicId).Select(t => t.TopicName).FirstOrDefaultAsync(ct)
                    : null;
                title = topic != null ? $"{module}: {topic}" : module ?? "Class";
                if (classType == ClassTypes.Revision) title = $"Revision – {title}";
            }
            if (title.Length > 200) title = title[..200];

            return new Plan(
                batch, dto.ModuleId, dto.TopicId, classType, title, dto.Description?.Trim(),
                mode, classroom, platform, dto.MeetingLink?.Trim(), dto.MeetingPassword?.Trim(), dto.RecordingEnabled,
                Enumerable.Range(0, dto.Occurrences).Select(i => (date.AddDays(7 * i), start, end)).ToList(),
                mentor.MentorId, $"{mentor.FirstName} {mentor.LastName}".Trim(),
                actor.IsOrganizationAdmin && dto.OverrideAvailability);
        }

        public async Task<ScheduleCheckResultDto> CheckAsync(ProgressActor actor, ScheduleClassDto dto, CancellationToken ct = default)
        {
            var plan = await PlanAsync(actor, dto, ct);
            var result = new ScheduleCheckResultDto { MentorId = plan.MentorId, MentorName = plan.MentorName };
            foreach (var (date, start, end) in plan.Occurrences)
                result.Occurrences.Add(await CheckSlotAsync(actor.OrganizationId, plan.MentorId, plan.Batch, date, start, end,
                    plan.DeliveryMode, plan.Classroom, null, plan.AllowOutsideAvailability, ct));
            result.CanSchedule = result.Occurrences.All(o => !o.Blocked);
            return result;
        }

        public async Task<ScheduleResultDto> ScheduleAsync(ProgressActor actor, ScheduleClassDto dto, CancellationToken ct = default)
        {
            var check = await CheckAsync(actor, dto, ct);
            if (!check.CanSchedule)
                throw new ModuleProgressException(400, "SCHEDULE_BLOCKED", BlockedMessage(check.Occurrences), check.Occurrences);

            var plan = await PlanAsync(actor, dto, ct);
            var seriesId = plan.Occurrences.Count > 1 ? Guid.NewGuid().ToString() : null;
            var result = new ScheduleResultDto { SeriesId = seriesId, Occurrences = check.Occurrences };

            foreach (var (date, start, end) in plan.Occurrences)
            {
                try
                {
                    await using var _ = await LockAsync(plan.MentorId, plan.Batch.BatchId, plan.Classroom, actor.OrganizationId, ct);

                    // Checked again under the lock: another request may have taken the slot since.
                    var again = await CheckSlotAsync(actor.OrganizationId, plan.MentorId, plan.Batch, date, start, end,
                        plan.DeliveryMode, plan.Classroom, null, plan.AllowOutsideAvailability, ct);
                    if (again.Blocked)
                        throw new ModuleProgressException(409, "SLOT_TAKEN", BlockedMessage(new[] { again }), new[] { again });

                    var created = await Guard(() => _liveClasses.CreateAsync(new CreateLiveClassDto
                    {
                        ClassTitle = plan.Title,
                        Description = plan.Description,
                        CourseId = plan.Batch.CourseId,
                        BatchId = plan.Batch.BatchId,
                        ModuleId = plan.ModuleId,
                        TopicId = plan.TopicId,
                        ClassType = plan.ClassType,
                        ScheduledDate = date,
                        StartTime = start,
                        EndTime = end,
                        MeetingPlatform = plan.Platform,
                        MeetingLink = plan.MeetingLink,
                        MeetingPassword = plan.MeetingPassword,
                        RecordingEnabled = plan.Recording,
                    }, actor));

                    var entity = await _db.LiveClasses.FirstAsync(c => c.LiveClassId == created.LiveClassId, ct);
                    entity.DeliveryMode = plan.DeliveryMode;
                    entity.Classroom = plan.Classroom;
                    entity.SeriesId = seriesId;
                    _db.LiveClassScheduleChanges.Add(new LiveClassScheduleChange
                    {
                        LiveClassId = entity.LiveClassId, OrganizationId = actor.OrganizationId, ChangeType = ScheduleChangeType.Scheduled,
                        ToDate = date, ToStartTime = start, ToEndTime = end, ChangedBy = actor.Key, ChangedAtUtc = _time.GetUtcNow().UtcDateTime,
                    });
                    await _db.SaveChangesAsync(ct);
                    result.LiveClassIds.Add(entity.LiveClassId);
                }
                catch (ModuleProgressException ex) when (result.LiveClassIds.Count > 0)
                {
                    // Earlier classes of the series stay scheduled; say which ones so nothing is a surprise.
                    throw new ModuleProgressException(ex.StatusCode, ex.Code,
                        $"{result.LiveClassIds.Count} of {plan.Occurrences.Count} classes were scheduled, then: {ex.Message}",
                        new { scheduledClassIds = result.LiveClassIds, error = ex.Details });
                }
            }
            return result;
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Existing classes
        // ══════════════════════════════════════════════════════════════════════════════════════════

        /// <summary>A class of the caller's organization that the caller may change (mentors: classes they teach).</summary>
        private async Task<(LiveClass Class, Batch Batch)> ChangeableAsync(ProgressActor actor, int liveClassId, CancellationToken ct)
        {
            RejectStudents(actor);
            var row = await (
                from c in _db.LiveClasses
                join b in _db.Batches on c.BatchId equals b.BatchId
                where c.LiveClassId == liveClassId && b.OrganizationId == actor.OrganizationId
                select new { c, b }).FirstOrDefaultAsync(ct)
                ?? throw ModuleProgressException.NotFound("Class");

            if (actor.Kind == ProgressActorKind.Mentor && row.c.MentorId != actor.MentorId &&
                !await _db.BatchModuleAssignments.AnyAsync(a => a.BatchId == row.c.BatchId && a.ModuleId == row.c.ModuleId && a.MentorId == actor.MentorId, ct))
                throw ModuleProgressException.Forbidden("You can only change classes you teach.");

            return (row.c, row.b);
        }

        private async Task EnsureMovableAsync(LiveClass c, CancellationToken ct)
        {
            if (c.Status != "Scheduled")
                throw ModuleProgressException.Conflict("CLASS_NOT_SCHEDULED", c.Status switch
                {
                    "Live" => "This class is in progress, so it can't be moved or cancelled.",
                    "Completed" => "This class has already ended.",
                    Cancelled => "This class has been cancelled.",
                    _ => "Only scheduled classes can be moved or cancelled.",
                });
            if (await _db.ClassCompletionReports.AnyAsync(r => r.LiveClassId == c.LiveClassId, ct))
                throw ModuleProgressException.Conflict("CLASS_REPORTED", "This class already has a completion report.");
        }

        public async Task<ScheduleCheckResultDto> RescheduleAsync(ProgressActor actor, int liveClassId, RescheduleClassDto dto, CancellationToken ct = default)
        {
            var (entity, batch) = await ChangeableAsync(actor, liveClassId, ct);
            await EnsureMovableAsync(entity, ct);
            if (dto.Version != entity.ScheduleVersion)
                throw ModuleProgressException.Conflict("CLASS_CHANGED", "Someone else changed this class. Reload the calendar and try again.");

            var date = ParseDate(dto.Date, "date");
            var start = ParseTime(dto.Start, "start");
            var end = ParseTime(dto.End, "end");
            CheckLength(start, end);
            var reason = dto.Reason?.Trim();
            if (!dto.CheckOnly && (reason == null || reason.Length < 3))
                throw ModuleProgressException.Invalid("REASON_REQUIRED", "Give a reason for moving the class; students see that it changed.");
            if (reason?.Length > 500) throw ModuleProgressException.Invalid("INVALID_SCHEDULE", "The reason is too long.");

            var allowOutside = actor.IsOrganizationAdmin && dto.OverrideAvailability;
            var check = await CheckSlotAsync(actor.OrganizationId, entity.MentorId, batch, date, start, end, entity.DeliveryMode, entity.Classroom,
                entity.LiveClassId, allowOutside, ct);
            var result = new ScheduleCheckResultDto { MentorId = entity.MentorId, CanSchedule = !check.Blocked, Occurrences = { check } };
            if (dto.CheckOnly) return result;
            if (check.Blocked)
                throw new ModuleProgressException(400, "SCHEDULE_BLOCKED", BlockedMessage(new[] { check }), new[] { check });

            await using (await LockAsync(entity.MentorId, batch.BatchId, entity.Classroom, actor.OrganizationId, ct))
            {
                // Re-read under the lock: the version and the slot may have changed meanwhile.
                await _db.Entry(entity).ReloadAsync(ct);
                if (entity.ScheduleVersion != dto.Version || entity.Status != "Scheduled")
                    throw ModuleProgressException.Conflict("CLASS_CHANGED", "Someone else changed this class. Reload the calendar and try again.");
                var again = await CheckSlotAsync(actor.OrganizationId, entity.MentorId, batch, date, start, end, entity.DeliveryMode, entity.Classroom,
                    entity.LiveClassId, allowOutside, ct);
                if (again.Blocked)
                    throw new ModuleProgressException(409, "SLOT_TAKEN", BlockedMessage(new[] { again }), new[] { again });

                var (fromDate, fromStart, fromEnd) = (entity.ScheduledDate, entity.StartTime, entity.EndTime);
                var updated = await Guard(() => _liveClasses.UpdateAsync(entity.LiveClassId, new UpdateLiveClassDto
                {
                    ClassTitle = entity.ClassTitle,
                    Description = entity.Description,
                    CourseId = entity.CourseId,
                    BatchId = entity.BatchId,
                    ModuleId = entity.ModuleId,
                    TopicId = entity.TopicId,
                    ClassType = entity.ClassType,
                    ScheduledDate = date,
                    StartTime = start,
                    EndTime = end,
                    MeetingPlatform = entity.MeetingPlatform,
                    MeetingLink = entity.MeetingLink,
                    MeetingPassword = entity.MeetingPassword,
                    RecordingEnabled = entity.RecordingEnabled,
                }, actor));
                if (!updated) throw ModuleProgressException.NotFound("Class");

                entity.ScheduleVersion++;
                _db.LiveClassScheduleChanges.Add(new LiveClassScheduleChange
                {
                    LiveClassId = entity.LiveClassId, OrganizationId = actor.OrganizationId, ChangeType = ScheduleChangeType.Rescheduled,
                    FromDate = fromDate, FromStartTime = fromStart, FromEndTime = fromEnd, ToDate = date, ToStartTime = start, ToEndTime = end,
                    Reason = reason, ChangedBy = actor.Key, ChangedAtUtc = _time.GetUtcNow().UtcDateTime,
                });
                await _db.SaveChangesAsync(ct);
            }
            return result;
        }

        public async Task CancelAsync(ProgressActor actor, int liveClassId, CancelClassDto dto, CancellationToken ct = default)
        {
            var (entity, _) = await ChangeableAsync(actor, liveClassId, ct);
            await EnsureMovableAsync(entity, ct);
            var reason = dto?.Reason?.Trim();
            if (reason == null || reason.Length < 3)
                throw ModuleProgressException.Invalid("REASON_REQUIRED", "Give a reason for cancelling the class.");
            if (reason.Length > 500) throw ModuleProgressException.Invalid("INVALID_SCHEDULE", "The reason is too long.");

            if (!await Guard(() => _liveClasses.CancelClassAsync(liveClassId, actor)))
                throw ModuleProgressException.NotFound("Class");

            _db.LiveClassScheduleChanges.Add(new LiveClassScheduleChange
            {
                LiveClassId = liveClassId, OrganizationId = actor.OrganizationId, ChangeType = ScheduleChangeType.Cancelled,
                FromDate = entity.ScheduledDate, FromStartTime = entity.StartTime, FromEndTime = entity.EndTime,
                Reason = reason, ChangedBy = actor.Key, ChangedAtUtc = _time.GetUtcNow().UtcDateTime,
            });
            entity.ScheduleVersion++;
            await _db.SaveChangesAsync(ct);
        }

        public async Task<List<ScheduleChangeDto>> HistoryAsync(ProgressActor actor, int liveClassId, CancellationToken ct = default)
        {
            await ChangeableAsync(actor, liveClassId, ct);
            var rows = await _db.LiveClassScheduleChanges.AsNoTracking()
                .Where(h => h.LiveClassId == liveClassId && h.OrganizationId == actor.OrganizationId)
                .OrderBy(h => h.ChangedAtUtc).ThenBy(h => h.LiveClassScheduleChangeId)
                .ToListAsync(ct);
            return rows.Select(h => new ScheduleChangeDto
            {
                ChangeType = h.ChangeType,
                FromDate = h.FromDate is DateTime fd ? DateText(fd) : null,
                FromStart = h.FromStartTime is TimeSpan fs ? TimeText(fs) : null,
                FromEnd = h.FromEndTime is TimeSpan fe ? TimeText(fe) : null,
                ToDate = h.ToDate is DateTime td ? DateText(td) : null,
                ToStart = h.ToStartTime is TimeSpan ts ? TimeText(ts) : null,
                ToEnd = h.ToEndTime is TimeSpan te ? TimeText(te) : null,
                Reason = h.Reason, ChangedBy = h.ChangedBy, ChangedAtUtc = h.ChangedAtUtc,
            }).ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════════════════
        // Rules
        // ══════════════════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Everything that stops (Block) or should be flagged (Warn) for one class time. The syllabus rules are
        /// checked separately by <see cref="IModuleProgressService.ValidateScheduleAsync"/>.
        /// </summary>
        internal async Task<ScheduleOccurrenceCheckDto> CheckSlotAsync(
            int organizationId, int mentorId, Batch batch, DateTime date, TimeSpan start, TimeSpan end,
            string deliveryMode, string? classroom, int? excludeClassId, bool allowOutsideAvailability, CancellationToken ct)
        {
            var result = new ScheduleOccurrenceCheckDto { Date = DateText(date), Start = TimeText(start), End = TimeText(end) };
            void Block(string code, string message) => result.Issues.Add(new ScheduleIssueDto { Code = code, Severity = ScheduleIssueSeverity.Block, Message = message });
            void Warn(string code, string message) => result.Issues.Add(new ScheduleIssueDto { Code = code, Severity = ScheduleIssueSeverity.Warn, Message = message });

            if (date.Add(start) <= Now)
                Block("IN_PAST", "This time has already passed.");

            var dayEnd = date.AddDays(1);
            var holiday = await _db.HrCalendarEvents.AsNoTracking()
                .Where(e => e.OrganizationId == organizationId && !e.IsDeleted && e.EventType == "HOLIDAY" &&
                            e.StartDateTime < dayEnd && e.EndDateTime >= date)
                .Select(e => e.Title).FirstOrDefaultAsync(ct);
            if (holiday != null)
                Block("HOLIDAY", $"{DateText(date)} is an institute holiday ({holiday}).");

            // Mentor availability: leave and unavailable time always block; outside the weekly pattern blocks
            // unless an institute admin overrides it. A mentor with no weekly pattern yet only gets a warning.
            var slots = await _db.MentorAvailabilitySlots.AsNoTracking()
                .Where(s => s.MentorId == mentorId && s.OrganizationId == organizationId).ToListAsync(ct);
            var exceptions = await _db.MentorAvailabilityExceptions.AsNoTracking()
                .Where(e => e.MentorId == mentorId && e.OrganizationId == organizationId && e.StartDate <= date && e.EndDate >= date)
                .ToListAsync(ct);
            var away = exceptions.FirstOrDefault(e => e.Kind != AvailabilityExceptionKind.ExtraAvailability &&
                                                      (e.StartTime == null || (e.StartTime < end && start < e.EndTime)));
            if (away != null)
                Block(away.Kind == AvailabilityExceptionKind.Leave ? "MENTOR_ON_LEAVE" : "MENTOR_UNAVAILABLE",
                    away.Kind == AvailabilityExceptionKind.Leave
                        ? $"The mentor is on leave on {DateText(date)}."
                        : $"The mentor marked {(away.StartTime is TimeSpan f ? $"{TimeText(f)}–{TimeText(away.EndTime!.Value)}" : "the whole day")} on {DateText(date)} as unavailable.");
            else if (slots.Count == 0 && !exceptions.Any())
                Warn("NO_AVAILABILITY", "The mentor hasn't set their free time yet, so availability can't be checked.");
            else if (!AvailableOn(date, slots, exceptions).Any(w => w.Start <= start && end <= w.End))
            {
                const string message = "This time is outside the mentor's free time (or overlaps a break).";
                if (allowOutsideAvailability) Warn("OUTSIDE_AVAILABILITY", message + " Scheduled anyway by an institute admin.");
                else Block("OUTSIDE_AVAILABILITY", message);
            }

            // Double-booking: the mentor, the batch and the room can each hold one class at a time.
            var overlapping = _db.LiveClasses.AsNoTracking().Where(c =>
                c.ScheduledDate >= date && c.ScheduledDate < dayEnd && c.Status != Cancelled &&
                c.StartTime < end && start < c.EndTime && (excludeClassId == null || c.LiveClassId != excludeClassId));

            var mentorClash = await overlapping.Where(c => c.MentorId == mentorId)
                .Select(c => new { c.ClassTitle, c.StartTime, c.EndTime }).FirstOrDefaultAsync(ct);
            if (mentorClash != null)
                Block("MENTOR_BUSY", $"The mentor already teaches \"{mentorClash.ClassTitle}\" at {TimeText(mentorClash.StartTime)}–{TimeText(mentorClash.EndTime)}.");

            var batchClash = await overlapping.Where(c => c.BatchId == batch.BatchId)
                .Select(c => new { c.ClassTitle, c.StartTime, c.EndTime }).FirstOrDefaultAsync(ct);
            if (batchClash != null && batchClash.ClassTitle != mentorClash?.ClassTitle)
                Block("BATCH_BUSY", $"{batch.BatchName} already has \"{batchClash.ClassTitle}\" at {TimeText(batchClash.StartTime)}–{TimeText(batchClash.EndTime)}.");
            else if (batchClash != null)
                Block("BATCH_BUSY", $"{batch.BatchName} already has a class at this time.");

            if (classroom != null && deliveryMode != DeliveryModes.Online)
            {
                var room = classroom.ToLower();
                var roomClash = await (
                    from c in overlapping
                    join b in _db.Batches.AsNoTracking() on c.BatchId equals b.BatchId
                    where b.OrganizationId == organizationId && c.DeliveryMode != DeliveryModes.Online &&
                          c.Classroom != null && c.Classroom.ToLower() == room
                    select new { c.ClassTitle, b.BatchName }).FirstOrDefaultAsync(ct);
                if (roomClash != null)
                    Block("CLASSROOM_BUSY", $"{classroom} is booked for \"{roomClash.ClassTitle}\" ({roomClash.BatchName}) at this time.");
            }

            if (date < batch.StartDate.Date || date > batch.EndDate.Date)
                Warn("OUTSIDE_BATCH_DATES", $"{batch.BatchName} runs from {DateText(batch.StartDate)} to {DateText(batch.EndDate)}.");

            return result;
        }

        private static void CheckLength(TimeSpan start, TimeSpan end)
        {
            var minutes = (end - start).TotalMinutes;
            if (minutes < MinClassMinutes)
                throw ModuleProgressException.Invalid("INVALID_TIME", $"A class must end at least {MinClassMinutes} minutes after it starts.");
            if (minutes > MaxClassMinutes)
                throw ModuleProgressException.Invalid("INVALID_TIME", "A class can be at most 8 hours long.");
        }

        private static string BlockedMessage(IEnumerable<ScheduleOccurrenceCheckDto> occurrences)
        {
            var blocked = occurrences.Where(o => o.Blocked).ToList();
            var first = blocked.First();
            var reason = first.Issues.First(i => i.Severity == ScheduleIssueSeverity.Block).Message;
            return blocked.Count == 1 ? reason : $"{blocked.Count} of the classes can't be scheduled. First: {first.Date} – {reason}";
        }

        private static void RejectStudents(ProgressActor actor)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Only mentors and institute staff can schedule classes.");
        }

        /// <summary>The live class service reports problems as plain exceptions; turn them into API errors.</summary>
        private static async Task<T> Guard<T>(Func<Task<T>> action)
        {
            try
            {
                return await action();
            }
            catch (ModuleProgressException)
            {
                throw;
            }
            catch (KeyNotFoundException ex)
            {
                throw new ModuleProgressException(404, "NOT_FOUND", ex.Message);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException || ex.GetType() == typeof(Exception))
            {
                throw ModuleProgressException.Invalid("SCHEDULE_INVALID", ex.Message);
            }
        }

        // ── Concurrency ─────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Serializes scheduling for one mentor, batch and room across requests and servers (MySQL named locks), so
        /// two people can't book the same slot between the check and the insert. Other providers (tests) don't lock.
        /// </summary>
        private async Task<IAsyncDisposable> LockAsync(int mentorId, int batchId, string? classroom, int organizationId, CancellationToken ct)
        {
            if (_db.Database.ProviderName?.Contains("MySql", StringComparison.OrdinalIgnoreCase) != true)
                return NoLock.Instance;

            var keys = new List<string> { $"kini.sched.m{mentorId}", $"kini.sched.b{batchId}" };
            if (classroom != null)
                keys.Add($"kini.sched.r{organizationId}.{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(classroom.Trim().ToLowerInvariant())))[..16]}");
            keys.Sort(StringComparer.Ordinal);

            await _db.Database.OpenConnectionAsync(ct);
            var connection = _db.Database.GetDbConnection();
            var taken = new List<string>();
            try
            {
                foreach (var key in keys)
                {
                    var got = await ScalarAsync(connection, "SELECT GET_LOCK(@k, 10)", key, ct);
                    if (got is null || Convert.ToInt64(got) != 1)
                        throw ModuleProgressException.Conflict("SCHEDULE_BUSY", "Someone else is scheduling for this mentor or batch right now. Try again in a moment.");
                    taken.Add(key);
                }
            }
            catch
            {
                await ReleaseAsync(connection, taken);
                await _db.Database.CloseConnectionAsync();
                throw;
            }
            return new Releaser(async () =>
            {
                await ReleaseAsync(connection, taken);
                await _db.Database.CloseConnectionAsync();
            });
        }

        private static async Task<object?> ScalarAsync(DbConnection connection, string sql, string key, CancellationToken ct)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            var p = command.CreateParameter();
            p.ParameterName = "@k";
            p.Value = key;
            command.Parameters.Add(p);
            return await command.ExecuteScalarAsync(ct);
        }

        private static async Task ReleaseAsync(DbConnection connection, IEnumerable<string> keys)
        {
            foreach (var key in keys)
            {
                try { await ScalarAsync(connection, "SELECT RELEASE_LOCK(@k)", key, CancellationToken.None); }
                catch { /* the lock is freed with the connection anyway */ }
            }
        }

        private sealed class NoLock : IAsyncDisposable
        {
            public static readonly NoLock Instance = new();
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        private sealed class Releaser : IAsyncDisposable
        {
            private readonly Func<Task> _release;
            public Releaser(Func<Task> release) => _release = release;
            public async ValueTask DisposeAsync() => await _release();
        }
    }
}
