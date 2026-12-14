using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.DTOs.ModuleProgress;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.ModuleProgress;
using TalentSphereAPI.Services.ModuleProgress;
using static TalentSphereAPI.Services.CoursePlanning.CoursePlanningService;

namespace TalentSphereAPI.Services.CoursePlanning
{
    /// <summary>Who is calling from where: recorded on check-in and check-out.</summary>
    public record SessionClient(string? Ip, string? Device);

    public interface IClassSessionService
    {
        Task<ClassroomDto> GetClassroomAsync(ProgressActor actor, int liveClassId, CancellationToken ct = default);
        Task<ClassroomDto?> GetActiveAsync(ProgressActor actor, CancellationToken ct = default);
        Task<ClassroomDto> StartAsync(ProgressActor actor, int liveClassId, SessionClient client, CancellationToken ct = default);
        Task<ClassroomDto> EndAsync(ProgressActor actor, int liveClassId, EndClassDto dto, SessionClient client, CancellationToken ct = default);
        Task<TeachingHoursDto> TeachingHoursAsync(ProgressActor actor, int? mentorId, string from, string to, CancellationToken ct = default);
        Task<TeachingPolicyDto> GetPolicyAsync(ProgressActor actor, CancellationToken ct = default);
        Task<TeachingPolicyDto> SavePolicyAsync(ProgressActor actor, TeachingPolicyDto dto, CancellationToken ct = default);
    }

    /// <summary>
    /// Class-level check-in and check-out for mentors. Start Class records the actual start on the server clock
    /// (one active session per mentor, enforced by a unique index); End Class records the end, writes the
    /// completion report (which drives topic, module and course progress) in the same transaction, and works out
    /// the teaching time the session can count for. Only verified sessions count as teaching hours: sessions with
    /// flags (late start, short class, missed check-out…) wait for an institute admin. This is separate from
    /// employee day attendance and from mentor availability.
    /// </summary>
    public class ClassSessionService : IClassSessionService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILiveClassService _liveClasses;
        private readonly IModuleProgressService _progress;
        private readonly IAttendanceService _attendance;
        private readonly TimeProvider _time;

        public ClassSessionService(ApplicationDbContext db, ILiveClassService liveClasses, IModuleProgressService progress,
            IAttendanceService attendance, TimeProvider? time = null)
        {
            _db = db;
            _liveClasses = liveClasses;
            _progress = progress;
            _attendance = attendance;
            _time = time ?? TimeProvider.System;
        }

        private DateTime LocalNow => _time.GetLocalNow().DateTime;
        private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;
        private TimeSpan LocalOffset => _time.GetLocalNow().Offset;

        // ── Reads ────────────────────────────────────────────────────────────────────────────────

        public async Task<ClassroomDto> GetClassroomAsync(ProgressActor actor, int liveClassId, CancellationToken ct = default)
        {
            var c = await ClassOfOrgAsync(actor, liveClassId, ct);
            if (actor.Kind == ProgressActorKind.Mentor && c.MentorId != actor.MentorId)
                throw ModuleProgressException.Forbidden("You can only open classes you teach.");
            var policy = await PolicyAsync(actor.OrganizationId, ct);
            await CloseStaleAsync(c.MentorId, policy, ct);
            return await BuildAsync(actor, c, policy, ct);
        }

        public async Task<ClassroomDto?> GetActiveAsync(ProgressActor actor, CancellationToken ct = default)
        {
            if (actor.Kind != ProgressActorKind.Mentor || actor.MentorId is not int mentorId)
                return null;
            var policy = await PolicyAsync(actor.OrganizationId, ct);
            await CloseStaleAsync(mentorId, policy, ct);
            var classId = await _db.ClassSessions.AsNoTracking()
                .Where(s => s.ActiveMentorId == mentorId && s.OrganizationId == actor.OrganizationId)
                .Select(s => (int?)s.LiveClassId).FirstOrDefaultAsync(ct);
            if (classId == null)
                return null;
            var c = await ClassOfOrgAsync(actor, classId.Value, ct);
            return await BuildAsync(actor, c, policy, ct);
        }

        // ── Start Class ──────────────────────────────────────────────────────────────────────────

        public async Task<ClassroomDto> StartAsync(ProgressActor actor, int liveClassId, SessionClient client, CancellationToken ct = default)
        {
            var mentorId = OwnMentor(actor);
            var c = await ClassOfOrgAsync(actor, liveClassId, ct);
            if (c.MentorId != mentorId)
                throw ModuleProgressException.Forbidden("You can only start classes you teach.");

            // HRMS Phase 0 (B4): a resigned or deactivated mentor cannot start a teaching session.
            var employeeStatus = await (
                from m in _db.Mentors.AsNoTracking()
                join e in _db.Employees.AsNoTracking() on m.EmployeeId equals e.EmployeeId
                where m.MentorId == mentorId
                select e.Status).FirstOrDefaultAsync(ct);
            if (TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(employeeStatus))
                throw ModuleProgressException.Forbidden(TalentSphereAPI.Services.Staff.StaffStatus.BlockedMessage);

            var policy = await PolicyAsync(actor.OrganizationId, ct);
            await CloseStaleAsync(mentorId, policy, ct);

            var existing = await _db.ClassSessions.AsNoTracking().FirstOrDefaultAsync(s => s.LiveClassId == liveClassId, ct);
            if (existing != null)
            {
                // Idempotent: a repeated Start (double click, second tab) returns the running session.
                if (existing.Status == ClassSessionStatus.Active)
                    return await BuildAsync(actor, c, policy, ct);
                throw ModuleProgressException.Conflict("SESSION_CLOSED", "This class has already been checked out.");
            }
            if (await CannotStartAsync(c, policy, ct) is string reason)
                throw ModuleProgressException.Conflict("CANNOT_START", reason);

            var other = await (
                from s in _db.ClassSessions.AsNoTracking()
                join lc in _db.LiveClasses on s.LiveClassId equals lc.LiveClassId
                where s.ActiveMentorId == mentorId
                select lc.ClassTitle).FirstOrDefaultAsync(ct);
            if (other != null)
                throw ModuleProgressException.Conflict("ACTIVE_SESSION", $"End \"{other}\" before starting another class.");

            var session = new ClassSession
            {
                OrganizationId = actor.OrganizationId,
                LiveClassId = c.LiveClassId,
                MentorId = mentorId,
                ActiveMentorId = mentorId,
                Status = ClassSessionStatus.Active,
                Verification = SessionVerification.Pending,
                StartedAtUtc = UtcNow,
                ScheduledMinutes = Math.Max(0, (int)(c.EndTime - c.StartTime).TotalMinutes),
                StartIp = Clip(client.Ip, 64),
                StartDevice = Clip(client.Device, 300),
                StartedBy = actor.Key,
                UpdatedAtUtc = UtcNow,
            };
            if (LocalNow > c.ScheduledDate.Date + c.StartTime + TimeSpan.FromMinutes(policy.LateStartGraceMinutes))
                session.Flags = SessionFlags.LateStart;
            _db.ClassSessions.Add(session);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Lost a race: another request started this class, or another class for this mentor.
                _db.Entry(session).State = EntityState.Detached;
                throw ModuleProgressException.Conflict("ACTIVE_SESSION", "Another class was started at the same moment. Refresh and try again.");
            }

            try
            {
                if (c.Status == "Scheduled")
                    await MarkLiveAsync(c, actor, ct);
            }
            catch
            {
                // The class could not go live (e.g. no meeting link): undo the check-in so it can be retried.
                _db.ClassSessions.Remove(session);
                await _db.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            return await BuildAsync(actor, await ReloadAsync(c.LiveClassId, ct), policy, ct);
        }

        private async Task MarkLiveAsync(LiveClass c, ProgressActor actor, CancellationToken ct)
        {
            if (!string.IsNullOrWhiteSpace(c.MeetingLink))
            {
                // Online: the existing flow creates attendance rows and tells the students the class has started.
                await Guard(() => _liveClasses.StartClassAsync(c.LiveClassId, actor));
                return;
            }
            if (c.DeliveryMode == DeliveryModes.Online)
                throw ModuleProgressException.Invalid("NO_MEETING_LINK", "This online class has no meeting link yet. Add one before starting.");

            // In person: no meeting to open; attendance is taken in the room.
            await _attendance.CreateAttendanceForLiveClassAsync(c.LiveClassId);
            var tracked = await _db.LiveClasses.FirstAsync(x => x.LiveClassId == c.LiveClassId, ct);
            tracked.Status = "Live";
            tracked.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        // ── End Class ────────────────────────────────────────────────────────────────────────────

        public async Task<ClassroomDto> EndAsync(ProgressActor actor, int liveClassId, EndClassDto dto, SessionClient client, CancellationToken ct = default)
        {
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_END", "Completion details are required.");
            var mentorId = OwnMentor(actor);
            var c = await ClassOfOrgAsync(actor, liveClassId, ct);
            if (c.MentorId != mentorId)
                throw ModuleProgressException.Forbidden("You can only end classes you teach.");
            var policy = await PolicyAsync(actor.OrganizationId, ct);

            var session = await _db.ClassSessions.FirstOrDefaultAsync(s => s.LiveClassId == liveClassId, ct)
                ?? throw ModuleProgressException.Conflict("NOT_STARTED", "This class hasn't been started with Start Class.");
            if (session.Status == ClassSessionStatus.Ended)
                return await BuildAsync(actor, c, policy, ct); // idempotent repeat

            var status = ClassReportStatus.All.FirstOrDefault(s => s.Equals(dto.Status?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (status is null || status == ClassReportStatus.NotConducted)
                throw ModuleProgressException.Invalid("INVALID_REPORT_STATUS", "Choose whether the class fully or partly completed its topics.");
            var notes = Text(dto.Notes, 2000, "Notes");
            var homework = Text(dto.Homework, 1000, "Homework");

            var endedUtc = UtcNow;
            var actual = Math.Max(0, (int)Math.Floor((endedUtc - session.StartedAtUtc).TotalMinutes));
            var flags = (session.Flags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var minimum = Math.Max(policy.MinDurationMinutes, session.ScheduledMinutes * policy.MinDurationPercent / 100);
            if (actual < minimum) flags.Add(SessionFlags.ShortClass);
            var endedLocal = endedUtc + LocalOffset;
            if (session.Status == ClassSessionStatus.MissedCheckout ||
                endedLocal > c.ScheduledDate.Date + c.EndTime + TimeSpan.FromMinutes(policy.MissedCheckoutGraceMinutes))
                flags.Add(SessionFlags.MissedCheckout);
            if (policy.SingleDevice && !string.Equals(session.StartDevice, Clip(client.Device, 300), StringComparison.Ordinal))
                flags.Add(SessionFlags.DeviceChanged);

            session.Status = ClassSessionStatus.Ended;
            session.ActiveMentorId = null;
            session.EndedAtUtc = endedUtc;
            session.ActualMinutes = actual;
            session.CreditedMinutes = Math.Min(actual, session.ScheduledMinutes + policy.OvertimeAllowanceMinutes);
            session.Notes = notes;
            session.Homework = homework;
            session.FollowUpRequired = dto.FollowUpRequired;
            session.EndIp = Clip(client.Ip, 64);
            session.EndDevice = Clip(client.Device, 300);
            session.EndedBy = actor.Key;
            session.UpdatedAtUtc = endedUtc;
            ApplyVerification(session, flags, policy);

            // Check-out and the completion report (topics, module and course progress) succeed or fail together.
            try
            {
                await InTransactionAsync(async () =>
                {
                    // The report validates first; its save also writes the tracked session changes.
                    await _progress.SubmitReportAsync(actor, liveClassId, new SubmitClassReportDto
                    {
                        Status = status,
                        TopicIds = dto.TopicIds ?? new List<int>(),
                        Remarks = dto.Remarks,
                    }, ct);
                    await _db.SaveChangesAsync(ct);
                }, ct);
            }
            catch (Exception ex) when (ex is DbUpdateConcurrencyException or ModuleProgressException { Code: "REPORT_ALREADY_SUBMITTED" })
            {
                // A parallel End Class won: return its result instead of writing a second record.
                _db.ChangeTracker.Clear();
                var current = await _db.ClassSessions.AsNoTracking().FirstAsync(s => s.LiveClassId == liveClassId, ct);
                if (current.Status == ClassSessionStatus.Ended)
                    return await BuildAsync(actor, await ReloadAsync(liveClassId, ct), policy, ct);
                throw;
            }
            catch
            {
                _db.ChangeTracker.Clear();
                throw;
            }

            // Close the class itself: meeting attendance, status and student notifications (best effort after the
            // teaching record is safe).
            await CloseClassAsync(c, endedUtc, actor, ct);

            if (policy.RequireAttendance && !await AnyoneAttendedAsync(c, ct))
            {
                flags.Add(SessionFlags.NoAttendance);
                var tracked = await _db.ClassSessions.FirstAsync(s => s.ClassSessionId == session.ClassSessionId, ct);
                ApplyVerification(tracked, flags, policy);
                await _db.SaveChangesAsync(ct);
            }

            return await BuildAsync(actor, await ReloadAsync(liveClassId, ct), policy, ct);
        }

        private static void ApplyVerification(ClassSession session, HashSet<string> flags, TeachingPolicy policy)
        {
            session.Flags = flags.Count == 0 ? null : string.Join(",", flags.OrderBy(f => f, StringComparer.Ordinal));
            session.Verification = flags.Count > 0 ? SessionVerification.Flagged
                : policy.AutoVerifyCleanSessions ? SessionVerification.Verified
                : SessionVerification.Pending;
        }

        private async Task CloseClassAsync(LiveClass c, DateTime endedUtc, ProgressActor actor, CancellationToken ct)
        {
            if (c.Status is "Completed" or "Cancelled")
                return;
            if (!string.IsNullOrWhiteSpace(c.MeetingLink))
            {
                await Guard(() => _liveClasses.EndClassAsync(c.LiveClassId, endedUtc, actor));
                return;
            }
            var tracked = await _db.LiveClasses.FirstAsync(x => x.LiveClassId == c.LiveClassId, ct);
            tracked.Status = "Completed";
            tracked.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        private async Task<bool> AnyoneAttendedAsync(LiveClass c, CancellationToken ct)
        {
            var hasStudents = await _db.Students.AnyAsync(s => s.BatchId == c.BatchId && s.Status == "Active" && !s.IsDeleted, ct);
            if (!hasStudents) return true;
            return await _db.Attendances.AnyAsync(a => a.LiveClassId == c.LiveClassId &&
                (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late), ct);
        }

        // ── Missed check-out ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// A mentor who never pressed End Class would be locked out of every later class. Once the class is well
        /// past its scheduled end, the session is closed as a missed check-out (flagged, nothing credited) and the
        /// mentor can still end it later to file the report.
        /// </summary>
        private async Task CloseStaleAsync(int mentorId, TeachingPolicy policy, CancellationToken ct)
        {
            var active = await (
                from s in _db.ClassSessions
                join c in _db.LiveClasses on s.LiveClassId equals c.LiveClassId
                where s.ActiveMentorId == mentorId
                select new { s, c.ScheduledDate, c.EndTime }).ToListAsync(ct);
            var changed = false;
            foreach (var row in active)
            {
                if (LocalNow <= row.ScheduledDate.Date + row.EndTime + TimeSpan.FromMinutes(policy.MissedCheckoutGraceMinutes))
                    continue;
                var flags = (row.s.Flags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                flags.Add(SessionFlags.MissedCheckout);
                row.s.Status = ClassSessionStatus.MissedCheckout;
                row.s.ActiveMentorId = null;
                row.s.CreditedMinutes = 0;
                row.s.UpdatedAtUtc = UtcNow;
                ApplyVerification(row.s, flags, policy);
                changed = true;
            }
            if (changed)
                await _db.SaveChangesAsync(ct);
        }

        // ── Teaching hours ───────────────────────────────────────────────────────────────────────

        public async Task<TeachingHoursDto> TeachingHoursAsync(ProgressActor actor, int? mentorId, string from, string to, CancellationToken ct = default)
        {
            RejectStudentsHere(actor);
            var fromDate = ParseDate(from, "from");
            var toDate = ParseDate(to, "to");
            if (toDate < fromDate || (toDate - fromDate).TotalDays > 366)
                throw ModuleProgressException.Invalid("INVALID_RANGE", "Choose a range of at most one year.");
            if (actor.Kind == ProgressActorKind.Mentor)
                mentorId = OwnMentor(actor);
            else if (!actor.IsOrganizationAdmin)
                throw ModuleProgressException.Forbidden("Only institute admins can see other mentors' teaching hours.");

            var end = toDate.AddDays(1);
            var rows = await (
                from s in _db.ClassSessions.AsNoTracking()
                join c in _db.LiveClasses on s.LiveClassId equals c.LiveClassId
                join b in _db.Batches on c.BatchId equals b.BatchId
                join m in _db.Mentors on s.MentorId equals m.MentorId
                where s.OrganizationId == actor.OrganizationId && c.ScheduledDate >= fromDate && c.ScheduledDate < end &&
                      (mentorId == null || s.MentorId == mentorId)
                orderby c.ScheduledDate descending, c.StartTime descending
                select new { s, c.ClassTitle, b.BatchName, m.FirstName, m.LastName, c.ScheduledDate, c.StartTime, c.EndTime })
                .ToListAsync(ct);

            var dto = new TeachingHoursDto { From = DateText(fromDate), To = DateText(toDate), MentorId = mentorId, Sessions = rows.Count };
            foreach (var r in rows)
            {
                var row = new TeachingSessionRowDto
                {
                    ClassTitle = r.ClassTitle,
                    BatchName = r.BatchName,
                    MentorName = $"{r.FirstName} {r.LastName}".Trim(),
                    Date = DateText(r.ScheduledDate),
                    Start = TimeText(r.StartTime),
                    End = TimeText(r.EndTime),
                };
                Fill(row, r.s);
                dto.Rows.Add(row);
                dto.ScheduledMinutes += r.s.ScheduledMinutes;
                switch (r.s.Verification)
                {
                    case SessionVerification.Verified: dto.VerifiedMinutes += r.s.CreditedMinutes; break;
                    case SessionVerification.Flagged: dto.FlaggedMinutes += r.s.ActualMinutes ?? 0; break;
                    case SessionVerification.Pending when r.s.Status != ClassSessionStatus.Active: dto.PendingMinutes += r.s.CreditedMinutes; break;
                }
            }
            return dto;
        }

        // ── Policy ───────────────────────────────────────────────────────────────────────────────

        public async Task<TeachingPolicyDto> GetPolicyAsync(ProgressActor actor, CancellationToken ct = default)
        {
            RejectStudentsHere(actor);
            var saved = await _db.TeachingPolicies.AsNoTracking().AnyAsync(p => p.OrganizationId == actor.OrganizationId, ct);
            return ToDto(await PolicyAsync(actor.OrganizationId, ct), saved);
        }

        public async Task<TeachingPolicyDto> SavePolicyAsync(ProgressActor actor, TeachingPolicyDto dto, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw ModuleProgressException.Forbidden("Only institute admins can change the teaching policy.");
            if (dto == null) throw ModuleProgressException.Invalid("INVALID_POLICY", "Policy details are required.");
            static void Range(int value, int min, int max, string label)
            {
                if (value < min || value > max)
                    throw ModuleProgressException.Invalid("INVALID_POLICY", $"{label} must be between {min} and {max}.");
            }
            Range(dto.EarlyStartMinutes, 0, 120, "Early start");
            Range(dto.LateStartGraceMinutes, 0, 120, "Late start grace");
            Range(dto.MinDurationPercent, 0, 100, "Minimum duration percentage");
            Range(dto.MinDurationMinutes, 0, 240, "Minimum duration");
            Range(dto.MissedCheckoutGraceMinutes, 15, 720, "Missed check-out grace");
            Range(dto.OvertimeAllowanceMinutes, 0, 240, "Overtime allowance");

            var policy = await _db.TeachingPolicies.FirstOrDefaultAsync(p => p.OrganizationId == actor.OrganizationId, ct);
            if (policy == null)
            {
                policy = new TeachingPolicy { OrganizationId = actor.OrganizationId };
                _db.TeachingPolicies.Add(policy);
            }
            policy.EarlyStartMinutes = dto.EarlyStartMinutes;
            policy.LateStartGraceMinutes = dto.LateStartGraceMinutes;
            policy.MinDurationPercent = dto.MinDurationPercent;
            policy.MinDurationMinutes = dto.MinDurationMinutes;
            policy.MissedCheckoutGraceMinutes = dto.MissedCheckoutGraceMinutes;
            policy.OvertimeAllowanceMinutes = dto.OvertimeAllowanceMinutes;
            policy.SingleDevice = dto.SingleDevice;
            policy.RequireAttendance = dto.RequireAttendance;
            policy.AutoVerifyCleanSessions = dto.AutoVerifyCleanSessions;
            policy.UpdatedAtUtc = UtcNow;
            policy.UpdatedBy = actor.Key;
            await _db.SaveChangesAsync(ct);
            return ToDto(policy, true);
        }

        private async Task<TeachingPolicy> PolicyAsync(int organizationId, CancellationToken ct) =>
            await _db.TeachingPolicies.AsNoTracking().FirstOrDefaultAsync(p => p.OrganizationId == organizationId, ct)
            ?? new TeachingPolicy { OrganizationId = organizationId };

        private static TeachingPolicyDto ToDto(TeachingPolicy p, bool custom) => new()
        {
            EarlyStartMinutes = p.EarlyStartMinutes,
            LateStartGraceMinutes = p.LateStartGraceMinutes,
            MinDurationPercent = p.MinDurationPercent,
            MinDurationMinutes = p.MinDurationMinutes,
            MissedCheckoutGraceMinutes = p.MissedCheckoutGraceMinutes,
            OvertimeAllowanceMinutes = p.OvertimeAllowanceMinutes,
            SingleDevice = p.SingleDevice,
            RequireAttendance = p.RequireAttendance,
            AutoVerifyCleanSessions = p.AutoVerifyCleanSessions,
            IsCustom = custom,
        };

        // ── Helpers ──────────────────────────────────────────────────────────────────────────────

        private async Task<string?> CannotStartAsync(LiveClass c, TeachingPolicy policy, CancellationToken ct)
        {
            if (c.Status == "Cancelled") return "This class was cancelled.";
            if (c.Status == "Completed") return "This class has already ended.";
            if (await _db.ClassCompletionReports.AnyAsync(r => r.LiveClassId == c.LiveClassId, ct))
                return "This class already has a completion report.";
            var start = c.ScheduledDate.Date + c.StartTime;
            var end = c.ScheduledDate.Date + c.EndTime;
            if (LocalNow < start - TimeSpan.FromMinutes(policy.EarlyStartMinutes))
                return policy.EarlyStartMinutes > 0
                    ? $"You can start this class from {policy.EarlyStartMinutes} minutes before its scheduled time."
                    : "You can start this class at its scheduled time.";
            if (LocalNow > end)
                return "This class's scheduled time has passed. Reschedule it or ask your institute admin.";
            if (c.DeliveryMode == DeliveryModes.Online && string.IsNullOrWhiteSpace(c.MeetingLink))
                return "This online class has no meeting link yet.";
            return null;
        }

        private async Task<ClassroomDto> BuildAsync(ProgressActor actor, LiveClass c, TeachingPolicy policy, CancellationToken ct)
        {
            var names = await (
                from course in _db.Courses
                where course.CourseId == c.CourseId
                select new
                {
                    course.CourseName,
                    Batch = _db.Batches.Where(b => b.BatchId == c.BatchId).Select(b => b.BatchName).FirstOrDefault(),
                    Module = _db.CourseModules.Where(m => m.ModuleId == c.ModuleId).Select(m => m.ModuleName).FirstOrDefault(),
                    Topic = _db.CourseTopics.Where(t => t.TopicId == c.TopicId).Select(t => t.TopicName).FirstOrDefault(),
                }).AsNoTracking().FirstOrDefaultAsync(ct);
            var session = await _db.ClassSessions.AsNoTracking().FirstOrDefaultAsync(s => s.LiveClassId == c.LiveClassId, ct);
            var own = actor.Kind == ProgressActorKind.Mentor && actor.MentorId == c.MentorId;

            string? cannotStart = null;
            if (session != null) cannotStart = session.Status == ClassSessionStatus.Active ? "This class is in progress." : "This class has been checked out.";
            else if (!own) cannotStart = "Only the class's mentor can start it.";
            else cannotStart = await CannotStartAsync(c, policy, ct);

            ClassReportContextDto? report = null;
            try
            {
                report = await _progress.GetReportContextAsync(actor, c.LiveClassId, ct);
            }
            catch (ModuleProgressException)
            {
                // Not reportable by this caller (or not in a syllabus): the views show the class without topics.
            }

            var dto = new ClassroomDto
            {
                LiveClassId = c.LiveClassId,
                ClassTitle = c.ClassTitle,
                ClassType = ClassTypes.Normalize(c.ClassType) ?? ClassTypes.Regular,
                ClassStatus = c.Status,
                CourseId = c.CourseId,
                CourseName = names?.CourseName ?? string.Empty,
                BatchId = c.BatchId,
                BatchName = names?.Batch ?? string.Empty,
                ModuleId = c.ModuleId,
                ModuleName = names?.Module ?? string.Empty,
                TopicName = names?.Topic,
                MentorId = c.MentorId,
                Date = DateText(c.ScheduledDate),
                Start = TimeText(c.StartTime),
                End = TimeText(c.EndTime),
                DeliveryMode = c.DeliveryMode,
                Classroom = c.Classroom,
                MeetingLink = own ? c.MeetingLink : null,
                MeetingPlatform = c.MeetingPlatform,
                ServerNowUtc = UtcNow,
                CanStart = cannotStart == null,
                CannotStartReason = cannotStart,
                CanEnd = own && session != null && session.Status != ClassSessionStatus.Ended,
                Report = report,
            };
            if (session != null)
            {
                dto.Session = new ClassSessionDto();
                Fill(dto.Session, session);
            }
            return dto;
        }

        internal static void Fill(ClassSessionDto target, ClassSession s)
        {
            target.ClassSessionId = s.ClassSessionId;
            target.LiveClassId = s.LiveClassId;
            target.MentorId = s.MentorId;
            target.Status = s.Status;
            target.Verification = s.Verification;
            target.Flags = (s.Flags ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
            target.StartedAtUtc = DateTime.SpecifyKind(s.StartedAtUtc, DateTimeKind.Utc);
            target.EndedAtUtc = s.EndedAtUtc is DateTime e ? DateTime.SpecifyKind(e, DateTimeKind.Utc) : null;
            target.ScheduledMinutes = s.ScheduledMinutes;
            target.ActualMinutes = s.ActualMinutes;
            target.CreditedMinutes = s.CreditedMinutes;
            target.Notes = s.Notes;
            target.Homework = s.Homework;
            target.FollowUpRequired = s.FollowUpRequired;
            target.ReviewNote = s.ReviewNote;
        }

        private async Task<LiveClass> ClassOfOrgAsync(ProgressActor actor, int liveClassId, CancellationToken ct)
        {
            RejectStudentsHere(actor);
            return await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches on c.BatchId equals b.BatchId
                where c.LiveClassId == liveClassId && b.OrganizationId == actor.OrganizationId
                select c).FirstOrDefaultAsync(ct)
                ?? throw ModuleProgressException.NotFound("Class");
        }

        private Task<LiveClass> ReloadAsync(int liveClassId, CancellationToken ct) =>
            _db.LiveClasses.AsNoTracking().FirstAsync(c => c.LiveClassId == liveClassId, ct);

        private static int OwnMentor(ProgressActor actor)
        {
            if (actor.Kind != ProgressActorKind.Mentor)
                throw ModuleProgressException.Forbidden("Only the class's mentor can start or end it.");
            return actor.MentorId ?? throw ModuleProgressException.Forbidden("Your mentor profile was not found.");
        }

        private static void RejectStudentsHere(ProgressActor actor)
        {
            if (actor.Kind == ProgressActorKind.Student)
                throw ModuleProgressException.Forbidden("Students can't open class sessions.");
        }

        private static string? Text(string? value, int max, string label)
        {
            var text = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            if (text?.Length > max) throw ModuleProgressException.Invalid("TEXT_TOO_LONG", $"{label} can be at most {max} characters.");
            return text;
        }

        private static string? Clip(string? value, int max) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Length <= max ? value : value[..max];

        private async Task InTransactionAsync(Func<Task> work, CancellationToken ct)
        {
            if (!_db.Database.IsRelational())
            {
                await work();
                return;
            }
            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                await work();
                await tx.CommitAsync(ct);
            });
        }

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
                throw ModuleProgressException.Invalid("CLASS_INVALID", ex.Message);
            }
        }
    }
}
