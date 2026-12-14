using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services.ModuleProgress;
using static TalentSphereAPI.Services.CoursePlanning.CoursePlanningService;

namespace TalentSphereAPI.Services.CoursePlanning
{
    public interface ITeachingReviewService
    {
        // Mentor: own requests and additional work
        Task<List<SessionCorrectionDto>> MyCorrectionsAsync(ProgressActor actor, CancellationToken ct = default);
        Task<SessionCorrectionDto> RequestCorrectionAsync(ProgressActor actor, int liveClassId, CreateSessionCorrectionDto dto, CancellationToken ct = default);
        Task WithdrawCorrectionAsync(ProgressActor actor, int correctionId, CancellationToken ct = default);
        Task<List<WorkLogDto>> MyWorkLogsAsync(ProgressActor actor, string from, string to, CancellationToken ct = default);
        Task<WorkLogDto> AddWorkLogAsync(ProgressActor actor, CreateWorkLogDto dto, CancellationToken ct = default);
        Task WithdrawWorkLogAsync(ProgressActor actor, int workLogId, CancellationToken ct = default);

        // Institute staff
        Task<InstituteOverviewDto> OverviewAsync(ProgressActor actor, string from, string to, int? mentorId, int? courseId, int? batchId, CancellationToken ct = default);
        Task<InstituteDayDto> MentorDayAsync(ProgressActor actor, string date, string? start, string? end, CancellationToken ct = default);
        Task<ReviewQueueDto> QueueAsync(ProgressActor actor, CancellationToken ct = default);
        Task ReviewSessionAsync(ProgressActor actor, int classSessionId, ReviewDecisionDto dto, CancellationToken ct = default);
        Task ReviewCorrectionAsync(ProgressActor actor, int correctionId, ReviewDecisionDto dto, CancellationToken ct = default);
        Task ReviewWorkLogAsync(ProgressActor actor, int workLogId, ReviewDecisionDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// The institute side of teaching records: what is scheduled, running, held and missed across mentors, the
    /// workload report, and the decisions on flagged sessions, time corrections and additional academic work.
    /// Every query is limited to the caller's organization, every decision is written to the audit log, and
    /// mentors can never decide on their own records.
    /// </summary>
    public class TeachingReviewService : ITeachingReviewService
    {
        private const int MaxRangeDays = 92;

        private readonly ApplicationDbContext _db;
        private readonly TimeProvider _time;

        public TeachingReviewService(ApplicationDbContext db, TimeProvider? time = null)
        {
            _db = db;
            _time = time ?? TimeProvider.System;
        }

        private DateTime LocalNow => _time.GetLocalNow().DateTime;
        private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;
        private DateTime ToUtc(DateTime local) =>
            TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), _time.LocalTimeZone);

        // ── Access and input ─────────────────────────────────────────────────────────────────────

        private static void RequireInstitute(ProgressActor actor)
        {
            if (!actor.IsOrganizationSide)
                throw ModuleProgressException.Forbidden("Only institute staff can see this.");
        }

        private static int RequireMentor(ProgressActor actor)
        {
            if (actor.Kind != ProgressActorKind.Mentor)
                throw ModuleProgressException.Forbidden("Only mentors can do this.");
            return actor.MentorId ?? throw ModuleProgressException.Forbidden("Your mentor profile was not found.");
        }

        private static void RequirePending(string status)
        {
            if (status != ReviewStatus.Pending)
                throw ModuleProgressException.Conflict("ALREADY_DECIDED", "This request has already been decided or withdrawn.");
        }

        private static string? Note(ReviewDecisionDto dto)
        {
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_REVIEW", "A decision is required.");
            var note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            if (note?.Length > 500) throw ModuleProgressException.Invalid("TEXT_TOO_LONG", "The note can be at most 500 characters.");
            if (!dto.Approve && (note == null || note.Length < 3))
                throw ModuleProgressException.Invalid("NOTE_REQUIRED", "Tell the mentor why this is rejected.");
            return note;
        }

        private static string Required(string? value, string label)
        {
            var text = value?.Trim() ?? string.Empty;
            if (text.Length < 3) throw ModuleProgressException.Invalid("REASON_REQUIRED", $"{label} is required.");
            if (text.Length > 500) throw ModuleProgressException.Invalid("TEXT_TOO_LONG", $"{label} can be at most 500 characters.");
            return text;
        }

        private static (DateTime From, DateTime To) Range(string from, string to)
        {
            var f = ParseDate(from, "from");
            var t = ParseDate(to, "to");
            if (t < f || (t - f).TotalDays > MaxRangeDays)
                throw ModuleProgressException.Invalid("INVALID_RANGE", $"Choose a range of at most {MaxRangeDays} days.");
            return (f, t);
        }

        private static int Length(TimeSpan start, TimeSpan end) => Math.Max(0, (int)(end - start).TotalMinutes);

        private async Task<LiveClass> ClassAsync(ProgressActor actor, int liveClassId, CancellationToken ct) =>
            await (from c in _db.LiveClasses.AsNoTracking()
                   join b in _db.Batches on c.BatchId equals b.BatchId
                   where c.LiveClassId == liveClassId && b.OrganizationId == actor.OrganizationId
                   select c).FirstOrDefaultAsync(ct)
            ?? throw ModuleProgressException.NotFound("Class");

        private async Task<int> OvertimeAsync(int organizationId, CancellationToken ct) =>
            (await _db.TeachingPolicies.AsNoTracking().FirstOrDefaultAsync(p => p.OrganizationId == organizationId, ct)
             ?? new TeachingPolicy()).OvertimeAllowanceMinutes;

        private void Audit(ProgressActor actor, string entity, int id, string action, object details) =>
            _db.ModuleProgressAuditLogs.Add(new ModuleProgressAuditLog
            {
                OrganizationId = actor.OrganizationId, EntityType = entity, EntityId = id, Action = action,
                Actor = actor.Key, Details = JsonSerializer.Serialize(details), AtUtc = UtcNow,
            });

        private async Task SaveDecisionAsync(CancellationToken ct)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Another request decided it (or recorded this class) first.
                _db.ChangeTracker.Clear();
                throw ModuleProgressException.Conflict("ALREADY_DECIDED", "This was changed by someone else. Refresh and try again.");
            }
        }

        // ── Corrections ──────────────────────────────────────────────────────────────────────────

        public async Task<List<SessionCorrectionDto>> MyCorrectionsAsync(ProgressActor actor, CancellationToken ct = default)
        {
            var mentorId = RequireMentor(actor);
            return await CorrectionsAsync(_db.ClassSessionCorrections.Where(c =>
                c.OrganizationId == actor.OrganizationId && c.MentorId == mentorId), ct);
        }

        private async Task<List<SessionCorrectionDto>> CorrectionsAsync(IQueryable<ClassSessionCorrection> source, CancellationToken ct)
        {
            var rows = await (
                from r in source.AsNoTracking()
                join c in _db.LiveClasses on r.LiveClassId equals c.LiveClassId
                join b in _db.Batches on c.BatchId equals b.BatchId
                join m in _db.Mentors on r.MentorId equals m.MentorId
                orderby r.RequestedAtUtc descending
                select new { r, c.ClassTitle, b.BatchName, m.FirstName, m.LastName, c.ScheduledDate, c.StartTime, c.EndTime })
                .Take(200).ToListAsync(ct);
            var ids = rows.Select(x => x.r.LiveClassId).Distinct().ToList();
            var sessions = await _db.ClassSessions.AsNoTracking().Where(s => ids.Contains(s.LiveClassId)).ToDictionaryAsync(s => s.LiveClassId, ct);

            return rows.Select(x =>
            {
                // Once approved the session holds the new times, so show the ones they replaced.
                var approved = x.r.Status == ReviewStatus.Approved;
                var session = sessions.GetValueOrDefault(x.r.LiveClassId);
                return new SessionCorrectionDto
                {
                    CorrectionId = x.r.ClassSessionCorrectionId, LiveClassId = x.r.LiveClassId, MentorId = x.r.MentorId,
                    MentorName = $"{x.FirstName} {x.LastName}".Trim(), ClassTitle = x.ClassTitle, BatchName = x.BatchName,
                    Date = DateText(x.ScheduledDate), ScheduledStart = TimeText(x.StartTime), ScheduledEnd = TimeText(x.EndTime),
                    RequestedStartUtc = ProgressTime.AsUtc(x.r.RequestedStartUtc), RequestedEndUtc = ProgressTime.AsUtc(x.r.RequestedEndUtc),
                    RequestedMinutes = (int)(x.r.RequestedEndUtc - x.r.RequestedStartUtc).TotalMinutes,
                    RecordedStartUtc = ProgressTime.AsUtc(approved ? x.r.OriginalStartUtc : session?.StartedAtUtc),
                    RecordedEndUtc = ProgressTime.AsUtc(approved ? x.r.OriginalEndUtc : session?.EndedAtUtc),
                    Reason = x.r.Reason, Status = x.r.Status, RequestedAtUtc = ProgressTime.AsUtc(x.r.RequestedAtUtc),
                    ReviewedAtUtc = ProgressTime.AsUtc(x.r.ReviewedAtUtc), ReviewNote = x.r.ReviewNote,
                };
            }).ToList();
        }

        public async Task<SessionCorrectionDto> RequestCorrectionAsync(ProgressActor actor, int liveClassId, CreateSessionCorrectionDto dto, CancellationToken ct = default)
        {
            var mentorId = RequireMentor(actor);
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_CORRECTION", "Correction details are required.");
            var c = await ClassAsync(actor, liveClassId, ct);
            if (c.MentorId != mentorId)
                throw ModuleProgressException.Forbidden("You can only correct classes you teach.");

            var start = ParseTime(dto.Start, "start");
            var end = ParseTime(dto.End, "end");
            var reason = Required(dto.Reason, "A reason");
            if (end <= start) throw ModuleProgressException.Invalid("INVALID_TIME", "The end time must be after the start time.");
            if ((end - start).TotalHours > 8) throw ModuleProgressException.Invalid("INVALID_TIME", "A class can be at most 8 hours long.");
            if (c.ScheduledDate.Date + end > LocalNow) throw ModuleProgressException.Invalid("IN_FUTURE", "The corrected time can't be in the future.");

            await CorrectableSessionAsync(c, ct);
            if (await _db.ClassSessionCorrections.AnyAsync(r => r.LiveClassId == liveClassId && r.Status == ReviewStatus.Pending, ct))
                throw ModuleProgressException.Conflict("CORRECTION_PENDING", "A correction for this class is already waiting for review.");

            var startUtc = ToUtc(c.ScheduledDate.Date + start);
            var endUtc = ToUtc(c.ScheduledDate.Date + end);
            await EnsureNoOverlapAsync(mentorId, liveClassId, startUtc, endUtc, ct);

            var request = new ClassSessionCorrection
            {
                OrganizationId = actor.OrganizationId, LiveClassId = liveClassId, MentorId = mentorId,
                RequestedStartUtc = startUtc, RequestedEndUtc = endUtc, Reason = reason, RequestedAtUtc = UtcNow,
            };
            _db.ClassSessionCorrections.Add(request);
            await _db.SaveChangesAsync(ct);
            return (await CorrectionsAsync(_db.ClassSessionCorrections.Where(r => r.ClassSessionCorrectionId == request.ClassSessionCorrectionId), ct)).Single();
        }

        /// <summary>
        /// The session to correct, or null for a class that was reported without a check-in. A class still running
        /// (or with a missed check-out) must be ended first, because End Class files its completion report.
        /// </summary>
        private async Task<ClassSession?> CorrectableSessionAsync(LiveClass c, CancellationToken ct)
        {
            if (c.Status == "Cancelled") throw ModuleProgressException.Conflict("CLASS_CANCELLED", "This class was cancelled.");
            var session = await _db.ClassSessions.FirstOrDefaultAsync(s => s.LiveClassId == c.LiveClassId, ct);
            if (session != null)
                return session.Status == ClassSessionStatus.Ended
                    ? session
                    : throw ModuleProgressException.Conflict("END_CLASS_FIRST", "End the class first, then ask for a correction.");
            if (!await _db.ClassCompletionReports.AnyAsync(r => r.LiveClassId == c.LiveClassId && r.Status != ClassReportStatus.NotConducted, ct))
                throw ModuleProgressException.Conflict("NOT_HELD", "Only a class with a completion report can be corrected.");
            return null;
        }

        private async Task EnsureNoOverlapAsync(int mentorId, int liveClassId, DateTime startUtc, DateTime endUtc, CancellationToken ct)
        {
            var other = await (
                from s in _db.ClassSessions.AsNoTracking()
                join c in _db.LiveClasses on s.LiveClassId equals c.LiveClassId
                where s.MentorId == mentorId && s.LiveClassId != liveClassId && s.Verification != SessionVerification.Rejected &&
                      s.StartedAtUtc < endUtc && s.EndedAtUtc != null && s.EndedAtUtc > startUtc
                select c.ClassTitle).FirstOrDefaultAsync(ct);
            if (other != null)
                throw ModuleProgressException.Conflict("OVERLAPS_SESSION", $"These times overlap the recorded class \"{other}\".");
        }

        public async Task WithdrawCorrectionAsync(ProgressActor actor, int correctionId, CancellationToken ct = default)
        {
            var mentorId = RequireMentor(actor);
            var r = await _db.ClassSessionCorrections.FirstOrDefaultAsync(x =>
                        x.ClassSessionCorrectionId == correctionId && x.OrganizationId == actor.OrganizationId && x.MentorId == mentorId, ct)
                    ?? throw ModuleProgressException.NotFound("Correction");
            RequirePending(r.Status);
            r.Status = ReviewStatus.Withdrawn;
            await SaveDecisionAsync(ct);
        }

        public async Task ReviewCorrectionAsync(ProgressActor actor, int correctionId, ReviewDecisionDto dto, CancellationToken ct = default)
        {
            RequireInstitute(actor);
            var note = Note(dto);
            var r = await _db.ClassSessionCorrections.FirstOrDefaultAsync(x =>
                        x.ClassSessionCorrectionId == correctionId && x.OrganizationId == actor.OrganizationId, ct)
                    ?? throw ModuleProgressException.NotFound("Correction");
            RequirePending(r.Status);

            if (dto.Approve)
            {
                var c = await ClassAsync(actor, r.LiveClassId, ct);
                var session = await CorrectableSessionAsync(c, ct);
                await EnsureNoOverlapAsync(r.MentorId, r.LiveClassId, r.RequestedStartUtc, r.RequestedEndUtc, ct);

                var minutes = (int)(r.RequestedEndUtc - r.RequestedStartUtc).TotalMinutes;
                r.OriginalStartUtc = session?.StartedAtUtc;
                r.OriginalEndUtc = session?.EndedAtUtc;
                if (session == null)
                {
                    session = new ClassSession
                    {
                        OrganizationId = actor.OrganizationId, LiveClassId = c.LiveClassId, MentorId = r.MentorId,
                        ScheduledMinutes = Length(c.StartTime, c.EndTime), StartedBy = $"Mentor:{r.MentorId}", EndedBy = $"Mentor:{r.MentorId}",
                    };
                    _db.ClassSessions.Add(session);
                }
                session.Status = ClassSessionStatus.Ended;
                session.ActiveMentorId = null;
                session.StartedAtUtc = r.RequestedStartUtc;
                session.EndedAtUtc = r.RequestedEndUtc;
                session.ActualMinutes = minutes;
                session.CreditedMinutes = Math.Min(minutes, session.ScheduledMinutes + await OvertimeAsync(actor.OrganizationId, ct));
                session.Verification = SessionVerification.Verified;
                session.ReviewedBy = actor.Key;
                session.ReviewedAtUtc = UtcNow;
                session.ReviewNote = note;
                session.UpdatedAtUtc = UtcNow;
            }

            r.Status = dto.Approve ? ReviewStatus.Approved : ReviewStatus.Rejected;
            r.ReviewedBy = actor.Key;
            r.ReviewedAtUtc = UtcNow;
            r.ReviewNote = note;
            Audit(actor, "SessionCorrection", correctionId, r.Status, new
            {
                r.LiveClassId, r.MentorId, r.OriginalStartUtc, r.OriginalEndUtc, r.RequestedStartUtc, r.RequestedEndUtc, note,
            });
            await SaveDecisionAsync(ct);
        }

        // ── Flagged and pending sessions ─────────────────────────────────────────────────────────

        public async Task ReviewSessionAsync(ProgressActor actor, int classSessionId, ReviewDecisionDto dto, CancellationToken ct = default)
        {
            RequireInstitute(actor);
            var note = Note(dto);
            var s = await _db.ClassSessions.FirstOrDefaultAsync(x =>
                        x.ClassSessionId == classSessionId && x.OrganizationId == actor.OrganizationId, ct)
                    ?? throw ModuleProgressException.NotFound("Class session");
            if (s.Status != ClassSessionStatus.Ended)
                throw ModuleProgressException.Conflict("NOT_ENDED", "The mentor has to end this class before it can be reviewed.");

            var before = new { s.Verification, s.CreditedMinutes };
            if (dto.Approve)
            {
                var most = Math.Min(s.ActualMinutes ?? 0, s.ScheduledMinutes + await OvertimeAsync(actor.OrganizationId, ct));
                var credited = dto.CreditedMinutes ?? most;
                if (credited < 0 || credited > most)
                    throw ModuleProgressException.Invalid("INVALID_MINUTES", $"This session can count for at most {most} minutes.");
                s.CreditedMinutes = credited;
            }
            s.Verification = dto.Approve ? SessionVerification.Verified : SessionVerification.Rejected;
            s.ReviewedBy = actor.Key;
            s.ReviewedAtUtc = UtcNow;
            s.ReviewNote = note;
            s.UpdatedAtUtc = UtcNow;
            Audit(actor, "ClassSession", s.ClassSessionId, s.Verification, new { s.LiveClassId, s.MentorId, s.Flags, before, s.CreditedMinutes, note });
            await SaveDecisionAsync(ct);
        }

        // ── Additional academic work ─────────────────────────────────────────────────────────────

        public async Task<List<WorkLogDto>> MyWorkLogsAsync(ProgressActor actor, string from, string to, CancellationToken ct = default)
        {
            var mentorId = RequireMentor(actor);
            var (f, t) = Range(from, to);
            return await WorkLogsAsync(_db.MentorWorkLogs.Where(w =>
                w.OrganizationId == actor.OrganizationId && w.MentorId == mentorId && w.WorkDate >= f && w.WorkDate <= t &&
                w.Status != ReviewStatus.Withdrawn), ct);
        }

        private async Task<List<WorkLogDto>> WorkLogsAsync(IQueryable<MentorWorkLog> source, CancellationToken ct)
        {
            var rows = await (
                from w in source.AsNoTracking()
                join m in _db.Mentors on w.MentorId equals m.MentorId
                orderby w.WorkDate descending, w.MentorWorkLogId descending
                select new { w, m.FirstName, m.LastName }).ToListAsync(ct);
            return rows.Select(x => new WorkLogDto
            {
                WorkLogId = x.w.MentorWorkLogId, MentorId = x.w.MentorId, MentorName = $"{x.FirstName} {x.LastName}".Trim(),
                Activity = x.w.Activity, Date = DateText(x.w.WorkDate), Minutes = x.w.Minutes, Description = x.w.Description,
                Status = x.w.Status, ReviewNote = x.w.ReviewNote,
            }).ToList();
        }

        public async Task<WorkLogDto> AddWorkLogAsync(ProgressActor actor, CreateWorkLogDto dto, CancellationToken ct = default)
        {
            var mentorId = RequireMentor(actor);
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_WORK", "Work details are required.");
            var activity = WorkActivity.All.FirstOrDefault(a => a.Equals(dto.Activity?.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw ModuleProgressException.Invalid("INVALID_ACTIVITY", "Choose the kind of work.");
            var date = ParseDate(dto.Date, "date");
            if (date > LocalNow.Date) throw ModuleProgressException.Invalid("IN_FUTURE", "Work can't be logged for a future date.");
            if (dto.Minutes < 5 || dto.Minutes > 720)
                throw ModuleProgressException.Invalid("INVALID_MINUTES", "Enter between 5 minutes and 12 hours.");
            var description = Required(dto.Description, "A description");
            var sameDay = await _db.MentorWorkLogs
                .Where(w => w.MentorId == mentorId && w.WorkDate == date && (w.Status == ReviewStatus.Pending || w.Status == ReviewStatus.Approved))
                .SumAsync(w => w.Minutes, ct);
            if (sameDay + dto.Minutes > 24 * 60)
                throw ModuleProgressException.Invalid("INVALID_MINUTES", "That adds up to more than 24 hours on one day.");

            var log = new MentorWorkLog
            {
                OrganizationId = actor.OrganizationId, MentorId = mentorId, Activity = activity, WorkDate = date,
                Minutes = dto.Minutes, Description = description, CreatedAtUtc = UtcNow,
            };
            _db.MentorWorkLogs.Add(log);
            await _db.SaveChangesAsync(ct);
            return (await WorkLogsAsync(_db.MentorWorkLogs.Where(w => w.MentorWorkLogId == log.MentorWorkLogId), ct)).Single();
        }

        public async Task WithdrawWorkLogAsync(ProgressActor actor, int workLogId, CancellationToken ct = default)
        {
            var mentorId = RequireMentor(actor);
            var w = await _db.MentorWorkLogs.FirstOrDefaultAsync(x =>
                        x.MentorWorkLogId == workLogId && x.OrganizationId == actor.OrganizationId && x.MentorId == mentorId, ct)
                    ?? throw ModuleProgressException.NotFound("Work entry");
            RequirePending(w.Status);
            w.Status = ReviewStatus.Withdrawn;
            await SaveDecisionAsync(ct);
        }

        public async Task ReviewWorkLogAsync(ProgressActor actor, int workLogId, ReviewDecisionDto dto, CancellationToken ct = default)
        {
            RequireInstitute(actor);
            var note = Note(dto);
            var w = await _db.MentorWorkLogs.FirstOrDefaultAsync(x => x.MentorWorkLogId == workLogId && x.OrganizationId == actor.OrganizationId, ct)
                    ?? throw ModuleProgressException.NotFound("Work entry");
            RequirePending(w.Status);
            w.Status = dto.Approve ? ReviewStatus.Approved : ReviewStatus.Rejected;
            w.ReviewedBy = actor.Key;
            w.ReviewedAtUtc = UtcNow;
            w.ReviewNote = note;
            Audit(actor, "MentorWorkLog", workLogId, w.Status, new { w.MentorId, w.Activity, w.Minutes, note });
            await SaveDecisionAsync(ct);
        }

        // ── Review queue ─────────────────────────────────────────────────────────────────────────

        private IQueryable<ClassSession> WaitingSessions(int organizationId) => _db.ClassSessions.Where(s =>
            s.OrganizationId == organizationId && s.Status == ClassSessionStatus.Ended &&
            (s.Verification == SessionVerification.Flagged || s.Verification == SessionVerification.Pending));

        public async Task<ReviewQueueDto> QueueAsync(ProgressActor actor, CancellationToken ct = default)
        {
            RequireInstitute(actor);
            var org = actor.OrganizationId;
            var sessions = await (
                from s in WaitingSessions(org).AsNoTracking()
                join c in _db.LiveClasses on s.LiveClassId equals c.LiveClassId
                join b in _db.Batches on c.BatchId equals b.BatchId
                join m in _db.Mentors on s.MentorId equals m.MentorId
                orderby s.StartedAtUtc descending
                select new { s, c.ClassTitle, b.BatchName, m.FirstName, m.LastName, c.ScheduledDate, c.StartTime, c.EndTime })
                .Take(200).ToListAsync(ct);
            return new ReviewQueueDto
            {
                Sessions = sessions.Select(r =>
                {
                    var row = new TeachingSessionRowDto
                    {
                        ClassTitle = r.ClassTitle, BatchName = r.BatchName, MentorName = $"{r.FirstName} {r.LastName}".Trim(),
                        Date = DateText(r.ScheduledDate), Start = TimeText(r.StartTime), End = TimeText(r.EndTime),
                    };
                    ClassSessionService.Fill(row, r.s);
                    return row;
                }).ToList(),
                Corrections = await CorrectionsAsync(_db.ClassSessionCorrections.Where(c => c.OrganizationId == org && c.Status == ReviewStatus.Pending), ct),
                WorkLogs = await WorkLogsAsync(_db.MentorWorkLogs.Where(w => w.OrganizationId == org && w.Status == ReviewStatus.Pending), ct),
            };
        }

        // ── Overview and workload report ─────────────────────────────────────────────────────────

        public async Task<InstituteOverviewDto> OverviewAsync(ProgressActor actor, string from, string to, int? mentorId, int? courseId, int? batchId, CancellationToken ct = default)
        {
            RequireInstitute(actor);
            var (f, t) = Range(from, to);
            var endExclusive = t.AddDays(1);
            var org = actor.OrganizationId;
            var now = LocalNow;

            var rows = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches on c.BatchId equals b.BatchId
                join co in _db.Courses on c.CourseId equals co.CourseId
                join m in _db.CourseModules on c.ModuleId equals m.ModuleId into mj
                from m in mj.DefaultIfEmpty()
                join tp in _db.CourseTopics on c.TopicId equals tp.TopicId into tj
                from tp in tj.DefaultIfEmpty()
                where b.OrganizationId == org && c.ScheduledDate >= f && c.ScheduledDate < endExclusive &&
                      (mentorId == null || c.MentorId == mentorId) && (courseId == null || c.CourseId == courseId) &&
                      (batchId == null || c.BatchId == batchId)
                orderby c.ScheduledDate, c.StartTime
                select new
                {
                    c.LiveClassId, c.ClassTitle, c.CourseId, co.CourseName, c.BatchId, b.BatchName, c.ModuleId, c.MentorId,
                    ModuleNumber = m == null ? (int?)null : m.ModuleNumber, ModuleName = m == null ? null : m.ModuleName,
                    TopicName = tp == null ? null : tp.TopicName, c.TopicId,
                    c.ScheduledDate, c.StartTime, c.EndTime, c.Status, c.ClassType, c.MeetingPlatform, c.DeliveryMode, c.Classroom, c.SeriesId, c.ScheduleVersion,
                }).ToListAsync(ct);

            var ids = rows.Select(r => r.LiveClassId).ToList();
            var reports = await _db.ClassCompletionReports.AsNoTracking().Where(r => ids.Contains(r.LiveClassId))
                .ToDictionaryAsync(r => r.LiveClassId, r => r.Status, ct);
            var sessions = await _db.ClassSessions.AsNoTracking().Where(s => ids.Contains(s.LiveClassId))
                .ToDictionaryAsync(s => s.LiveClassId, ct);

            // Mentors of this institute, plus removed ones who still have classes in the range.
            var teaching = rows.Select(r => r.MentorId).Distinct().ToList();
            var mentors = await _db.Mentors.AsNoTracking()
                .Where(m => m.OrganizationId == org && (!m.IsDeleted || teaching.Contains(m.MentorId)) && (mentorId == null || m.MentorId == mentorId))
                .OrderBy(m => m.FirstName).ThenBy(m => m.LastName)
                .Select(m => new { m.MentorId, m.FirstName, m.LastName }).ToListAsync(ct);
            var names = mentors.ToDictionary(m => m.MentorId, m => $"{m.FirstName} {m.LastName}".Trim());

            var classes = rows.Select(r =>
            {
                var session = sessions.GetValueOrDefault(r.LiveClassId);
                var report = reports.GetValueOrDefault(r.LiveClassId);
                return new InstituteClassDto
                {
                    LiveClassId = r.LiveClassId, ClassTitle = r.ClassTitle, CourseId = r.CourseId, CourseName = r.CourseName,
                    BatchId = r.BatchId, BatchName = r.BatchName, ModuleId = r.ModuleId, ModuleNumber = r.ModuleNumber, ModuleName = r.ModuleName,
                    TopicId = r.TopicId, TopicName = r.TopicName, Date = DateText(r.ScheduledDate), Start = TimeText(r.StartTime), End = TimeText(r.EndTime),
                    Status = r.Status, ClassType = r.ClassType, MeetingPlatform = r.MeetingPlatform, ReportStatus = report,
                    DeliveryMode = r.DeliveryMode, Classroom = r.Classroom, SeriesId = r.SeriesId, Version = r.ScheduleVersion,
                    CanChange = r.Status == "Scheduled" && report == null,
                    MentorId = r.MentorId, MentorName = names.GetValueOrDefault(r.MentorId, "—"),
                    Outcome = Outcome(r.Status, report, session != null, r.ScheduledDate.Date + r.EndTime < now),
                    ScheduledMinutes = Length(r.StartTime, r.EndTime),
                    ActualMinutes = session?.ActualMinutes, Verification = session?.Verification,
                    VerifiedMinutes = session?.Verification == SessionVerification.Verified ? session.CreditedMinutes : 0,
                };
            }).ToList();

            var includeWork = courseId == null && batchId == null;
            var work = await _db.MentorWorkLogs.AsNoTracking()
                .Where(w => includeWork && w.OrganizationId == org && w.Status == ReviewStatus.Approved && w.WorkDate >= f && w.WorkDate <= t &&
                            (mentorId == null || w.MentorId == mentorId))
                .Select(w => new { w.MentorId, w.Activity, w.Minutes }).ToListAsync(ct);

            var dto = new InstituteOverviewDto
            {
                From = DateText(f), To = DateText(t), Classes = classes, IncludesAdditionalWork = includeWork,
                InProgress = classes.Count(c => c.Outcome == ClassOutcome.InProgress),
                Upcoming = classes.Count(c => c.Outcome == ClassOutcome.Scheduled),
                Completed = classes.Count(c => Held(c.Outcome)),
                Missed = classes.Count(c => c.Outcome == ClassOutcome.Missed),
                Cancelled = classes.Count(c => c.Outcome == ClassOutcome.Cancelled),
                VerifiedMinutes = classes.Sum(c => c.VerifiedMinutes),
                PendingReviews = await WaitingSessions(org).CountAsync(ct)
                    + await _db.ClassSessionCorrections.CountAsync(c => c.OrganizationId == org && c.Status == ReviewStatus.Pending, ct)
                    + await _db.MentorWorkLogs.CountAsync(w => w.OrganizationId == org && w.Status == ReviewStatus.Pending, ct),
            };
            foreach (var m in mentors)
            {
                var own = classes.Where(c => c.MentorId == m.MentorId).ToList();
                if (!includeWork && own.Count == 0) continue; // a course/batch report lists only its mentors
                int Work(string activity) => work.Where(w => w.MentorId == m.MentorId && w.Activity == activity).Sum(w => w.Minutes);
                var row = new MentorWorkloadDto
                {
                    MentorId = m.MentorId, MentorName = names[m.MentorId],
                    CompletedClasses = own.Count(c => Held(c.Outcome)),
                    UpcomingClasses = own.Count(c => c.Outcome == ClassOutcome.Scheduled),
                    CancelledClasses = own.Count(c => c.Outcome == ClassOutcome.Cancelled),
                    MissedClasses = own.Count(c => c.Outcome == ClassOutcome.Missed),
                    ScheduledMinutes = own.Where(c => c.Outcome != ClassOutcome.Cancelled).Sum(c => c.ScheduledMinutes),
                    ActualMinutes = own.Sum(c => c.ActualMinutes ?? 0),
                    VerifiedMinutes = own.Sum(c => c.VerifiedMinutes),
                    UnverifiedMinutes = own.Where(c => c.Verification is SessionVerification.Flagged or SessionVerification.Pending).Sum(c => c.ActualMinutes ?? 0),
                    AssessmentMinutes = Work(WorkActivity.AssessmentEvaluation),
                    DoubtMinutes = Work(WorkActivity.DoubtClarification),
                    PreparationMinutes = Work(WorkActivity.ContentPreparation),
                    OtherMinutes = Work(WorkActivity.Other),
                };
                row.TotalApprovedMinutes = row.VerifiedMinutes + row.AssessmentMinutes + row.DoubtMinutes + row.PreparationMinutes + row.OtherMinutes;
                dto.Mentors.Add(row);
            }
            return dto;
        }

        private static bool Held(string outcome) => outcome is ClassOutcome.Completed or ClassOutcome.PartiallyCompleted;

        internal static string Outcome(string status, string? report, bool hasSession, bool past) =>
            status == "Cancelled" ? ClassOutcome.Cancelled
            : report == ClassReportStatus.NotConducted ? ClassOutcome.Missed
            : report == ClassReportStatus.PartiallyCompleted ? ClassOutcome.PartiallyCompleted
            : report != null || status == "Completed" ? ClassOutcome.Completed
            : status == "Live" || hasSession ? ClassOutcome.InProgress
            : past ? ClassOutcome.Missed
            : ClassOutcome.Scheduled;

        // ── Mentor availability for a day ────────────────────────────────────────────────────────

        public async Task<InstituteDayDto> MentorDayAsync(ProgressActor actor, string date, string? start, string? end, CancellationToken ct = default)
        {
            RequireInstitute(actor);
            var day = ParseDate(date, "date");
            var next = day.AddDays(1);
            var org = actor.OrganizationId;
            (TimeSpan Start, TimeSpan End)? asked = null;
            if (!string.IsNullOrWhiteSpace(start) && !string.IsNullOrWhiteSpace(end))
            {
                asked = (ParseTime(start, "start"), ParseTime(end, "end"));
                if (asked.Value.End <= asked.Value.Start) throw ModuleProgressException.Invalid("INVALID_TIME", "The end time must be after the start time.");
            }

            var mentors = await _db.Mentors.AsNoTracking().Where(m => m.OrganizationId == org && !m.IsDeleted)
                .OrderBy(m => m.FirstName).ThenBy(m => m.LastName).Select(m => new { m.MentorId, m.FirstName, m.LastName }).ToListAsync(ct);
            var slots = (await _db.MentorAvailabilitySlots.AsNoTracking().Where(s => s.OrganizationId == org).ToListAsync(ct)).ToLookup(s => s.MentorId);
            var exceptions = (await _db.MentorAvailabilityExceptions.AsNoTracking()
                .Where(e => e.OrganizationId == org && e.StartDate <= day && e.EndDate >= day).ToListAsync(ct)).ToLookup(e => e.MentorId);
            var classes = (await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches on c.BatchId equals b.BatchId
                where b.OrganizationId == org && c.ScheduledDate >= day && c.ScheduledDate < next && c.Status != "Cancelled"
                orderby c.StartTime
                select new { c.MentorId, c.ClassTitle, b.BatchName, c.StartTime, c.EndTime }).ToListAsync(ct)).ToLookup(c => c.MentorId);
            var holiday = await _db.HrCalendarEvents.AsNoTracking()
                .Where(e => e.OrganizationId == org && !e.IsDeleted && e.EventType == "HOLIDAY" && e.StartDateTime < next && e.EndDateTime >= day)
                .Select(e => e.Title).FirstOrDefaultAsync(ct);

            return new InstituteDayDto
            {
                Date = DateText(day), Holiday = holiday,
                Mentors = mentors.Select(m =>
                {
                    var own = slots[m.MentorId].ToList();
                    var changes = exceptions[m.MentorId].ToList();
                    var open = AvailableOn(day, own, changes);
                    return new MentorDayDto
                    {
                        MentorId = m.MentorId, MentorName = $"{m.FirstName} {m.LastName}".Trim(),
                        HasAvailability = own.Count > 0 || changes.Count > 0,
                        OnLeave = changes.Any(e => e.Kind == AvailabilityExceptionKind.Leave && e.StartTime == null),
                        Available = open.Select(o => new TimeRangeDto { Start = TimeText(o.Start), End = TimeText(o.End) }).ToList(),
                        Classes = classes[m.MentorId].Select(c => new BusyClassDto
                        {
                            ClassTitle = c.ClassTitle, BatchName = c.BatchName, Start = TimeText(c.StartTime), End = TimeText(c.EndTime),
                        }).ToList(),
                        FreeForTime = asked is { } a
                            ? holiday == null && open.Any(o => o.Start <= a.Start && a.End <= o.End) &&
                              !classes[m.MentorId].Any(c => c.StartTime < a.End && a.Start < c.EndTime)
                            : null,
                    };
                }).ToList(),
            };
        }
    }
}
