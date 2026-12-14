using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services.Staff;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>
    /// HRMS Phase 1, Step 5: daily attendance processing. Builds each staff member's day from the work calendar, the
    /// shift recorded at check-in, punches and approved leave; decides it with <see cref="AttendanceRuleEngine"/>; and
    /// stores it in AttendanceDaySummaries once the day's cut-off (shift end + missed-check-out grace) has passed.
    /// Raw EmployeeAttendances rows are read, never written. HR overrides and locked months are never overwritten.
    /// </summary>
    public interface IAttendanceSummaryService
    {
        Task<DailyBoardDto> GetBoardAsync(OrganizationActor actor, DateOnly date, string? status, int? departmentId, string? search, CancellationToken ct = default);
        Task<List<IncompleteDayDto>> GetIncompleteAsync(OrganizationActor actor, DateOnly from, DateOnly to, CancellationToken ct = default);
        Task<DailyBoardRowDto> OverrideAsync(OrganizationActor actor, long summaryId, OverrideDayDto dto, CancellationToken ct = default);
        Task<RecomputeResultDto> RecomputeAsync(OrganizationActor actor, RecomputeDaysDto dto, CancellationToken ct = default);
        Task<List<MyDayDto>> GetMyDaysAsync(int organizationId, int employeeId, DateOnly from, DateOnly to, CancellationToken ct = default);
        /// <summary>The finalizer's run: every institute with a processing start date, up to <see cref="CatchUpDays"/> back.</summary>
        Task<RecomputeResultDto> FinalizeDueAsync(CancellationToken ct = default);
        /// <summary>
        /// Phase 2: decides one staff member's day again after its punches changed (an approved correction). The caller
        /// must already hold the month gate and have checked the month lock. HR overrides are kept, as in every recompute.
        /// </summary>
        Task<RecomputeResultDto> RecomputeDayInGateAsync(int organizationId, int employeeId, DateOnly date, CancellationToken ct = default);
    }

    public partial class AttendanceSummaryService : IAttendanceSummaryService
    {
        public const int CatchUpDays = 7;
        public const int MaxRangeDays = WorkCalendarService.MaxDays;
        public static readonly string[] OverrideStatuses = { DailyStatus.Present, DailyStatus.Late, DailyStatus.HalfDay, DailyStatus.Absent, DailyStatus.Leave };

        private readonly ApplicationDbContext _db;
        private readonly IWorkCalendarService _calendar;
        private readonly IDateTimeService _clock;
        private readonly IStaffAttendanceAccess _access;
        private readonly IAttendanceMonthGate _gate;

        public AttendanceSummaryService(ApplicationDbContext db, IWorkCalendarService calendar, IDateTimeService clock)
        {
            _db = db;
            _calendar = calendar;
            _clock = clock;
            _access = new StaffAttendanceAccess(db);
            _gate = new AttendanceMonthGate(db);
        }

        // ------------------------------------------------------------------ evaluation

        private sealed record Staff(int EmployeeId, int? UserId, string Name, string Role, int? DepartmentId, string Status, string AttendanceMode, bool HasJoiningDate);

        private sealed record Raw(int EmployeeId, DateOnly Date, DateTime? CheckIn, DateTime? CheckOut, string Status, int? ShiftId);

        /// <summary>One staff member's evaluated day. <see cref="Skip"/> says why it must not be stored.</summary>
        private sealed record Evaluated(Staff Staff, WorkDay Day, Shift? Shift, Raw? Raw, DayResult Result, bool Closed, string? Skip, string? Note);

        private const string SkipNoJoiningDate = "NoJoiningDate";
        private const string SkipTeachingOnly = "TeachingOnly";

        /// <summary>
        /// Staff whose attendance is tracked: active or on long leave, or with an exit date (the calendar then marks the
        /// days after it "not employed"). Resigned or inactive staff without an exit date are left out.
        /// </summary>
        private async Task<List<Staff>> TrackedStaffAsync(int org, IReadOnlyCollection<int>? only, CancellationToken ct)
        {
            var rows = await _db.Employees.AsNoTracking()
                .Where(e => e.OrganizationId == org && !e.IsDeleted && (only == null || only.Contains(e.EmployeeId)))
                .Select(e => new { e.EmployeeId, e.UserId, e.FirstName, e.LastName, e.Role, e.Status, e.AttendanceMode, e.ExitDate })
                .ToListAsync(ct);
            var ids = rows.Select(r => r.EmployeeId).ToList();
            var profiles = (await _db.EmployeeProfiles.AsNoTracking()
                    .Where(p => p.OrganizationId == org && !p.IsDeleted && ids.Contains(p.EmployeeId))
                    .Select(p => new { p.EmployeeId, p.DepartmentId, p.JoiningDate }).ToListAsync(ct))
                .GroupBy(p => p.EmployeeId).ToDictionary(g => g.Key, g => g.First());
            return rows
                .Where(r => StaffStatus.Normalize(r.Status) is StaffStatus.Active or StaffStatus.OnLeave || r.ExitDate != null)
                .Select(r => new Staff(r.EmployeeId, r.UserId, $"{r.FirstName} {r.LastName}".Trim(), r.Role, profiles.GetValueOrDefault(r.EmployeeId)?.DepartmentId,
                    StaffStatus.NormalizeOrActive(r.Status), r.AttendanceMode ?? AttendanceModes.Office,
                    profiles.GetValueOrDefault(r.EmployeeId)?.JoiningDate != null))
                .OrderBy(s => s.Name)
                .ToList();
        }

        /// <summary>Provisional until Phase 3 (leave types and balances): approved leave is paid unless its type says unpaid.</summary>
        public static bool LeaveTypeIsPaid(string? type)
        {
            var t = (type ?? string.Empty).Trim().ToLowerInvariant();
            return t is not ("unpaid" or "lop" or "loss of pay" or "lwp" or "leave without pay" or "unpaid leave");
        }

        private static string RawKey(string? status) => (status ?? string.Empty).Replace("_", "").Replace(" ", "").ToUpperInvariant();

        /// <summary>The day's cut-off in the institute's clock: shift end + grace, or the end of the day without a shift.</summary>
        public static DateTime CutOff(DateOnly date, ShiftRule? shift, int graceMinutes) =>
            (shift != null ? shift.EndOn(date) : date.AddDays(1).ToDateTime(TimeOnly.MinValue)).AddMinutes(graceMinutes);

        private async Task<List<Evaluated>> EvaluateAsync(int org, List<Staff> staff, DateOnly from, DateOnly to, DateTime now, AttendancePolicy policy, CancellationToken ct)
        {
            if (staff.Count == 0) return new List<Evaluated>();
            var ids = staff.Select(s => s.EmployeeId).ToList();
            var calendar = await _calendar.ResolveAsync(org, ids, from, to, ct);
            var raws = (await _db.EmployeeAttendances.AsNoTracking()
                    .Where(a => a.OrganizationId == org && !a.IsDeleted && ids.Contains(a.EmployeeId) && a.AttendanceDate >= from && a.AttendanceDate <= to)
                    .Select(a => new Raw(a.EmployeeId, a.AttendanceDate, a.CheckIn, a.CheckOut, a.Status, a.ShiftId))
                    .ToListAsync(ct))
                .GroupBy(r => (r.EmployeeId, r.Date)).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.CheckIn.HasValue).First());
            var leaves = await _db.LeaveRequests.AsNoTracking()
                .Where(l => l.OrganizationId == org && !l.IsDeleted && ids.Contains(l.EmployeeId) && l.Status == LeaveRequestStatus.Approved &&
                            l.StartDate <= to && l.EndDate >= from)
                .Select(l => new { l.EmployeeId, l.StartDate, l.EndDate, l.LeaveType })
                .ToListAsync(ct);
            var recordedShiftIds = raws.Values.Where(r => r.ShiftId != null).Select(r => r.ShiftId!.Value).Distinct().ToList();
            var recordedShifts = recordedShiftIds.Count == 0 ? new Dictionary<int, Shift>()
                : await _db.Shifts.AsNoTracking().Where(s => s.OrganizationId == org && recordedShiftIds.Contains(s.ShiftId)).ToDictionaryAsync(s => s.ShiftId, ct);
            var dayPolicy = new DayPolicy(policy.HolidayPaid, policy.WeeklyOffPaid, policy.IncompleteIsPayable);

            var result = new List<Evaluated>();
            foreach (var s in staff)
            {
                if (!calendar.TryGetValue(s.EmployeeId, out var days)) continue;
                foreach (var day in days)
                {
                    raws.TryGetValue((s.EmployeeId, day.Date), out var raw);
                    // The shift recorded at check-in wins over a later reassignment (same rule as the Step 4 today view).
                    var shift = raw?.ShiftId is int sid && sid != day.Shift?.ShiftId && recordedShifts.TryGetValue(sid, out var rec) ? rec : day.Shift;
                    var rule = shift == null ? null : WorkCalendarService.ToRule(shift);
                    var closed = now >= CutOff(day.Date, rule, policy.MissedCheckoutGraceMinutes);

                    var leave = leaves.FirstOrDefault(l => l.EmployeeId == s.EmployeeId && l.StartDate <= day.Date && l.EndDate >= day.Date);
                    var rawKey = RawKey(raw?.Status);
                    var noPunch = raw?.CheckIn == null;
                    var onLeave = leave != null || (noPunch && rawKey == "ONLEAVE") || (noPunch && s.Status == StaffStatus.OnLeave);
                    string? note = leave != null ? $"{leave.LeaveType} leave (paid status provisional until Phase 3)"
                        : onLeave ? "On leave (paid status provisional until Phase 3)" : null;

                    var r = AttendanceRuleEngine.Evaluate(new DayInput
                    {
                        Date = day.Date,
                        Shift = rule,
                        // The calendar already applied joining and exit dates.
                        JoiningDate = day.Employed ? null : day.Date.AddDays(1),
                        IsHoliday = day.Holiday != null,
                        IsWeeklyOff = day.IsWeeklyOff,
                        OnApprovedLeave = onLeave,
                        LeaveIsPaid = leave == null || LeaveTypeIsPaid(leave.LeaveType),
                        CheckIn = raw?.CheckIn,
                        CheckOut = raw?.CheckOut,
                        AttendanceMode = s.AttendanceMode,
                        DayClosed = closed,
                        Policy = dayPolicy,
                    });

                    // HR marked the day by hand without punches (existing HR "mark attendance"): respect that status.
                    if (noPunch && raw != null && r.Status is DailyStatus.Absent or DailyStatus.Pending)
                    {
                        (string, decimal)? manual = rawKey switch
                        {
                            "PRESENT" => (DailyStatus.Present, 1m),
                            "LATE" => (DailyStatus.Late, 1m),
                            "HALFDAY" => (DailyStatus.HalfDay, 0.5m),
                            _ => null,
                        };
                        if (manual.HasValue)
                        {
                            var (st, pay) = manual.Value;
                            r = r with { Status = st, PayableFraction = pay, IsFinal = closed };
                            note = "Marked by HR without check-in times";
                        }
                    }

                    string? skip = null;
                    if (string.Equals(s.AttendanceMode, AttendanceModes.TeachingOnly, StringComparison.OrdinalIgnoreCase) && DailyStatus.IsScheduled(r.Status))
                    {
                        skip = SkipTeachingOnly;
                        note = "Teaching-only mode: decided from verified classes in Step 6, not stored yet";
                    }
                    else if (r.Status == DailyStatus.Absent && noPunch && !s.HasJoiningDate &&
                             (policy.DailyProcessingFrom == null || day.Date < policy.DailyProcessingFrom.Value))
                    {
                        // No joining date: never create a historical absence (only days from the processing start date).
                        skip = SkipNoJoiningDate;
                        note = "No joining date: not marked absent before automatic processing started";
                    }
                    result.Add(new Evaluated(s, day, shift, raw, r, closed, skip, note));
                }
            }
            return result;
        }

        /// <summary>HR roles that may see and resolve every staff member's daily attendance.</summary>
        public static readonly UserRole[] StaffAttendanceRoles = StaffAttendanceAccess.HrRoles;

        /// <summary>Staff daily attendance is for the institute admin and HR roles only (shared rule, see <see cref="StaffAttendanceAccess"/>).</summary>
        private Task EnsureStaffAttendanceAccessAsync(OrganizationActor actor, CancellationToken ct) => _access.EnsureAsync(actor, ct);

        private async Task<AttendancePolicy> PolicyAsync(int org, CancellationToken ct) =>
            await _db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(p => p.OrganizationId == org, ct)
            ?? new AttendancePolicy { OrganizationId = org };

        private async Task<HashSet<(int, int)>> LockedMonthsAsync(int org, DateOnly from, DateOnly to, CancellationToken ct)
        {
            var locks = await _db.AttendanceMonthLocks.AsNoTracking().Where(l => l.OrganizationId == org)
                .Select(l => new { l.Year, l.Month }).ToListAsync(ct);
            return locks.Select(l => (l.Year, l.Month))
                .Where(l => new DateOnly(l.Year, l.Month, 1) <= to && new DateOnly(l.Year, l.Month, 1).AddMonths(1) > from).ToHashSet();
        }

        // ------------------------------------------------------------------ storing

        /// <summary>
        /// Stores closed days. <paramref name="replaceFinal"/>: recompute replaces stored rule results; the finalizer only
        /// fills days that are not stored yet (or stored as provisional). Overrides and locked months are always kept.
        /// </summary>
        private async Task<RecomputeResultDto> StoreAsync(int org, List<Evaluated> days, DateOnly from, DateOnly to, bool replaceFinal, CancellationToken ct,
            OrganizationActor? logAs = null)
        {
            var outcome = new RecomputeResultDto();
            if (days.Count == 0) return outcome;
            var ids = days.Select(d => d.Staff.EmployeeId).Distinct().ToList();
            var existing = await _db.AttendanceDaySummaries
                .Where(s => s.OrganizationId == org && ids.Contains(s.EmployeeId) && s.Date >= from && s.Date <= to)
                .ToDictionaryAsync(s => (s.EmployeeId, s.Date), ct);
            var locked = await LockedMonthsAsync(org, from, to, ct);
            var now = DateTime.UtcNow;

            foreach (var d in days)
            {
                var key = (d.Staff.EmployeeId, d.Day.Date);
                existing.TryGetValue(key, out var row);
                if (row?.Source == AttendanceSummarySources.HrOverride) { outcome.SkippedOverride++; continue; }
                if (locked.Contains((d.Day.Date.Year, d.Day.Date.Month))) { outcome.SkippedLockedMonth++; continue; }
                if (!d.Closed) { outcome.SkippedNotClosed++; continue; }
                if (d.Skip == SkipNoJoiningDate) { outcome.SkippedNoJoiningDate++; continue; }
                if (d.Skip == SkipTeachingOnly) { outcome.SkippedTeachingOnly++; continue; }
                if (row != null && row.IsFinal && !replaceFinal) { outcome.Unchanged++; continue; }

                var r = d.Result;
                string? before = null;
                if (row == null)
                {
                    row = new AttendanceDaySummary { OrganizationId = org, EmployeeId = d.Staff.EmployeeId, Date = d.Day.Date };
                    _db.AttendanceDaySummaries.Add(row);
                }
                else if (Same(row, d))
                {
                    outcome.Unchanged++;
                    continue;
                }
                else if (logAs != null && row.IsFinal && (row.Status != r.Status || row.PayableFraction != r.PayableFraction))
                {
                    // Phase 2: a decided day that the rules now decide differently is kept in the change log.
                    before = AttendanceChangeRecorder.Snapshot(d.Raw?.CheckIn, d.Raw?.CheckOut, d.Raw?.Status, row);
                }
                row.ShiftId = d.Shift?.ShiftId;
                row.Status = r.Status;
                row.ScheduledMinutes = r.ScheduledMinutes;
                row.WorkedMinutes = r.WorkedMinutes;
                row.TeachingMinutes = r.TeachingMinutes;
                row.IsLate = r.IsLate;
                row.LateMinutes = r.LateMinutes;
                row.IsEarlyLeave = r.IsEarlyLeave;
                row.EarlyMinutes = r.EarlyMinutes;
                row.WorkedOnOffDay = r.WorkedOnOffDay;
                row.PayableFraction = r.PayableFraction;
                row.Source = AttendanceSummarySources.Rule;
                row.IsFinal = r.IsFinal;
                row.RuleVersion = r.RuleVersion;
                row.ComputedAtUtc = now;
                outcome.Written++;
                if (before != null)
                    _db.AttendanceChangeLogs.Add(AttendanceChangeRecorder.Entry(logAs!, d.Staff.EmployeeId, d.Day.Date, AttendanceChangeSources.Recompute, null,
                        before, AttendanceChangeRecorder.Snapshot(d.Raw?.CheckIn, d.Raw?.CheckOut, d.Raw?.Status, row), "Decided again by the attendance rules."));
            }
            await _db.SaveChangesAsync(ct);
            return outcome;
        }

        private static bool Same(AttendanceDaySummary row, Evaluated d) =>
            row.IsFinal && row.Status == d.Result.Status && row.ShiftId == d.Shift?.ShiftId && row.WorkedMinutes == d.Result.WorkedMinutes &&
            row.LateMinutes == d.Result.LateMinutes && row.EarlyMinutes == d.Result.EarlyMinutes && row.IsLate == d.Result.IsLate &&
            row.IsEarlyLeave == d.Result.IsEarlyLeave && row.WorkedOnOffDay == d.Result.WorkedOnOffDay &&
            row.PayableFraction == d.Result.PayableFraction && row.ScheduledMinutes == d.Result.ScheduledMinutes &&
            row.RuleVersion == d.Result.RuleVersion;

        public async Task<RecomputeResultDto> FinalizeDueAsync(CancellationToken ct = default)
        {
            var total = new RecomputeResultDto();
            var now = _clock.Now();
            var today = DateOnly.FromDateTime(now);
            var orgs = await _db.AttendancePolicies.AsNoTracking()
                .Where(p => p.DailyProcessingFrom != null && p.DailyProcessingFrom <= today)
                .ToListAsync(ct);
            foreach (var policy in orgs)
            {
                var start = policy.DailyProcessingFrom!.Value;
                var from = start > today.AddDays(-CatchUpDays) ? start : today.AddDays(-CatchUpDays);
                // Step 6: never races a month lock.
                await using var gate = await _gate.EnterAsync(policy.OrganizationId, MonthsIn(from, today), ct);
                var staff = await TrackedStaffAsync(policy.OrganizationId, null, ct);
                // Only days that are not stored yet, or stored as provisional, are evaluated again.
                var done = (await _db.AttendanceDaySummaries.AsNoTracking()
                        .Where(s => s.OrganizationId == policy.OrganizationId && s.Date >= from && s.Date <= today &&
                                    (s.IsFinal || s.Source == AttendanceSummarySources.HrOverride))
                        .Select(s => new { s.EmployeeId, s.Date }).ToListAsync(ct))
                    .Select(x => (x.EmployeeId, x.Date)).ToHashSet();
                var evaluated = (await EvaluateAsync(policy.OrganizationId, staff, from, today, now, policy, ct))
                    .Where(d => !done.Contains((d.Staff.EmployeeId, d.Day.Date)) && d.Closed)
                    .ToList();
                var r = await StoreAsync(policy.OrganizationId, evaluated, from, today, replaceFinal: false, ct,
                    logAs: new OrganizationActor(policy.OrganizationId, "System:DailyProcessing", false));
                total.Written += r.Written;
                total.Unchanged += r.Unchanged;
                total.SkippedOverride += r.SkippedOverride;
                total.SkippedLockedMonth += r.SkippedLockedMonth;
                total.SkippedNoJoiningDate += r.SkippedNoJoiningDate;
                total.SkippedTeachingOnly += r.SkippedTeachingOnly;
            }
            return total;
        }

        public async Task<RecomputeResultDto> RecomputeAsync(OrganizationActor actor, RecomputeDaysDto dto, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw StaffAttendanceException.Forbidden("Only the institute admin can recompute daily statuses.");
            var (from, to) = ParseRange(dto.From, dto.To);
            var today = _clock.Today();
            if (to > today) throw StaffAttendanceException.Invalid("INVALID_RANGE", "The range can't end after today.");
            var only = dto.EmployeeIds is { Count: > 0 } ? dto.EmployeeIds.Distinct().ToList() : null;
            var staff = await TrackedStaffAsync(actor.OrganizationId, only, ct);
            if (only != null && staff.Count != only.Count)
                throw StaffAttendanceException.Invalid("INVALID_EMPLOYEES", "Some of the chosen staff are not tracked staff of this institute.");
            var policy = await PolicyAsync(actor.OrganizationId, ct);
            await using var gate = await _gate.EnterAsync(actor.OrganizationId, MonthsIn(from, to), ct);
            var evaluated = await EvaluateAsync(actor.OrganizationId, staff, from, to, _clock.Now(), policy, ct);
            return await StoreAsync(actor.OrganizationId, evaluated, from, to, replaceFinal: true, ct, logAs: actor);
        }

        public async Task<RecomputeResultDto> RecomputeDayInGateAsync(int organizationId, int employeeId, DateOnly date, CancellationToken ct = default)
        {
            var staff = await TrackedStaffAsync(organizationId, new[] { employeeId }, ct);
            if (staff.Count == 0) return new RecomputeResultDto();
            var policy = await PolicyAsync(organizationId, ct);
            var evaluated = await EvaluateAsync(organizationId, staff, date, date, _clock.Now(), policy, ct);
            return await StoreAsync(organizationId, evaluated, date, date, replaceFinal: true, ct);
        }

        private static (DateOnly, DateOnly) ParseRange(string? fromText, string? toText)
        {
            if (!DateOnly.TryParseExact(fromText?.Trim(), "yyyy-MM-dd", out var from) || !DateOnly.TryParseExact(toText?.Trim(), "yyyy-MM-dd", out var to))
                throw StaffAttendanceException.Invalid("INVALID_RANGE", "Enter the dates as YYYY-MM-DD.");
            if (to < from || to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
                throw StaffAttendanceException.Invalid("INVALID_RANGE", $"Choose a range of 1 to {MaxRangeDays} days.");
            return (from, to);
        }

        // ------------------------------------------------------------------ board

        private static string? Clock(DateTime? t) => t?.ToString("yyyy-MM-dd'T'HH:mm:ss");

        public async Task<DailyBoardDto> GetBoardAsync(OrganizationActor actor, DateOnly date, string? status, int? departmentId, string? search, CancellationToken ct = default)
        {
            var now = _clock.Now();
            var today = DateOnly.FromDateTime(now);
            if (date > today) throw StaffAttendanceException.Invalid("INVALID_DATE", "Choose today or an earlier date.");
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            var org = actor.OrganizationId;
            var policy = await PolicyAsync(org, ct);
            var staff = await TrackedStaffAsync(org, null, ct);
            var evaluated = await EvaluateAsync(org, staff, date, date, now, policy, ct);
            var stored = await _db.AttendanceDaySummaries.AsNoTracking()
                .Where(s => s.OrganizationId == org && s.Date == date).ToDictionaryAsync(s => s.EmployeeId, ct);
            var departments = await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org)
                .ToDictionaryAsync(d => d.DepartmentId, d => d.Name, ct);
            var locked = (await LockedMonthsAsync(org, date, date, ct)).Count > 0;

            var rows = evaluated.Select(e => ToRow(e, stored.GetValueOrDefault(e.Staff.EmployeeId), departments, date == today)).ToList();
            var counts = rows.GroupBy(r => r.Status).ToDictionary(g => g.Key, g => g.Count());

            IEnumerable<DailyBoardRowDto> filtered = rows;
            if (!string.IsNullOrWhiteSpace(status)) filtered = filtered.Where(r => string.Equals(r.Status, status.Trim(), StringComparison.OrdinalIgnoreCase));
            if (departmentId is int dep) filtered = filtered.Where(r => r.DepartmentId == dep);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                filtered = filtered.Where(r => r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Role.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            return new DailyBoardDto
            {
                Date = date.ToString("yyyy-MM-dd"),
                IsToday = date == today,
                ProcessingFrom = policy.DailyProcessingFrom?.ToString("yyyy-MM-dd"),
                MonthLocked = locked,
                Total = rows.Count,
                Counts = counts,
                Rows = filtered.ToList(),
            };
        }

        private static DailyBoardRowDto ToRow(Evaluated e, AttendanceDaySummary? s, IReadOnlyDictionary<int, string> departments, bool isToday)
        {
            var shift = e.Shift;
            var row = new DailyBoardRowDto
            {
                EmployeeId = e.Staff.EmployeeId,
                Name = e.Staff.Name,
                Role = e.Staff.Role,
                DepartmentId = e.Staff.DepartmentId,
                DepartmentName = e.Staff.DepartmentId is int d && departments.TryGetValue(d, out var dn) ? dn : null,
                Date = e.Day.Date.ToString("yyyy-MM-dd"),
                ShiftName = shift?.Name,
                ShiftTime = shift == null ? null : $"{shift.StartTime:HH\\:mm}–{shift.EndTime:HH\\:mm}",
                HolidayName = e.Day.Holiday,
                CheckIn = Clock(e.Raw?.CheckIn),
                CheckOut = Clock(e.Raw?.CheckOut),
                Note = e.Note,
            };
            if (s != null)
            {
                row.Status = s.Status;
                row.WorkedMinutes = s.WorkedMinutes;
                row.IsLate = s.IsLate;
                row.LateMinutes = s.LateMinutes;
                row.IsEarlyLeave = s.IsEarlyLeave;
                row.EarlyMinutes = s.EarlyMinutes;
                row.WorkedOnOffDay = s.WorkedOnOffDay;
                row.PayableFraction = s.PayableFraction;
                row.SummaryId = s.AttendanceDaySummaryId;
                if (s.Source == AttendanceSummarySources.HrOverride)
                {
                    row.Origin = DayOrigins.Override;
                    row.OverrideBy = s.OverrideBy;
                    row.OverrideReason = s.OverrideReason;
                    row.OverrideAtUtc = s.OverrideAtUtc;
                    row.Note = null;
                }
                else row.Origin = DayOrigins.Final;
                return row;
            }
            var r = e.Result;
            row.Status = e.Skip == SkipNoJoiningDate || e.Skip == SkipTeachingOnly ? BoardStatuses.NoRecord : r.Status;
            row.WorkedMinutes = r.WorkedMinutes;
            row.IsLate = r.IsLate;
            row.LateMinutes = r.LateMinutes;
            row.IsEarlyLeave = r.IsEarlyLeave;
            row.EarlyMinutes = r.EarlyMinutes;
            row.WorkedOnOffDay = r.WorkedOnOffDay;
            row.PayableFraction = row.Status == BoardStatuses.NoRecord ? 0m : r.PayableFraction;
            row.Origin = isToday && !e.Closed ? DayOrigins.Live : DayOrigins.Preview;
            return row;
        }

        // ------------------------------------------------------------------ incomplete queue and overrides

        public async Task<List<IncompleteDayDto>> GetIncompleteAsync(OrganizationActor actor, DateOnly from, DateOnly to, CancellationToken ct = default)
        {
            if (to < from || to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
                throw StaffAttendanceException.Invalid("INVALID_RANGE", $"Choose a range of 1 to {MaxRangeDays} days.");
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            var org = actor.OrganizationId;
            var items = await _db.AttendanceDaySummaries.AsNoTracking()
                .Where(s => s.OrganizationId == org && s.Status == DailyStatus.Incomplete && s.Source == AttendanceSummarySources.Rule &&
                            s.Date >= from && s.Date <= to)
                .OrderByDescending(s => s.Date).ToListAsync(ct);
            if (items.Count == 0) return new List<IncompleteDayDto>();
            var ids = items.Select(i => i.EmployeeId).Distinct().ToList();
            var people = await _db.Employees.AsNoTracking().Where(e => e.OrganizationId == org && ids.Contains(e.EmployeeId))
                .Select(e => new { e.EmployeeId, e.UserId, e.FirstName, e.LastName, e.Role }).ToDictionaryAsync(e => e.EmployeeId, ct);
            var raws = await _db.EmployeeAttendances.AsNoTracking()
                .Where(a => a.OrganizationId == org && !a.IsDeleted && ids.Contains(a.EmployeeId) && a.AttendanceDate >= from && a.AttendanceDate <= to && a.CheckIn != null)
                .Select(a => new { a.EmployeeId, a.AttendanceDate, a.CheckIn }).ToListAsync(ct);
            var shiftIds = items.Where(i => i.ShiftId != null).Select(i => i.ShiftId!.Value).Distinct().ToList();
            var shifts = await _db.Shifts.AsNoTracking().Where(s => s.OrganizationId == org && shiftIds.Contains(s.ShiftId)).ToDictionaryAsync(s => s.ShiftId, s => s.Name, ct);
            var locked = await LockedMonthsAsync(org, from, to, ct);

            return items.Select(i =>
            {
                var p = people.GetValueOrDefault(i.EmployeeId);
                var own = p?.UserId != null && p.UserId == actor.UserId;
                var isLocked = locked.Contains((i.Date.Year, i.Date.Month));
                return new IncompleteDayDto
                {
                    SummaryId = i.AttendanceDaySummaryId,
                    EmployeeId = i.EmployeeId,
                    Name = p == null ? $"Employee {i.EmployeeId}" : $"{p.FirstName} {p.LastName}".Trim(),
                    Role = p?.Role ?? string.Empty,
                    Date = i.Date.ToString("yyyy-MM-dd"),
                    ShiftName = i.ShiftId is int sid && shifts.TryGetValue(sid, out var sn) ? sn : null,
                    CheckIn = Clock(raws.FirstOrDefault(r => r.EmployeeId == i.EmployeeId && r.AttendanceDate == i.Date)?.CheckIn),
                    IsLate = i.IsLate,
                    LateMinutes = i.LateMinutes,
                    CanResolve = !own && !isLocked,
                    CannotResolveReason = own ? "You can't resolve your own attendance." : isLocked ? "This month is locked." : null,
                };
            }).ToList();
        }

        public static decimal PayableFor(string status) => status switch
        {
            DailyStatus.Present or DailyStatus.Late or DailyStatus.Leave => 1m,
            DailyStatus.HalfDay => 0.5m,
            _ => 0m,
        };

        public async Task<DailyBoardRowDto> OverrideAsync(OrganizationActor actor, long summaryId, OverrideDayDto dto, CancellationToken ct = default)
        {
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            var org = actor.OrganizationId;
            var row = await _db.AttendanceDaySummaries.FirstOrDefaultAsync(s => s.AttendanceDaySummaryId == summaryId && s.OrganizationId == org, ct)
                ?? throw StaffAttendanceException.NotFound("The attendance day");
            var errors = new Dictionary<string, string>();
            var status = OverrideStatuses.FirstOrDefault(s => string.Equals(s, dto.Status?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (status == null) errors["status"] = "Choose Present, Late, Half day, Absent or Leave.";
            var reason = dto.Reason?.Trim() ?? string.Empty;
            if (reason.Length < 3) errors["reason"] = "Enter a reason (at least 3 characters).";
            else if (reason.Length > 500) errors["reason"] = "Keep the reason under 500 characters.";
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);

            if (row.Status is DailyStatus.Holiday or DailyStatus.WeeklyOff or DailyStatus.NotEmployed)
                throw StaffAttendanceException.Conflict("NOT_A_WORKING_DAY", "This day is not a working day for this person. Change the calendar or employment dates instead.");
            var employee = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == row.EmployeeId && e.OrganizationId == org)
                .Select(e => new { e.UserId }).FirstOrDefaultAsync(ct);
            if (employee?.UserId != null && employee.UserId == actor.UserId)
                throw StaffAttendanceException.Forbidden("You can't change your own attendance.");

            // Step 6: the lock check and the save happen inside the month gate, so a lock can't slip in between.
            await using (await _gate.EnterAsync(org, new[] { row.Date }, ct))
            {
                if ((await LockedMonthsAsync(org, row.Date, row.Date, ct)).Count > 0)
                    throw StaffAttendanceException.Conflict("MONTH_LOCKED", "This month is locked, so its attendance can't change.");

                var raw = await _db.EmployeeAttendances.AsNoTracking()
                    .Where(a => a.OrganizationId == org && a.EmployeeId == row.EmployeeId && a.AttendanceDate == row.Date && !a.IsDeleted)
                    .Select(a => new { a.CheckIn, a.CheckOut, a.Status }).FirstOrDefaultAsync(ct);
                var before = AttendanceChangeRecorder.Snapshot(raw?.CheckIn, raw?.CheckOut, raw?.Status, row);
                row.Status = status!;
                row.PayableFraction = PayableFor(status!);
                row.Source = AttendanceSummarySources.HrOverride;
                row.OverrideBy = actor.Actor;
                row.OverrideReason = reason;
                row.OverrideAtUtc = DateTime.UtcNow;
                row.IsFinal = true;
                // Phase 2: every override is kept in the change log; the row itself holds only the latest one.
                _db.AttendanceChangeLogs.Add(AttendanceChangeRecorder.Entry(actor, row.EmployeeId, row.Date, AttendanceChangeSources.DayOverride, null,
                    before, AttendanceChangeRecorder.Snapshot(raw?.CheckIn, raw?.CheckOut, raw?.Status, row), reason));
                await _db.SaveChangesAsync(ct);
            }

            var board = await GetBoardAsync(actor, row.Date, null, null, null, ct);
            return board.Rows.FirstOrDefault(r => r.EmployeeId == row.EmployeeId) ?? new DailyBoardRowDto
            {
                EmployeeId = row.EmployeeId,
                Date = row.Date.ToString("yyyy-MM-dd"),
                Status = row.Status,
                Origin = DayOrigins.Override,
                SummaryId = row.AttendanceDaySummaryId,
                OverrideBy = row.OverrideBy,
                OverrideReason = row.OverrideReason,
                OverrideAtUtc = row.OverrideAtUtc,
                PayableFraction = row.PayableFraction,
            };
        }

        // ------------------------------------------------------------------ staff self-service

        public async Task<List<MyDayDto>> GetMyDaysAsync(int organizationId, int employeeId, DateOnly from, DateOnly to, CancellationToken ct = default)
        {
            if (to < from || to.DayNumber - from.DayNumber + 1 > MaxRangeDays)
                throw StaffAttendanceException.Invalid("INVALID_RANGE", $"Choose a range of 1 to {MaxRangeDays} days.");
            var stored = await _db.AttendanceDaySummaries.AsNoTracking()
                .Where(s => s.OrganizationId == organizationId && s.EmployeeId == employeeId && s.Date >= from && s.Date <= to)
                .ToListAsync(ct);
            var list = stored.Select(s => new MyDayDto
            {
                Date = s.Date.ToString("yyyy-MM-dd"),
                Status = s.Status,
                Origin = s.Source == AttendanceSummarySources.HrOverride ? DayOrigins.Override : DayOrigins.Final,
                IsLate = s.IsLate,
                LateMinutes = s.LateMinutes,
                IsEarlyLeave = s.IsEarlyLeave,
                EarlyMinutes = s.EarlyMinutes,
                WorkedMinutes = s.WorkedMinutes,
                WorkedOnOffDay = s.WorkedOnOffDay,
            }).ToList();

            // Today, before it is stored: the live status (same inputs as the board).
            var now = _clock.Now();
            var today = DateOnly.FromDateTime(now);
            if (today >= from && today <= to && stored.All(s => s.Date != today))
            {
                var staff = await TrackedStaffAsync(organizationId, new[] { employeeId }, ct);
                var policy = await PolicyAsync(organizationId, ct);
                var e = (await EvaluateAsync(organizationId, staff, today, today, now, policy, ct)).FirstOrDefault();
                if (e != null && e.Skip == null)
                {
                    list.Add(new MyDayDto
                    {
                        Date = today.ToString("yyyy-MM-dd"),
                        Status = e.Result.Status,
                        Origin = e.Closed ? DayOrigins.Preview : DayOrigins.Live,
                        IsLate = e.Result.IsLate,
                        LateMinutes = e.Result.LateMinutes,
                        IsEarlyLeave = e.Result.IsEarlyLeave,
                        EarlyMinutes = e.Result.EarlyMinutes,
                        WorkedMinutes = e.Result.WorkedMinutes,
                        WorkedOnOffDay = e.Result.WorkedOnOffDay,
                    });
                }
            }
            return list.OrderBy(d => d.Date).ToList();
        }
    }
}
