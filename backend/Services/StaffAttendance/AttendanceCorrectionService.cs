using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Repositories;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services.Staff;

namespace TalentSphereAPI.Services.StaffAttendance
{
    public interface IAttendanceCorrectionService
    {
        Task<CorrectionDto> SubmitAsync(OrganizationActor actor, CreateCorrectionDto dto, CancellationToken ct = default);
        Task<CorrectionDto> WithdrawAsync(OrganizationActor actor, int id, CancellationToken ct = default);
        Task<CorrectionDto> ApproveAsync(OrganizationActor actor, int id, DecideCorrectionDto dto, CancellationToken ct = default);
        Task<CorrectionDto> RejectAsync(OrganizationActor actor, int id, DecideCorrectionDto dto, CancellationToken ct = default);
        Task<List<CorrectionDto>> GetMineAsync(OrganizationActor actor, CancellationToken ct = default);
        Task<List<CorrectionDto>> GetQueueAsync(OrganizationActor actor, CancellationToken ct = default);
        Task<CorrectionDto> GetAsync(OrganizationActor actor, int id, CancellationToken ct = default);
        Task<List<AttendanceChangeDto>> GetChangesAsync(OrganizationActor actor, int employeeId, string? from, string? to, CancellationToken ct = default);
        /// <summary>The old self-service endpoint (D6): a request built from an attendance row and full date-times.</summary>
        Task<CorrectionDto> SubmitLegacyAsync(OrganizationActor actor, int employeeAttendanceId, DateTime? checkIn, DateTime? checkOut, string? reason, CancellationToken ct = default);
        Task<CorrectionAttachmentDto> AddAttachmentAsync(OrganizationActor actor, int id, IFormFile? file, CancellationToken ct = default);
        Task<List<CorrectionAttachmentDto>> ListAttachmentsAsync(OrganizationActor actor, int id, CancellationToken ct = default);
        Task<(Stream Content, string ContentType, string FileName)> OpenAttachmentAsync(OrganizationActor actor, int id, int attachmentId, CancellationToken ct = default);
    }

    /// <summary>
    /// HRMS Phase 2: staff request corrections of their own office attendance; HR (for Employee and Mentor requests) or
    /// the institute admin (for every request, and the only reviewer of HR requests) approves or rejects them.
    /// <list type="bullet">
    /// <item>Nobody decides their own request; every query is limited to the caller's institute.</item>
    /// <item>One pending request per person and day (unique <see cref="AttendanceCorrectionRequest.PendingKey"/>).</item>
    /// <item>Decisions use optimistic concurrency on Status, so two reviewers can't both decide.</item>
    /// <item>Approval runs inside the month gate, refuses locked months and records that changed since the request,
    /// keeps the original punches, re-decides the day and writes the append-only change log, all in one transaction.</item>
    /// </list>
    /// </summary>
    public class AttendanceCorrectionService : IAttendanceCorrectionService
    {
        /// <summary>D7: how far back a correction may be requested.</summary>
        public const int MaxDaysBack = 30;
        /// <summary>D7: open requests one person may have at a time.</summary>
        public const int MaxPendingPerPerson = 10;
        /// <summary>D8: optional evidence, PDF/JPEG/PNG checked by file signature.</summary>
        public const int MaxAttachments = 3;
        public const long MaxAttachmentBytes = 5 * 1024 * 1024;
        private const string StorageCategory = "attendancecorrections";
        public static readonly string[] RequestableDayStatuses = { DailyStatus.Present, DailyStatus.Late, DailyStatus.HalfDay, DailyStatus.Absent };

        private readonly ApplicationDbContext _db;
        private readonly IAttendanceSummaryService _summaries;
        private readonly IWorkCalendarService _calendar;
        private readonly IDateTimeService _clock;
        private readonly IAttendanceMonthGate _gate;
        private readonly IStaffAttendanceAccess _access;
        private readonly IPrivateFileStorage? _storage;
        private readonly ISignalRService? _push;

        public AttendanceCorrectionService(ApplicationDbContext db, IAttendanceSummaryService summaries, IWorkCalendarService calendar,
            IDateTimeService clock, IAttendanceMonthGate gate, IPrivateFileStorage? storage = null, ISignalRService? push = null)
        {
            _storage = storage;
            _push = push;
            _db = db;
            _summaries = summaries;
            _calendar = calendar;
            _clock = clock;
            _gate = gate;
            _access = new StaffAttendanceAccess(db);
        }

        // ------------------------------------------------------------------ submit / withdraw

        public async Task<CorrectionDto> SubmitAsync(OrganizationActor actor, CreateCorrectionDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var (employeeId, role) = await RequesterAsync(actor, ct);

            var errors = new Dictionary<string, string>();
            if (!DateOnly.TryParseExact(dto.Date?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                errors["date"] = "Enter the date as YYYY-MM-DD.";
            var type = CorrectionTypes.All.FirstOrDefault(t => string.Equals(t, dto.Type?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (type == null) errors["type"] = "Choose what needs correcting.";
            var reason = dto.Reason?.Trim() ?? string.Empty;
            if (reason.Length < 3) errors["reason"] = "Enter a reason (at least 3 characters).";
            else if (reason.Length > 500) errors["reason"] = "Keep the reason under 500 characters.";
            var checkIn = ParseTime(dto.CheckIn, "checkIn", errors);
            var checkOut = ParseTime(dto.CheckOut, "checkOut", errors);
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);

            var today = _clock.Today();
            var now = _clock.Now();
            if (date > today) throw StaffAttendanceException.Invalid("FUTURE_DATE", "You can't request a correction for a future day.");
            if (date < today.AddDays(-MaxDaysBack))
                throw StaffAttendanceException.Invalid("TOO_OLD", $"Corrections can be requested for the last {MaxDaysBack} days only. Ask HR for older days.");
            if (await _gate.IsLockedAsync(org, date, ct))
                throw StaffAttendanceException.Conflict("MONTH_LOCKED", "This month is locked, so its attendance can't change.");

            var calendar = await _calendar.ResolveAsync(org, new[] { employeeId }, date, date, ct);
            var day = calendar.TryGetValue(employeeId, out var days) ? days.FirstOrDefault(d => d.Date == date) : null;
            if (day == null || !day.Employed)
                throw StaffAttendanceException.Conflict("NOT_EMPLOYED", "You weren't employed on this day, according to your joining and exit dates.");

            var raw = await _db.EmployeeAttendances.AsNoTracking()
                .FirstOrDefaultAsync(a => a.OrganizationId == org && a.EmployeeId == employeeId && a.AttendanceDate == date, ct);
            if (raw?.IsDeleted == true)
                throw StaffAttendanceException.Conflict("RECORD_DELETED", "The attendance record for this day was removed. Ask HR to restore it.");
            var summary = await _db.AttendanceDaySummaries.AsNoTracking()
                .FirstOrDefaultAsync(s => s.OrganizationId == org && s.EmployeeId == employeeId && s.Date == date, ct);

            DateTime? At(TimeOnly? t) => t is TimeOnly v ? date.ToDateTime(v) : null;
            var request = new AttendanceCorrectionRequest
            {
                OrganizationId = org,
                EmployeeId = employeeId,
                Date = date,
                Type = type!,
                EmployeeAttendanceId = raw?.EmployeeAttendanceId,
                OriginalCheckIn = raw?.CheckIn,
                OriginalCheckOut = raw?.CheckOut,
                OriginalStatus = raw?.Status,
                OriginalDayStatus = summary?.Status,
                Reason = reason,
                Status = CorrectionStatus.Pending,
                ReviewerLevel = StaffAttendanceAccess.HrRoles.Contains(role) ? CorrectionReviewerLevels.OrganizationAdmin : CorrectionReviewerLevels.Hr,
                PendingKey = AttendanceCorrectionRequest.KeyFor(org, employeeId, date),
                RequestedByUserId = actor.UserId!.Value,
                RequestedAtUtc = DateTime.UtcNow,
            };

            switch (type)
            {
                case CorrectionTypes.MissedCheckIn:
                    if (raw?.CheckIn != null) throw WrongType("A check-in is already recorded for this day. Choose \"Wrong punch time\" instead.");
                    if (checkIn == null) throw Field("checkIn", "Enter the time you checked in.");
                    if (checkOut != null && raw?.CheckOut != null) throw Field("checkOut", "A check-out is already recorded for this day.");
                    request.RequestedCheckIn = At(checkIn);
                    request.RequestedCheckOut = At(checkOut);
                    EnsurePunches(request.RequestedCheckIn, request.RequestedCheckOut ?? raw?.CheckOut, now);
                    break;
                case CorrectionTypes.MissedCheckOut:
                    if (raw?.CheckIn == null || raw.CheckOut != null)
                        throw WrongType("This is for a day with a check-in but no check-out.");
                    if (checkOut == null) throw Field("checkOut", "Enter the time you checked out.");
                    if (checkIn != null) throw Field("checkIn", "Only the check-out can be requested here. Choose \"Wrong punch time\" to change the check-in.");
                    request.RequestedCheckOut = At(checkOut);
                    EnsurePunches(raw.CheckIn, request.RequestedCheckOut, now);
                    break;
                case CorrectionTypes.PunchTime:
                    if (raw?.CheckIn == null || raw.CheckOut == null)
                        throw WrongType("This is for a day with both punches recorded. Choose \"Missed check-in\" or \"Missed check-out\" instead.");
                    if (checkIn == null && checkOut == null) throw Field("checkIn", "Enter the corrected check-in or check-out time.");
                    request.RequestedCheckIn = At(checkIn);
                    request.RequestedCheckOut = At(checkOut);
                    var newIn = request.RequestedCheckIn ?? raw.CheckIn;
                    var newOut = request.RequestedCheckOut ?? raw.CheckOut;
                    if (SameMinute(newIn, raw.CheckIn) && SameMinute(newOut, raw.CheckOut))
                        throw StaffAttendanceException.Invalid("NO_CHANGE", "The requested times are the same as the recorded ones.");
                    EnsurePunches(newIn, newOut, now);
                    break;
                case CorrectionTypes.DayStatus:
                    if (checkIn != null || checkOut != null) throw WrongType("A status correction can't change punch times. Make a separate request for them.");
                    var status = RequestableDayStatuses.FirstOrDefault(s => string.Equals(s, dto.DayStatus?.Trim(), StringComparison.OrdinalIgnoreCase))
                        ?? throw Field("dayStatus", "Choose Present, Late, Half day or Absent. Use Leave Management for leave.");
                    if (date >= today) throw StaffAttendanceException.Invalid("DAY_NOT_CLOSED", "A day's status can be corrected after the day is over.");
                    if (!day.IsScheduled)
                        throw StaffAttendanceException.Conflict("NOT_A_WORKING_DAY", "This day is a holiday or weekly off for you.");
                    if (summary == null)
                        throw StaffAttendanceException.Conflict("DAY_NOT_PROCESSED", "This day's status hasn't been decided yet, so there's nothing to correct.");
                    if (summary.Status == status)
                        throw StaffAttendanceException.Invalid("NO_CHANGE", "The day already has this status.");
                    request.RequestedDayStatus = status;
                    break;
            }

            if (await _db.AttendanceCorrectionRequests.AnyAsync(r => r.PendingKey == request.PendingKey, ct))
                throw Pending();
            var open = await _db.AttendanceCorrectionRequests.CountAsync(r => r.OrganizationId == org && r.EmployeeId == employeeId && r.Status == CorrectionStatus.Pending, ct);
            if (open >= MaxPendingPerPerson)
                throw StaffAttendanceException.Conflict("TOO_MANY_PENDING", $"You already have {MaxPendingPerPerson} requests waiting. Wait for a decision or withdraw one.");

            _db.AttendanceCorrectionRequests.Add(request);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // The unique pending key: someone submitted the same day at the same moment.
                throw Pending();
            }
            await NotifyReviewersAsync(request, ct);
            return await GetAsync(actor, request.AttendanceCorrectionRequestId, ct);
        }

        public async Task<CorrectionDto> WithdrawAsync(OrganizationActor actor, int id, CancellationToken ct = default)
        {
            var r = await _db.AttendanceCorrectionRequests.FirstOrDefaultAsync(x => x.AttendanceCorrectionRequestId == id && x.OrganizationId == actor.OrganizationId, ct)
                ?? throw StaffAttendanceException.NotFound("The correction request");
            if (actor.UserId == null || r.RequestedByUserId != actor.UserId)
                throw StaffAttendanceException.Forbidden("Only the person who made a request can withdraw it.");
            if (r.Status != CorrectionStatus.Pending) throw Decided();
            r.Status = CorrectionStatus.Withdrawn;
            r.PendingKey = null;
            await SaveDecisionAsync(ct);
            return await GetAsync(actor, id, ct);
        }

        // ------------------------------------------------------------------ decide

        public async Task<CorrectionDto> RejectAsync(OrganizationActor actor, int id, DecideCorrectionDto dto, CancellationToken ct = default)
        {
            var r = await LoadForDecisionAsync(actor, id, ct);
            var note = dto.Note?.Trim() ?? string.Empty;
            if (note.Length < 3) throw StaffAttendanceException.Invalid("REASON_REQUIRED", "Enter a reason for rejecting (at least 3 characters).");
            if (note.Length > 500) throw StaffAttendanceException.Invalid("REASON_REQUIRED", "Keep the reason under 500 characters.");
            Decide(r, actor, CorrectionStatus.Rejected, note);
            await SaveDecisionAsync(ct);
            await NotifyRequesterAsync(r, approved: false, ct);
            return await GetAsync(actor, id, ct);
        }

        public async Task<CorrectionDto> ApproveAsync(OrganizationActor actor, int id, DecideCorrectionDto dto, CancellationToken ct = default)
        {
            var r = await LoadForDecisionAsync(actor, id, ct);
            var note = dto.Note?.Trim();
            if (note?.Length > 500) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Keep the note under 500 characters.");
            var org = actor.OrganizationId;

            // The lock check, the change and the day's recompute happen inside the month gate, so a lock can't slip in between.
            await using (await _gate.EnterAsync(org, new[] { r.Date }, ct))
            {
                // Another reviewer may have decided while this one waited at the gate.
                await _db.Entry(r).ReloadAsync(ct);
                if (r.Status != CorrectionStatus.Pending) throw Decided();
                if (await _gate.IsLockedAsync(org, r.Date, ct))
                    throw StaffAttendanceException.Conflict("MONTH_LOCKED", "This month is locked, so its attendance can't change. Reject the request, or ask the institute admin to unlock the month.");

                var raw = await _db.EmployeeAttendances
                    .FirstOrDefaultAsync(a => a.OrganizationId == org && a.EmployeeId == r.EmployeeId && a.AttendanceDate == r.Date, ct);
                var summary = await _db.AttendanceDaySummaries
                    .FirstOrDefaultAsync(s => s.OrganizationId == org && s.EmployeeId == r.EmployeeId && s.Date == r.Date, ct);
                if (raw?.IsDeleted == true || raw?.EmployeeAttendanceId != r.EmployeeAttendanceId ||
                    !SameMinute(raw?.CheckIn, r.OriginalCheckIn) || !SameMinute(raw?.CheckOut, r.OriginalCheckOut) ||
                    (r.Type == CorrectionTypes.DayStatus && summary?.Status != r.OriginalDayStatus))
                    throw StaffAttendanceException.Conflict("RECORD_CHANGED", "This day's attendance changed after the request was made. Reject it and ask for a new request.");
                if (r.Type == CorrectionTypes.DayStatus && summary == null)
                    throw StaffAttendanceException.Conflict("DAY_NOT_PROCESSED", "This day's status hasn't been decided, so there's nothing to correct.");
                var overridden = summary?.Source == AttendanceSummarySources.HrOverride;
                if (overridden && !dto.ReplaceOverride)
                    throw StaffAttendanceException.Conflict("DAY_OVERRIDDEN",
                        $"HR set this day to {summary!.Status} by hand ({summary.OverrideReason}). Approve again with \"replace the override\" to apply the correction.");

                var before = Snapshot(raw, summary);
                var relational = _db.Database.IsRelational();
                await using var tx = relational ? await _db.Database.BeginTransactionAsync(ct) : null;
                try
                {
                    if (r.Type == CorrectionTypes.DayStatus)
                    {
                        summary!.Status = r.RequestedDayStatus!;
                        summary.PayableFraction = AttendanceSummaryService.PayableFor(r.RequestedDayStatus!);
                        summary.Source = AttendanceSummarySources.HrOverride;
                        summary.OverrideBy = Trim(actor.Actor, 100);
                        summary.OverrideReason = Trim($"Correction #{r.AttendanceCorrectionRequestId}: {r.Reason}", 500);
                        summary.OverrideAtUtc = DateTime.UtcNow;
                        summary.IsFinal = true;
                    }
                    else
                    {
                        if (raw == null)
                        {
                            raw = new EmployeeAttendance
                            {
                                OrganizationId = org,
                                EmployeeId = r.EmployeeId,
                                AttendanceDate = r.Date,
                                Status = AttendanceDayStatus.Present,
                                Remarks = $"Added by approved correction #{r.AttendanceCorrectionRequestId}.",
                            };
                            _db.EmployeeAttendances.Add(raw);
                        }
                        else if (raw.Source != AttendanceRecordSources.Correction)
                        {
                            // D3: the punches as first recorded are kept once and never overwritten.
                            raw.OriginalCheckIn = raw.CheckIn;
                            raw.OriginalCheckOut = raw.CheckOut;
                        }
                        raw.Source = AttendanceRecordSources.Correction;
                        raw.CheckIn = r.RequestedCheckIn ?? raw.CheckIn;
                        raw.CheckOut = r.RequestedCheckOut ?? raw.CheckOut;
                        raw.WorkingHours = Hours(raw.CheckIn, raw.CheckOut);
                        if (raw.Status is AttendanceDayStatus.Absent or "Pending") raw.Status = AttendanceDayStatus.Present;
                        if (overridden)
                        {
                            // D4: the reviewer chose to replace HR's override; the day is decided by the rules again.
                            summary!.Source = AttendanceSummarySources.Rule;
                            summary.OverrideBy = null;
                            summary.OverrideReason = null;
                            summary.OverrideAtUtc = null;
                        }
                    }

                    Decide(r, actor, CorrectionStatus.Approved, note);
                    r.AppliedAtUtc = DateTime.UtcNow;
                    r.ReplacedOverride = overridden;
                    await _db.SaveChangesAsync(ct);

                    if (r.Type != CorrectionTypes.DayStatus)
                        await _summaries.RecomputeDayInGateAsync(org, r.EmployeeId, r.Date, ct);

                    var after = await _db.AttendanceDaySummaries
                        .FirstOrDefaultAsync(s => s.OrganizationId == org && s.EmployeeId == r.EmployeeId && s.Date == r.Date, ct);
                    _db.AttendanceChangeLogs.Add(AttendanceChangeRecorder.Entry(actor, r.EmployeeId, r.Date, AttendanceChangeSources.Correction,
                        r.AttendanceCorrectionRequestId, before, Snapshot(raw, after),
                        string.IsNullOrEmpty(note) ? r.Reason : $"{r.Reason} | Reviewer: {note}", _clock.UtcNow()));
                    await _db.SaveChangesAsync(ct);
                    if (tx != null) await tx.CommitAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    throw Decided();
                }
            }
            await NotifyRequesterAsync(r, approved: true, ct);
            return await GetAsync(actor, id, ct);
        }

        // ------------------------------------------------------------------ read

        public async Task<List<CorrectionDto>> GetMineAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            var (employeeId, _) = await RequesterAsync(actor, ct);
            var rows = await _db.AttendanceCorrectionRequests.AsNoTracking()
                .Where(r => r.OrganizationId == actor.OrganizationId && r.EmployeeId == employeeId)
                .OrderByDescending(r => r.RequestedAtUtc).Take(200).ToListAsync(ct);
            return await MapAsync(actor, rows, reviewer: false, ct);
        }

        public async Task<List<CorrectionDto>> GetQueueAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            await _access.EnsureAsync(actor, ct);
            var q = _db.AttendanceCorrectionRequests.AsNoTracking()
                .Where(r => r.OrganizationId == actor.OrganizationId && r.Status == CorrectionStatus.Pending);
            if (!actor.IsOrganizationAdmin)
                q = q.Where(r => r.ReviewerLevel == CorrectionReviewerLevels.Hr && r.RequestedByUserId != actor.UserId);
            var rows = await q.OrderBy(r => r.RequestedAtUtc).Take(500).ToListAsync(ct);
            return await MapAsync(actor, rows, reviewer: true, ct);
        }

        public async Task<CorrectionDto> GetAsync(OrganizationActor actor, int id, CancellationToken ct = default)
        {
            var r = await _db.AttendanceCorrectionRequests.AsNoTracking()
                .FirstOrDefaultAsync(x => x.AttendanceCorrectionRequestId == id && x.OrganizationId == actor.OrganizationId, ct)
                ?? throw StaffAttendanceException.NotFound("The correction request");
            var own = actor.UserId != null && r.RequestedByUserId == actor.UserId;
            var reviewer = !own && await IsStaffAttendanceUserAsync(actor, ct);
            if (!own && !reviewer) throw StaffAttendanceException.NotFound("The correction request");
            return (await MapAsync(actor, new List<AttendanceCorrectionRequest> { r }, reviewer, ct))[0];
        }

        public async Task<List<AttendanceChangeDto>> GetChangesAsync(OrganizationActor actor, int employeeId, string? from, string? to, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var ownEmployeeId = actor.UserId is int uid
                ? await _db.Employees.AsNoTracking().Where(e => e.UserId == uid && e.OrganizationId == org && !e.IsDeleted)
                    .Select(e => (int?)e.EmployeeId).FirstOrDefaultAsync(ct)
                : null;
            if (ownEmployeeId != employeeId) await _access.EnsureAsync(actor, ct);
            if (!DateOnly.TryParseExact(from?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ||
                !DateOnly.TryParseExact(to?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) || t < f)
                throw StaffAttendanceException.Invalid("INVALID_RANGE", "Enter the dates as YYYY-MM-DD, with the end on or after the start.");
            if (t.DayNumber - f.DayNumber > 366) throw StaffAttendanceException.Invalid("INVALID_RANGE", "Choose a range of one year or less.");
            var list = await _db.AttendanceChangeLogs.AsNoTracking()
                .Where(l => l.OrganizationId == org && l.EmployeeId == employeeId && l.Date >= f && l.Date <= t)
                .OrderByDescending(l => l.AtUtc).ThenByDescending(l => l.AttendanceChangeLogId)
                .Select(l => new AttendanceChangeDto
                {
                    Id = l.AttendanceChangeLogId,
                    EmployeeId = l.EmployeeId,
                    Date = l.Date.ToString("yyyy-MM-dd"),
                    Source = l.Source,
                    CorrectionRequestId = l.CorrectionRequestId,
                    Before = l.BeforeJson,
                    After = l.AfterJson,
                    Reason = l.Reason,
                    Actor = l.Actor,
                    AtUtc = l.AtUtc,
                })
                .ToListAsync(ct);
            var names = await ActorNamesAsync(list.Select(l => l.Actor), ct);
            foreach (var l in list)
            {
                l.ActorName = names.GetValueOrDefault(l.Actor, l.Actor);
                l.AtUtc = DateTime.SpecifyKind(l.AtUtc, DateTimeKind.Utc);
            }
            return list;
        }

        /// <summary>Display names for stored actor keys: "User:38" → the user's name, the institute admin, the system.</summary>
        private async Task<Dictionary<string, string>> ActorNamesAsync(IEnumerable<string?> actors, CancellationToken ct)
        {
            var keys = actors.Where(a => !string.IsNullOrEmpty(a)).Select(a => a!).Distinct().ToList();
            var userIds = keys.Where(k => k.StartsWith("User:", StringComparison.Ordinal))
                .Select(k => int.TryParse(k[5..], out var n) ? n : 0).Where(n => n > 0).ToList();
            var users = userIds.Count == 0 ? new Dictionary<int, string>() : await _db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName }).ToDictionaryAsync(u => u.UserId, u => $"{u.FirstName} {u.LastName}".Trim(), ct);
            var result = new Dictionary<string, string>();
            foreach (var k in keys)
            {
                if (k.StartsWith("User:", StringComparison.Ordinal) && int.TryParse(k[5..], out var id) && users.TryGetValue(id, out var name) && name.Length > 0)
                    result[k] = name;
                else if (k.StartsWith("OrganizationAdmin:", StringComparison.Ordinal)) result[k] = "Institute admin";
                else if (k.StartsWith("System:", StringComparison.Ordinal)) result[k] = "Automatic processing";
            }
            return result;
        }

        // ------------------------------------------------------------------ old endpoint (D6)

        public async Task<CorrectionDto> SubmitLegacyAsync(OrganizationActor actor, int employeeAttendanceId, DateTime? checkIn, DateTime? checkOut, string? reason, CancellationToken ct = default)
        {
            var (employeeId, _) = await RequesterAsync(actor, ct);
            var row = await _db.EmployeeAttendances.AsNoTracking()
                .FirstOrDefaultAsync(a => a.EmployeeAttendanceId == employeeAttendanceId && a.OrganizationId == actor.OrganizationId && !a.IsDeleted, ct)
                ?? throw StaffAttendanceException.NotFound("The attendance record");
            if (row.EmployeeId != employeeId)
                throw StaffAttendanceException.Forbidden("You can only request a correction of your own attendance.");
            if (checkIn == null && checkOut == null)
                throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Enter the corrected check-in or check-out time.");
            // The old form sends UTC ISO times; attendance is kept in institute time.
            var offset = TimeSpan.FromMinutes(Math.Round((_clock.Now() - _clock.UtcNow()).TotalMinutes));
            DateTime? Local(DateTime? t) => t is DateTime v && v.Kind == DateTimeKind.Utc ? DateTime.SpecifyKind(v + offset, DateTimeKind.Unspecified) : t;
            checkIn = Local(checkIn);
            checkOut = Local(checkOut);
            if ((checkIn is DateTime i && DateOnly.FromDateTime(i) != row.AttendanceDate) ||
                (checkOut is DateTime o && DateOnly.FromDateTime(o) != row.AttendanceDate))
                throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "The corrected times must be on the same day as the record.");
            string type;
            if (row.CheckIn == null) type = CorrectionTypes.MissedCheckIn;
            else if (row.CheckOut != null) type = CorrectionTypes.PunchTime;
            else if (checkOut != null && (checkIn == null || SameMinute(checkIn, row.CheckIn)))
            {
                // The old form sends both times; on a day without a check-out only the check-out is new.
                type = CorrectionTypes.MissedCheckOut;
                checkIn = null;
            }
            else throw StaffAttendanceException.Invalid("WRONG_TYPE", "Request the missing check-out first, then correct the check-in.");
            return await SubmitAsync(actor, new CreateCorrectionDto
            {
                Date = row.AttendanceDate.ToString("yyyy-MM-dd"),
                Type = type,
                CheckIn = Clock(checkIn),
                CheckOut = Clock(checkOut),
                Reason = reason,
            }, ct);
        }

        // ------------------------------------------------------------------ evidence (D8)

        public async Task<CorrectionAttachmentDto> AddAttachmentAsync(OrganizationActor actor, int id, IFormFile? file, CancellationToken ct = default)
        {
            var storage = _storage ?? throw new InvalidOperationException("File storage is not configured.");
            var r = await _db.AttendanceCorrectionRequests.AsNoTracking()
                .FirstOrDefaultAsync(x => x.AttendanceCorrectionRequestId == id && x.OrganizationId == actor.OrganizationId, ct);
            if (r == null || actor.UserId == null || r.RequestedByUserId != actor.UserId)
                throw StaffAttendanceException.NotFound("The correction request");
            if (r.Status != CorrectionStatus.Pending)
                throw StaffAttendanceException.Conflict("NOT_PENDING", "Documents can only be added while the request is waiting for a decision.");
            var count = await _db.AttendanceCorrectionAttachments.CountAsync(a => a.AttendanceCorrectionRequestId == id && a.OrganizationId == actor.OrganizationId, ct);
            if (count >= MaxAttachments)
                throw StaffAttendanceException.Conflict("TOO_MANY_ATTACHMENTS", $"A request can have at most {MaxAttachments} documents.");
            if (file == null || file.Length == 0)
                throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Choose a file to upload.");

            var (stored, error) = await storage.SaveDocumentAsync(file, StorageCategory, actor.OrganizationId, MaxAttachmentBytes, ct);
            if (stored == null) throw StaffAttendanceException.Invalid("INVALID_FILE", error ?? "The file could not be saved.");
            var attachment = new AttendanceCorrectionAttachment
            {
                AttendanceCorrectionRequestId = id,
                OrganizationId = actor.OrganizationId,
                UploadedByUserId = actor.UserId.Value,
                OriginalFileName = SafeFileName(file.FileName, stored.ContentType),
                ContentType = stored.ContentType,
                SizeBytes = stored.SizeBytes,
                Sha256 = stored.Sha256,
                StoragePath = stored.StoragePath,
                UploadedAtUtc = DateTime.UtcNow,
            };
            _db.AttendanceCorrectionAttachments.Add(attachment);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch
            {
                storage.TryDelete(stored.StoragePath); // no orphan file without a row
                throw;
            }
            return ToDto(attachment);
        }

        public async Task<List<CorrectionAttachmentDto>> ListAttachmentsAsync(OrganizationActor actor, int id, CancellationToken ct = default)
        {
            await GetAsync(actor, id, ct); // same access as the request itself
            return (await _db.AttendanceCorrectionAttachments.AsNoTracking()
                    .Where(a => a.AttendanceCorrectionRequestId == id && a.OrganizationId == actor.OrganizationId)
                    .OrderBy(a => a.AttendanceCorrectionAttachmentId).ToListAsync(ct))
                .Select(ToDto).ToList();
        }

        public async Task<(Stream Content, string ContentType, string FileName)> OpenAttachmentAsync(OrganizationActor actor, int id, int attachmentId, CancellationToken ct = default)
        {
            var storage = _storage ?? throw new InvalidOperationException("File storage is not configured.");
            await GetAsync(actor, id, ct);
            var a = await _db.AttendanceCorrectionAttachments.AsNoTracking()
                .FirstOrDefaultAsync(x => x.AttendanceCorrectionAttachmentId == attachmentId && x.AttendanceCorrectionRequestId == id && x.OrganizationId == actor.OrganizationId, ct)
                ?? throw StaffAttendanceException.NotFound("The document");
            var stream = storage.OpenRead(a.StoragePath) ?? throw StaffAttendanceException.NotFound("The document file");
            return (stream, a.ContentType, a.OriginalFileName);
        }

        private static CorrectionAttachmentDto ToDto(AttendanceCorrectionAttachment a) => new()
        {
            Id = a.AttendanceCorrectionAttachmentId,
            FileName = a.OriginalFileName,
            ContentType = a.ContentType,
            SizeBytes = a.SizeBytes,
            UploadedAtUtc = DateTime.SpecifyKind(a.UploadedAtUtc, DateTimeKind.Utc),
        };

        private static string SafeFileName(string? name, string contentType)
        {
            var clean = new string(Path.GetFileName(name ?? string.Empty).Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (clean.Length == 0) clean = contentType == "application/pdf" ? "document.pdf" : "document";
            return clean.Length > 255 ? clean[^255..] : clean;
        }

        // ------------------------------------------------------------------ notifications (step 3)

        /// <summary>
        /// A new request goes to its reviewers only: the institute admin always, and for Employee and Mentor requests
        /// also every active HR user who may edit attendance (effective Attendance permission), except the requester.
        /// The text names the person and the day only; times and reasons stay in the request. Failures never undo the request.
        /// </summary>
        private async Task NotifyReviewersAsync(AttendanceCorrectionRequest r, CancellationToken ct)
        {
            try
            {
                var name = await NameAsync(r.EmployeeId, ct);
                var title = "Attendance correction waiting";
                var message = $"{name} asked for an attendance correction for {r.Date:dd MMM yyyy}. Open Attendance corrections to review it.";
                var rows = new List<Notification> { New(title, message, r, NotificationType.AttendanceCorrectionRequested, AdminQueueLink, organizationId: r.OrganizationId) };
                if (r.ReviewerLevel == CorrectionReviewerLevels.Hr)
                    foreach (var reviewer in await HrReviewersAsync(r, ct))
                        rows.Add(New(title, message, r, NotificationType.AttendanceCorrectionRequested, HrQueueLink, employeeId: reviewer));
                await SaveAndPushAsync(rows, ct);
            }
            catch (Exception)
            {
                // Notifications are best effort; the request is already saved.
            }
        }

        /// <summary>The decision goes to the requester: in the mentor list for mentors, otherwise to their staff record.</summary>
        private async Task NotifyRequesterAsync(AttendanceCorrectionRequest r, bool approved, CancellationToken ct)
        {
            try
            {
                var title = approved ? "Attendance correction approved" : "Attendance correction rejected";
                var message = approved
                    ? $"Your attendance correction for {r.Date:dd MMM yyyy} was approved and applied."
                    : $"Your attendance correction for {r.Date:dd MMM yyyy} was rejected. Open the request to see the reason.";
                var type = approved ? NotificationType.AttendanceCorrectionApproved : NotificationType.AttendanceCorrectionRejected;
                var mentorId = await _db.Mentors.AsNoTracking()
                    .Where(m => m.EmployeeId == r.EmployeeId && m.OrganizationId == r.OrganizationId && !m.IsDeleted)
                    .Select(m => (int?)m.MentorId).FirstOrDefaultAsync(ct);
                await SaveAndPushAsync(new List<Notification>
                {
                    mentorId is int mid ? New(title, message, r, type, MentorAttendanceLink, mentorId: mid) : New(title, message, r, type, StaffAttendanceLink, employeeId: r.EmployeeId),
                }, ct);
            }
            catch (Exception)
            {
                // Best effort, as above.
            }
        }

        private async Task<List<int>> HrReviewersAsync(AttendanceCorrectionRequest r, CancellationToken ct)
        {
            var hrRoles = StaffAttendanceAccess.HrRoles;
            var candidates = await _db.Employees.AsNoTracking()
                .Where(e => e.OrganizationId == r.OrganizationId && !e.IsDeleted && e.UserId != null && e.UserId != r.RequestedByUserId &&
                            e.EmployeeId != r.EmployeeId &&
                            _db.Users.Any(u => u.UserId == e.UserId && u.OrganizationId == r.OrganizationId && !u.IsDeleted && hrRoles.Contains(u.Role)))
                .Select(e => new { e.EmployeeId, e.Status }).ToListAsync(ct);
            var permissionId = await _db.Permissions.AsNoTracking().Where(p => p.Module == "Attendance" && p.IsActive)
                .Select(p => (int?)p.PermissionId).FirstOrDefaultAsync(ct);
            if (permissionId == null) return new List<int>();
            var permissions = new PermissionRepository(_db);
            var result = new List<int>();
            foreach (var c in candidates.Where(c => !StaffStatus.IsBlocked(c.Status)))
            {
                var p = await permissions.GetEmployeePermissionAsync(c.EmployeeId, permissionId.Value, r.OrganizationId);
                if (p is { CanAccess: true, CanEdit: true }) result.Add(c.EmployeeId);
            }
            return result;
        }

        // Where each notification opens (the frontend's routes; route guards still decide access).
        private const string AdminQueueLink = "/organization/attendance?scope=corrections";
        private const string HrQueueLink = "/employee/hr-attendance?view=corrections";
        private const string StaffAttendanceLink = "/employee/attendance";
        private const string MentorAttendanceLink = "/mentor/attendance";

        private static Notification New(string title, string message, AttendanceCorrectionRequest r, NotificationType type, string link,
            int? organizationId = null, int? employeeId = null, int? mentorId = null) => new()
        {
            Link = link,
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            MentorId = mentorId,
            Title = title,
            Message = message,
            NotificationType = type,
            ReferenceId = r.AttendanceCorrectionRequestId,
            ReferenceType = ReferenceType.AttendanceCorrection,
            IsRead = false,
            CreatedAt = DateTime.UtcNow,
        };

        private async Task SaveAndPushAsync(List<Notification> rows, CancellationToken ct)
        {
            _db.Notifications.AddRange(rows);
            await _db.SaveChangesAsync(ct);
            if (_push == null) return;
            foreach (var n in rows)
            {
                var payload = new
                {
                    n.NotificationId, n.Title, n.Message, NotificationType = n.NotificationType.ToString(),
                    n.ReferenceId, ReferenceType = n.ReferenceType.ToString(), n.IsRead, n.CreatedAt, n.Link,
                };
                try
                {
                    if (n.OrganizationId is int o) await _push.NotifyOrganizationAsync(o, payload);
                    else if (n.MentorId is int m) await _push.NotifyMentorAsync(m, payload);
                    else if (n.EmployeeId is int e) await _push.NotifyEmployeeAsync(e, payload);
                }
                catch (Exception)
                {
                    // The saved notification is enough; live push is optional.
                }
            }
        }

        private async Task<string> NameAsync(int employeeId, CancellationToken ct)
        {
            var e = await _db.Employees.AsNoTracking().Where(x => x.EmployeeId == employeeId)
                .Select(x => new { x.FirstName, x.LastName }).FirstOrDefaultAsync(ct);
            return e == null ? "A staff member" : $"{e.FirstName} {e.LastName}".Trim();
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The caller's own staff record and role. Institute admins have none, so they can't make requests.</summary>
        private async Task<(int EmployeeId, UserRole Role)> RequesterAsync(OrganizationActor actor, CancellationToken ct)
        {
            if (actor.IsOrganizationAdmin || actor.UserId is not int uid)
                throw StaffAttendanceException.Forbidden("Only staff members can request a correction of their own attendance.");
            var me = await _db.Employees.AsNoTracking()
                .Where(e => e.UserId == uid && e.OrganizationId == actor.OrganizationId && !e.IsDeleted)
                .Select(e => (int?)e.EmployeeId).FirstOrDefaultAsync(ct);
            var role = await _db.Users.AsNoTracking()
                .Where(u => u.UserId == uid && u.OrganizationId == actor.OrganizationId && !u.IsDeleted)
                .Select(u => (UserRole?)u.Role).FirstOrDefaultAsync(ct);
            if (me is not int employeeId || role is not UserRole r)
                throw StaffAttendanceException.Forbidden("Only staff members can request a correction of their own attendance.");
            return (employeeId, r);
        }

        private async Task<bool> IsStaffAttendanceUserAsync(OrganizationActor actor, CancellationToken ct)
        {
            try
            {
                await _access.EnsureAsync(actor, ct);
                return true;
            }
            catch (StaffAttendanceException)
            {
                return false;
            }
        }

        /// <summary>A pending request of the caller's institute that the caller may decide.</summary>
        private async Task<AttendanceCorrectionRequest> LoadForDecisionAsync(OrganizationActor actor, int id, CancellationToken ct)
        {
            await _access.EnsureAsync(actor, ct);
            var r = await _db.AttendanceCorrectionRequests
                .FirstOrDefaultAsync(x => x.AttendanceCorrectionRequestId == id && x.OrganizationId == actor.OrganizationId, ct)
                ?? throw StaffAttendanceException.NotFound("The correction request");
            if (actor.UserId != null)
            {
                var subjectUserId = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == r.EmployeeId)
                    .Select(e => e.UserId).FirstOrDefaultAsync(ct);
                if (r.RequestedByUserId == actor.UserId || subjectUserId == actor.UserId)
                    throw new StaffAttendanceException(403, "OWN_REQUEST", "You can't decide your own correction request.");
            }
            if (!actor.IsOrganizationAdmin && r.ReviewerLevel == CorrectionReviewerLevels.OrganizationAdmin)
                throw new StaffAttendanceException(403, "ADMIN_REVIEW_REQUIRED", "Only the institute admin can decide HR staff's correction requests.");
            if (r.Status != CorrectionStatus.Pending) throw Decided();
            return r;
        }

        private static void Decide(AttendanceCorrectionRequest r, OrganizationActor actor, string status, string? note)
        {
            r.Status = status;
            r.PendingKey = null;
            r.ReviewedByUserId = actor.UserId;
            r.ReviewedBy = Trim(actor.Actor, 100);
            r.ReviewedAtUtc = DateTime.UtcNow;
            r.DecisionReason = string.IsNullOrWhiteSpace(note) ? null : note;
        }

        private async Task SaveDecisionAsync(CancellationToken ct)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw Decided();
            }
        }

        private async Task<List<CorrectionDto>> MapAsync(OrganizationActor actor, List<AttendanceCorrectionRequest> rows, bool reviewer, CancellationToken ct)
        {
            if (rows.Count == 0) return new List<CorrectionDto>();
            var ids = rows.Select(r => r.AttendanceCorrectionRequestId).ToList();
            var empIds = rows.Select(r => r.EmployeeId).Distinct().ToList();
            var people = await _db.Employees.AsNoTracking().Where(e => empIds.Contains(e.EmployeeId))
                .Select(e => new { e.EmployeeId, e.FirstName, e.LastName, e.UserId }).ToDictionaryAsync(e => e.EmployeeId, ct);
            var names = await ActorNamesAsync(rows.Select(r => r.ReviewedBy), ct);
            var files = await _db.AttendanceCorrectionAttachments.AsNoTracking().Where(a => ids.Contains(a.AttendanceCorrectionRequestId))
                .GroupBy(a => a.AttendanceCorrectionRequestId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
            return rows.Select(r =>
            {
                people.TryGetValue(r.EmployeeId, out var p);
                var pending = r.Status == CorrectionStatus.Pending;
                var mine = actor.UserId != null && (r.RequestedByUserId == actor.UserId || p?.UserId == actor.UserId);
                return new CorrectionDto
                {
                    Id = r.AttendanceCorrectionRequestId,
                    EmployeeId = r.EmployeeId,
                    EmployeeName = p == null ? $"Employee {r.EmployeeId}" : $"{p.FirstName} {p.LastName}".Trim(),
                    Date = r.Date.ToString("yyyy-MM-dd"),
                    Type = r.Type,
                    Status = r.Status,
                    ReviewerLevel = r.ReviewerLevel,
                    Original = new CorrectionValuesDto { CheckIn = Clock(r.OriginalCheckIn), CheckOut = Clock(r.OriginalCheckOut), Status = r.OriginalStatus, DayStatus = r.OriginalDayStatus },
                    Requested = new CorrectionValuesDto { CheckIn = Clock(r.RequestedCheckIn), CheckOut = Clock(r.RequestedCheckOut), DayStatus = r.RequestedDayStatus },
                    Reason = r.Reason,
                    RequestedAtUtc = DateTime.SpecifyKind(r.RequestedAtUtc, DateTimeKind.Utc),
                    ReviewedBy = r.ReviewedBy,
                    ReviewedByName = r.ReviewedBy == null ? null : names.GetValueOrDefault(r.ReviewedBy, r.ReviewedBy),
                    ReviewedAtUtc = r.ReviewedAtUtc is DateTime d ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : null,
                    DecisionReason = r.DecisionReason,
                    AppliedAtUtc = r.AppliedAtUtc is DateTime a ? DateTime.SpecifyKind(a, DateTimeKind.Utc) : null,
                    ReplacedOverride = r.ReplacedOverride,
                    AttachmentCount = files.TryGetValue(r.AttendanceCorrectionRequestId, out var n) ? n : 0,
                    CanWithdraw = pending && actor.UserId != null && r.RequestedByUserId == actor.UserId,
                    CanDecide = pending && reviewer && !mine &&
                                (actor.IsOrganizationAdmin || r.ReviewerLevel == CorrectionReviewerLevels.Hr),
                };
            }).ToList();
        }

        private static string Snapshot(EmployeeAttendance? raw, AttendanceDaySummary? day) =>
            AttendanceChangeRecorder.Snapshot(raw?.CheckIn, raw?.CheckOut, raw?.Status, day);

        private static TimeOnly? ParseTime(string? text, string field, Dictionary<string, string> errors)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (TimeOnly.TryParseExact(text.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return t;
            errors[field] = "Enter the time as HH:MM (24-hour).";
            return null;
        }

        private static void EnsurePunches(DateTime? checkIn, DateTime? checkOut, DateTime now)
        {
            if (checkIn > now || checkOut > now)
                throw StaffAttendanceException.Invalid("FUTURE_TIME", "A requested time can't be later than now.");
            if (checkIn != null && checkOut != null && checkOut <= checkIn)
                throw StaffAttendanceException.Invalid("INVALID_TIMES", "The check-out must be after the check-in.");
        }

        private static bool SameMinute(DateTime? a, DateTime? b) =>
            a == null || b == null ? a == b : a.Value.Ticks / TimeSpan.TicksPerMinute == b.Value.Ticks / TimeSpan.TicksPerMinute;

        private static decimal Hours(DateTime? checkIn, DateTime? checkOut) =>
            checkIn is DateTime i && checkOut is DateTime o && o > i ? Math.Round((decimal)(o - i).TotalHours, 2) : 0m;

        private static string? Clock(DateTime? at) => at?.ToString("HH:mm", CultureInfo.InvariantCulture);
        private static string Trim(string text, int max) => text.Length <= max ? text : text[..max];

        private static StaffAttendanceException WrongType(string message) => StaffAttendanceException.Invalid("WRONG_TYPE", message);
        private static StaffAttendanceException Field(string field, string message) =>
            StaffAttendanceException.Invalid("VALIDATION_FAILED", message, new Dictionary<string, string> { [field] = message });
        private static StaffAttendanceException Pending() =>
            StaffAttendanceException.Conflict("CORRECTION_PENDING", "A correction for this day is already waiting for a decision.");
        private static StaffAttendanceException Decided() =>
            StaffAttendanceException.Conflict("ALREADY_DECIDED", "This request has already been decided or withdrawn. Refresh and try again.");
    }
}
