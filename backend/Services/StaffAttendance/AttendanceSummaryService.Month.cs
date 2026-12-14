using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.DTOs.CoursePlanning;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.CoursePlanning;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services.CoursePlanning;
using TalentSphereAPI.Services.Staff;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>
    /// HRMS Phase 1, Step 6: monthly attendance statements (D6, D7), month finalization, locking with saved statement
    /// snapshots (S1), admin-only unlocking with a reason (S3) and the append-only month audit trail. Built on the Step 5
    /// day evaluation and storage in <see cref="AttendanceSummaryService"/> and on <see cref="MonthlyAttendanceCalculator"/>.
    /// Attendance only: no salary figures.
    /// </summary>
    public interface IMonthlyAttendanceService
    {
        Task<MonthOverviewDto> GetMonthAsync(OrganizationActor actor, int year, int month, MonthFilter filter, CancellationToken ct = default);
        Task<MonthStatementDto> GetStatementAsync(OrganizationActor actor, int employeeId, int year, int month, CancellationToken ct = default);
        Task<MonthStatementDto> GetMyStatementAsync(int organizationId, int employeeId, int year, int month, CancellationToken ct = default);
        Task<byte[]> ExportAsync(OrganizationActor actor, int year, int month, MonthFilter filter, CancellationToken ct = default);
        Task<FinalizeMonthResultDto> FinalizeMonthAsync(OrganizationActor actor, int year, int month, FinalizeMonthDto dto, CancellationToken ct = default);
        Task<MonthOverviewDto> LockMonthAsync(OrganizationActor actor, int year, int month, CancellationToken ct = default);
        Task<MonthOverviewDto> UnlockMonthAsync(OrganizationActor actor, int year, int month, UnlockMonthDto dto, CancellationToken ct = default);
        Task<List<MonthEventDto>> GetHistoryAsync(OrganizationActor actor, int year, int month, CancellationToken ct = default);
    }

    public sealed record MonthFilter(string? Search = null, string? Role = null, string? Shift = null, string? Status = null);

    public static class MonthRowStatusFilters
    {
        public const string Unresolved = "Unresolved";
        public const string Provisional = "Provisional";
        public const string Locked = "Locked";
        public const string Incomplete = "Incomplete";
        public const string Absent = "Absent";
        public const string Pending = "Pending";
    }

    public partial class AttendanceSummaryService : IMonthlyAttendanceService
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        public const string LockedMessage = "This month is locked, so its attendance can't change.";

        // ------------------------------------------------------------------ loading a month

        private sealed class TeachDay
        {
            public int Classes, Held, Missed, Verified, Rejected, Pending, Open, ScheduledMinutes, CreditedMinutes;
            public MonthTeachingDayDto ToDto() => new()
            {
                Classes = Classes, Held = Held, Missed = Missed, Verified = Verified, Rejected = Rejected, PendingReviews = Pending,
                ScheduledMinutes = ScheduledMinutes, CreditedMinutes = CreditedMinutes,
            };
        }

        private sealed record Inactive(int EmployeeId, string Name, string Role);

        private sealed class MonthData
        {
            public int Org;
            public int Year, Month;
            public DateOnly First, Last, Today;
            public AttendancePolicy Policy = null!;
            public List<Staff> Staff = new();
            public Dictionary<int, List<Evaluated>> Days = new();
            public Dictionary<(int, DateOnly), AttendanceDaySummary> Stored = new();
            public Dictionary<int, int> MentorByEmployee = new();
            public Dictionary<(int, DateOnly), TeachDay> Teaching = new();
            public Dictionary<int, MonthTeachingDto> TeachingMonth = new();
            public AttendanceMonthLock? Lock;
            public Dictionary<int, AttendanceMonthStatement> Snapshots = new();
            public List<Inactive> InactiveWithAttendance = new();
        }

        private static (DateOnly First, DateOnly Last) MonthRange(int year, int month)
        {
            if (year < 2000 || year > 2100 || month < 1 || month > 12)
                throw StaffAttendanceException.Invalid("INVALID_MONTH", "Choose a valid month and year.");
            var first = new DateOnly(year, month, 1);
            return (first, first.AddMonths(1).AddDays(-1));
        }

        private async Task<MonthData> LoadMonthAsync(int org, int year, int month, IReadOnlyCollection<int>? only, CancellationToken ct)
        {
            var (first, last) = MonthRange(year, month);
            var now = _clock.Now();
            var d = new MonthData { Org = org, Year = year, Month = month, First = first, Last = last, Today = DateOnly.FromDateTime(now) };
            d.Policy = await PolicyAsync(org, ct);
            d.Staff = await TrackedStaffAsync(org, only, ct);
            var ids = d.Staff.Select(s => s.EmployeeId).ToList();

            await LoadTeachingAsync(d, ids, now, ct);

            var evaluated = await EvaluateAsync(org, d.Staff, first, last, now, d.Policy, ct);
            d.Days = evaluated.Select(e => MapTeachingOnly(d, e)).GroupBy(e => e.Staff.EmployeeId)
                .ToDictionary(g => g.Key, g => g.OrderBy(e => e.Day.Date).ToList());
            d.Stored = await _db.AttendanceDaySummaries.AsNoTracking()
                .Where(s => s.OrganizationId == org && ids.Contains(s.EmployeeId) && s.Date >= first && s.Date <= last)
                .ToDictionaryAsync(s => (s.EmployeeId, s.Date), ct);
            d.Lock = await _db.AttendanceMonthLocks.AsNoTracking().FirstOrDefaultAsync(l => l.OrganizationId == org && l.Year == year && l.Month == month, ct);
            d.Snapshots = await _db.AttendanceMonthStatements.AsNoTracking()
                .Where(s => s.OrganizationId == org && s.Year == year && s.Month == month && s.ActiveKey == true && ids.Contains(s.EmployeeId))
                .ToDictionaryAsync(s => s.EmployeeId, ct);

            if (only == null)
            {
                // Not tracked (resigned or inactive) but no exit date, and attendance in this month: never left out silently.
                var inactive = await _db.Employees.AsNoTracking()
                    .Where(e => e.OrganizationId == org && !e.IsDeleted && e.ExitDate == null && !ids.Contains(e.EmployeeId))
                    .Select(e => new { e.EmployeeId, e.FirstName, e.LastName, e.Role, e.Status }).ToListAsync(ct);
                var candidates = inactive.Where(e => StaffStatus.Normalize(e.Status) is not (StaffStatus.Active or StaffStatus.OnLeave)).ToList();
                var candidateIds = candidates.Select(c => c.EmployeeId).ToList();
                var withAttendance = candidateIds.Count == 0 ? new List<int>() : await _db.EmployeeAttendances.AsNoTracking()
                    .Where(a => a.OrganizationId == org && !a.IsDeleted && candidateIds.Contains(a.EmployeeId) && a.AttendanceDate >= first && a.AttendanceDate <= last)
                    .Select(a => a.EmployeeId).Distinct().ToListAsync(ct);
                d.InactiveWithAttendance = candidates.Where(c => withAttendance.Contains(c.EmployeeId))
                    .Select(c => new Inactive(c.EmployeeId, $"{c.FirstName} {c.LastName}".Trim(), c.Role)).OrderBy(c => c.Name).ToList();
            }
            return d;
        }

        /// <summary>D7 teaching from the workload engine: classes, outcomes and verified credited minutes per mentor and day.</summary>
        private async Task LoadTeachingAsync(MonthData d, List<int> employeeIds, DateTime now, CancellationToken ct)
        {
            var mentors = await _db.Mentors.AsNoTracking()
                .Where(m => m.OrganizationId == d.Org && employeeIds.Contains(m.EmployeeId))
                .Select(m => new { m.MentorId, m.EmployeeId }).ToListAsync(ct);
            d.MentorByEmployee = mentors.GroupBy(m => m.EmployeeId).ToDictionary(g => g.Key, g => g.OrderBy(m => m.MentorId).First().MentorId);
            if (d.MentorByEmployee.Count == 0) return;
            var employeeByMentor = d.MentorByEmployee.ToDictionary(kv => kv.Value, kv => kv.Key);
            var mentorIds = employeeByMentor.Keys.ToList();
            var monthStart = d.First.ToDateTime(TimeOnly.MinValue);
            var toExclusive = d.Last.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var classes = await (
                from c in _db.LiveClasses.AsNoTracking()
                join b in _db.Batches on c.BatchId equals b.BatchId
                where b.OrganizationId == d.Org && mentorIds.Contains(c.MentorId) && c.ScheduledDate >= monthStart && c.ScheduledDate < toExclusive
                select new { c.LiveClassId, c.MentorId, c.ScheduledDate, c.StartTime, c.EndTime, c.Status }).ToListAsync(ct);
            var classIds = classes.Select(c => c.LiveClassId).ToList();
            var reports = await _db.ClassCompletionReports.AsNoTracking().Where(r => classIds.Contains(r.LiveClassId))
                .Select(r => new { r.LiveClassId, r.Status }).ToListAsync(ct);
            var reportBy = reports.GroupBy(r => r.LiveClassId).ToDictionary(g => g.Key, g => g.First().Status);
            var sessions = (await _db.ClassSessions.AsNoTracking().Where(s => classIds.Contains(s.LiveClassId)).ToListAsync(ct))
                .GroupBy(s => s.LiveClassId).ToDictionary(g => g.Key, g => g.OrderByDescending(s => s.ClassSessionId).First());
            var pendingCorrections = (await _db.ClassSessionCorrections.AsNoTracking()
                    .Where(c => c.OrganizationId == d.Org && c.Status == ReviewStatus.Pending && classIds.Contains(c.LiveClassId))
                    .Select(c => c.LiveClassId).ToListAsync(ct)).ToHashSet();

            foreach (var mentorId in mentorIds)
                d.TeachingMonth[employeeByMentor[mentorId]] = new MonthTeachingDto { MentorId = mentorId };
            var over = new Dictionary<int, int>();
            foreach (var c in classes)
            {
                var employeeId = employeeByMentor[c.MentorId];
                var m = d.TeachingMonth[employeeId];
                sessions.TryGetValue(c.LiveClassId, out var session);
                var outcome = TeachingReviewService.Outcome(c.Status, reportBy.GetValueOrDefault(c.LiveClassId), session != null, c.ScheduledDate.Date + c.EndTime < now);
                if (outcome == ClassOutcome.Cancelled) { m.CancelledClasses++; continue; }

                var date = DateOnly.FromDateTime(c.ScheduledDate);
                if (!d.Teaching.TryGetValue((employeeId, date), out var t)) d.Teaching[(employeeId, date)] = t = new TeachDay();
                var minutes = Math.Max(0, (int)(c.EndTime - c.StartTime).TotalMinutes);
                var held = outcome is ClassOutcome.Completed or ClassOutcome.PartiallyCompleted;
                var verified = session?.Verification == SessionVerification.Verified;
                var rejected = session?.Verification == SessionVerification.Rejected;
                var pending = pendingCorrections.Contains(c.LiveClassId) || outcome == ClassOutcome.InProgress ||
                              (session != null && session.Status == ClassSessionStatus.Active) ||
                              (session != null && session.Status == ClassSessionStatus.Ended &&
                               session.Verification is SessionVerification.Pending or SessionVerification.Flagged);
                var credited = verified ? session!.CreditedMinutes : 0;

                t.Classes++; m.ScheduledClasses++;
                t.ScheduledMinutes += minutes; m.ScheduledMinutes += minutes;
                if (held) { t.Held++; m.HeldClasses++; }
                if (outcome == ClassOutcome.Missed) { t.Missed++; m.MissedClasses++; }
                if (verified) { t.Verified++; m.VerifiedClasses++; }
                if (rejected) { t.Rejected++; m.RejectedClasses++; }
                if (pending) { t.Pending++; m.PendingReviews++; }
                if (outcome == ClassOutcome.Scheduled) t.Open++;
                else over[employeeId] = over.GetValueOrDefault(employeeId) + 1;
                t.CreditedMinutes += credited; m.CreditedMinutes += credited;
            }
            foreach (var (employeeId, m) in d.TeachingMonth)
            {
                var done = over.GetValueOrDefault(employeeId);
                m.CompletionPercent = done == 0 ? null : Math.Round(100m * m.HeldClasses / done, 1);
            }
        }

        /// <summary>
        /// S4 option A for Teaching-only mentors: a day with a verified class is Present (1); a day whose classes were
        /// all missed, rejected or never verified is Absent (0); a day without classes is not counted (NoClass); a class
        /// awaiting review keeps the day pending (not stored, and it blocks the lock). Office-mode days only gain the
        /// teaching minutes for display; teaching never changes their status or payable days.
        /// </summary>
        private Evaluated MapTeachingOnly(MonthData d, Evaluated e)
        {
            var t = d.Teaching.GetValueOrDefault((e.Staff.EmployeeId, e.Day.Date));
            var credited = t?.CreditedMinutes ?? 0;
            if (e.Skip != SkipTeachingOnly) return e with { Result = e.Result with { TeachingMinutes = credited } };
            if (e.Result.Status == DailyStatus.Leave)
                return e with { Skip = null, Result = e.Result with { TeachingMinutes = credited } };

            DayResult Set(string status, decimal pay, bool final) => e.Result with { Status = status, PayableFraction = pay, IsFinal = final, TeachingMinutes = credited };
            if (t is { Verified: > 0 })
                return e with { Skip = null, Result = Set(DailyStatus.Present, 1m, true), Note = "Teaching-only: verified class" };
            if (!e.Closed || t is { Pending: > 0 } || t is { Open: > 0 })
                return e with { Skip = SkipTeachingOnly, Result = Set(DailyStatus.Pending, 0m, false), Note = "Teaching-only: class not over or awaiting review" };
            if (t is { Classes: > 0 })
            {
                var noDate = !e.Staff.HasJoiningDate && (d.Policy.DailyProcessingFrom == null || e.Day.Date < d.Policy.DailyProcessingFrom.Value);
                return e with
                {
                    Skip = noDate ? SkipNoJoiningDate : null,
                    Result = Set(DailyStatus.Absent, 0m, true),
                    Note = noDate ? "No joining date: not marked absent before automatic processing started" : "Teaching-only: scheduled class missed, rejected or not verified",
                };
            }
            return e with { Skip = null, Result = Set(DailyStatus.NoClass, 0m, true), Note = "Teaching-only: no class on this day" };
        }

        // ------------------------------------------------------------------ building a statement

        private static string DayKey(MonthDayDto x) =>
            $"{x.Date}|{x.Status}|{x.PayableFraction:0.00}|{x.WorkedMinutes}|{x.LateMinutes}|{x.EarlyMinutes}|{x.Origin}|{x.Teaching?.CreditedMinutes ?? 0}|{x.Teaching?.Classes ?? 0}";

        public static string HashDays(IEnumerable<MonthDayDto> days) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", days.Select(DayKey))))).ToLowerInvariant();

        private static MonthPolicyDto PolicyDto(AttendancePolicy p) => new()
        {
            LatesPerHalfDay = p.LatesPerHalfDay, SandwichRule = p.SandwichRule, HolidayPaid = p.HolidayPaid, WeeklyOffPaid = p.WeeklyOffPaid,
            IncompleteIsPayable = p.IncompleteIsPayable, MissedCheckoutGraceMinutes = p.MissedCheckoutGraceMinutes,
        };

        private static string Hours(int minutes) => $"{minutes / 60}h {minutes % 60:D2}m";
        private static string Pay(decimal v) => v.ToString("0.##");

        public static string ExplainDay(MonthDayDto x, MonthPolicyDto policy)
        {
            var pay = Pay(x.PayableFraction);
            var why = x.Status switch
            {
                DailyStatus.Present => x.WorkedMinutes > 0 ? $"Present, worked {Hours(x.WorkedMinutes)}: full day → {pay}" : $"Present: full day → {pay}",
                DailyStatus.Late => $"Late by {x.LateMinutes} min, still a full day → {pay}" + (policy.LatesPerHalfDay is int n ? $" (counts toward the {n}-lates rule)" : ""),
                DailyStatus.HalfDay => $"Worked {Hours(x.WorkedMinutes)}, less than a full day → {pay}",
                DailyStatus.Absent => x.WorkedMinutes > 0 ? $"Worked {Hours(x.WorkedMinutes)}, below the half-day minimum → {pay}"
                    : x.Teaching is { Classes: > 0 } ? $"Scheduled class missed, rejected or not verified → {pay}" : $"No check-in on a working day → {pay}",
                DailyStatus.Incomplete => $"Checked in, never checked out → {pay}" + (policy.IncompleteIsPayable ? " (paid by policy)" : ""),
                DailyStatus.Leave => x.PayableFraction > 0 ? $"Approved leave, paid (provisional until Phase 3) → {pay}" : $"Approved leave, unpaid (provisional until Phase 3) → {pay}",
                DailyStatus.Holiday => $"Holiday{(x.HolidayName != null ? " " + x.HolidayName : "")}, {(x.PayableFraction > 0 ? "paid" : "unpaid")} by policy → {pay}",
                DailyStatus.WeeklyOff => $"Weekly off, {(x.PayableFraction > 0 ? "paid" : "unpaid")} by policy → {pay}",
                DailyStatus.NotEmployed => "Not employed on this date: not counted",
                DailyStatus.NoClass => "Teaching-only, no class on this day: not counted",
                DailyStatus.Pending => x.Origin == MonthDayOrigins.Upcoming ? "Upcoming day: not counted yet" : "Not decided yet: not counted",
                DailyStatus.NoRecord => "No joining date, so this day can't be decided: not counted until employment data is resolved",
                _ => $"{x.Status} → {pay}",
            };
            if (x.WorkedOnOffDay) why += "; worked on a day off (recorded only)";
            if (x.Origin == MonthDayOrigins.Override) why = $"Set by HR ({x.OverrideBy}): {x.OverrideReason}. " + why;
            if (x.Origin == MonthDayOrigins.Preview) why += " (preview, not saved yet)";
            if (x.Origin == MonthDayOrigins.NoRecord && x.Status != DailyStatus.NoRecord)
                why = $"{(x.Status == DailyStatus.Holiday ? "Holiday" : "Weekly off")} with no joining date: not paid until employment data is resolved";
            return why;
        }

        private MonthStatementDto BuildLive(MonthData d, Staff s, Dictionary<int, string> shiftNames, out List<MonthDriftDto> underlying)
        {
            underlying = new List<MonthDriftDto>();
            var policy = PolicyDto(d.Policy);
            var days = new List<MonthDayDto>();
            var results = new List<MonthDay>();
            foreach (var e in d.Days.GetValueOrDefault(s.EmployeeId) ?? new List<Evaluated>())
            {
                var date = e.Day.Date;
                var t = d.Teaching.GetValueOrDefault((s.EmployeeId, date));
                var x = new MonthDayDto
                {
                    Date = date.ToString("yyyy-MM-dd"),
                    Weekday = date.DayOfWeek.ToString()[..3],
                    HolidayName = e.Day.Holiday,
                    ShiftName = e.Shift?.Name,
                    CheckIn = Clock(e.Raw?.CheckIn),
                    CheckOut = Clock(e.Raw?.CheckOut),
                    Note = e.Note,
                    Teaching = t?.ToDto(),
                };
                DayResult r;
                if (d.Stored.TryGetValue((s.EmployeeId, date), out var st) && (st.IsFinal || st.Source == AttendanceSummarySources.HrOverride))
                {
                    r = new DayResult(st.Status, st.ScheduledMinutes, st.WorkedMinutes, t?.CreditedMinutes ?? 0, st.IsLate, st.LateMinutes,
                        st.IsEarlyLeave, st.EarlyMinutes, st.WorkedOnOffDay, st.PayableFraction, true, st.RuleVersion);
                    x.Origin = st.Source == AttendanceSummarySources.HrOverride ? MonthDayOrigins.Override : MonthDayOrigins.Final;
                    if (st.ShiftId is int sid && shiftNames.TryGetValue(sid, out var sn)) x.ShiftName = sn;
                    x.OverrideBy = st.OverrideBy;
                    x.OverrideReason = st.OverrideReason;
                    x.OverrideAtUtc = st.OverrideAtUtc;
                    if (x.Origin == MonthDayOrigins.Override) x.Note = null;
                    // The underlying data now gives a different result than the saved rule result.
                    if (st.Source == AttendanceSummarySources.Rule && e.Skip == null &&
                        (e.Result.Status != st.Status || e.Result.PayableFraction != st.PayableFraction))
                        underlying.Add(new MonthDriftDto
                        {
                            Date = x.Date, What = "Underlying attendance, leave, calendar, teaching or employment data changed",
                            Locked = $"{st.Status} ({Pay(st.PayableFraction)})", Now = $"{e.Result.Status} ({Pay(e.Result.PayableFraction)})",
                        });
                }
                else if (e.Skip == SkipNoJoiningDate ||
                         // No joining date: a paid weekly off or holiday with no punch can't be decided either (the
                         // employment window is unknown). Days with punches or approved leave still show what happened.
                         (!s.HasJoiningDate && e.Closed && e.Raw == null && e.Result.Status is DailyStatus.WeeklyOff or DailyStatus.Holiday))
                {
                    // Working days become "no record"; weekly offs and holidays keep their status (so scheduled days stay
                    // right) but are unpaid and undecided.
                    r = e.Skip == SkipNoJoiningDate
                        ? e.Result with { Status = DailyStatus.NoRecord, PayableFraction = 0m, IsFinal = false }
                        : e.Result with { PayableFraction = 0m, IsFinal = false };
                    x.Origin = MonthDayOrigins.NoRecord;
                }
                else
                {
                    r = e.Result;
                    x.Origin = e.Closed ? MonthDayOrigins.Preview : date == d.Today ? MonthDayOrigins.Live : MonthDayOrigins.Upcoming;
                }
                x.Status = r.Status;
                x.PayableFraction = r.PayableFraction;
                x.ScheduledMinutes = r.ScheduledMinutes;
                x.WorkedMinutes = r.WorkedMinutes;
                x.IsLate = r.IsLate;
                x.LateMinutes = r.LateMinutes;
                x.IsEarlyLeave = r.IsEarlyLeave;
                x.EarlyMinutes = r.EarlyMinutes;
                x.WorkedOnOffDay = r.WorkedOnOffDay;
                x.LeaveIsPaid = r.Status == DailyStatus.Leave ? r.PayableFraction > 0 : null;
                x.Explanation = ExplainDay(x, policy);
                days.Add(x);
                results.Add(new MonthDay(date, r));
            }

            var calc = MonthlyAttendanceCalculator.Calculate(results, new MonthPolicy(d.Policy.LatesPerHalfDay, d.Policy.SandwichRule), monthLocked: false);
            var teaching = d.TeachingMonth.GetValueOrDefault(s.EmployeeId);
            var employed = days.Any(x => x.Status != DailyStatus.NotEmployed);
            var figures = new MonthFiguresDto
            {
                ScheduledDays = calc.ScheduledDays, PresentDays = calc.PresentDays, LateDays = calc.LateDays, HalfDays = calc.HalfDays,
                AbsentDays = calc.AbsentDays, IncompleteDays = calc.IncompleteDays, PaidLeaveDays = calc.PaidLeaveDays, UnpaidLeaveDays = calc.UnpaidLeaveDays,
                HolidayDays = calc.HolidayDays, WeeklyOffDays = calc.WeeklyOffDays, NotEmployedDays = calc.NotEmployedDays, NoClassDays = calc.NoClassDays,
                PendingDays = calc.PendingDays, NoRecordDays = calc.NoRecordDays,
                PreviewDays = days.Count(x => x.Origin == MonthDayOrigins.Preview),
                WorkedOnOffDays = calc.WorkedOnOffDays, EarlyLeaveDays = calc.EarlyLeaveDays,
                OverrideDays = days.Count(x => x.Origin == MonthDayOrigins.Override),
                ScheduledMinutes = calc.ScheduledMinutes, WorkedMinutes = calc.WorkedMinutes, LateMinutes = calc.LateMinutes, EarlyMinutes = calc.EarlyMinutes,
                ScheduledClasses = teaching?.ScheduledClasses ?? 0, HeldClasses = teaching?.HeldClasses ?? 0, MissedClasses = teaching?.MissedClasses ?? 0,
                VerifiedClasses = teaching?.VerifiedClasses ?? 0, PendingReviews = teaching?.PendingReviews ?? 0,
                ScheduledTeachingMinutes = teaching?.ScheduledMinutes ?? 0, CreditedTeachingMinutes = teaching?.CreditedMinutes ?? 0,
                BasePayableDays = calc.BasePayableDays, LateDeductionDays = calc.LateDeductionDays,
                SandwichDeductionDays = calc.SandwichDeductionDays, PayableDays = calc.PayableDays,
            };
            var stmt = new MonthStatementDto
            {
                EmployeeId = s.EmployeeId, Name = s.Name, Role = s.Role, AttendanceMode = s.AttendanceMode, Year = d.Year, Month = d.Month,
                IsLocked = false, IsProvisional = true, RuleVersion = AttendanceRuleEngine.RuleVersion, Policy = policy,
                Figures = figures, Days = days, Teaching = teaching,
            };
            if (!s.HasJoiningDate && employed)
            {
                stmt.Issue = MonthIssueCodes.NoJoiningDate;
                stmt.IssueMessage = "No joining date: add it in the employee's profile. The month can't be locked until it is resolved.";
            }
            stmt.Explanation = Explain(stmt);
            return stmt;
        }

        private static List<string> Explain(MonthStatementDto s)
        {
            var f = s.Figures;
            var lines = new List<string>();
            var parts = s.Days.Where(x => x.PayableFraction > 0 && x.Status is not (DailyStatus.Pending or DailyStatus.NoRecord))
                .GroupBy(x => x.Status).OrderBy(g => g.Key)
                .Select(g => $"{g.Count()} {Label(g.Key)} day{(g.Count() == 1 ? "" : "s")} = {Pay(g.Sum(x => x.PayableFraction))}").ToList();
            lines.Add(parts.Count == 0 ? "Base payable days: 0 (no paid days)." : $"Base payable days {Pay(f.BasePayableDays)} = " + string.Join(" + ", parts) + ".");
            if (s.Policy.LatesPerHalfDay is int n && n > 0)
                lines.Add($"Late rule: {f.LateDays} late day{(f.LateDays == 1 ? "" : "s")} ÷ {n} → {f.LateDays / n} half day{(f.LateDays / n == 1 ? "" : "s")} deducted = −{Pay(f.LateDeductionDays)}.");
            else lines.Add("Late rule: off (no deduction for late days).");
            lines.Add(s.Policy.SandwichRule
                ? $"Sandwich rule: −{Pay(f.SandwichDeductionDays)} for paid holidays or weekly offs between two absences."
                : "Sandwich rule: off.");
            lines.Add($"Payable days = {Pay(f.BasePayableDays)} − {Pay(f.LateDeductionDays)} − {Pay(f.SandwichDeductionDays)} = {Pay(f.PayableDays)}.");
            if (f.PaidLeaveDays + f.UnpaidLeaveDays > 0)
                lines.Add("Paid and unpaid leave are provisional until leave management (Phase 3); they are not final payroll entitlements.");
            if (f.CreditedTeachingMinutes > 0 || f.ScheduledClasses > 0)
                lines.Add($"Teaching: {f.CreditedTeachingMinutes} verified credited minutes, shown separately and never added to office worked minutes or payable days.");
            if (!s.IsLocked)
            {
                var open = f.PreviewDays + f.PendingDays + f.NoRecordDays;
                lines.Add(open > 0
                    ? $"Provisional: {f.PreviewDays} preview, {f.PendingDays} pending and {f.NoRecordDays} undecided day(s) are not saved yet."
                    : "Provisional until the month is locked.");
            }
            return lines;
        }

        private static string Label(string status) => status switch
        {
            DailyStatus.HalfDay => "half",
            DailyStatus.WeeklyOff => "weekly off",
            _ => status.ToLowerInvariant(),
        };

        private static MonthStatementDto FromSnapshot(AttendanceMonthStatement snap)
        {
            var s = JsonSerializer.Deserialize<MonthStatementDto>(snap.StatementJson, Json) ?? new MonthStatementDto();
            s.IsLocked = true;
            s.IsProvisional = false;
            s.Version = snap.Version;
            s.LockedBy = snap.LockedBy;
            s.LockedAtUtc = snap.LockedAtUtc;
            s.ChangedAfterLock = new List<MonthDriftDto>();
            return s;
        }

        /// <summary>The statement as shown: the saved snapshot when locked (plus what changed since), otherwise live.</summary>
        private MonthStatementDto Statement(MonthData d, Staff s, Dictionary<int, string> shiftNames)
        {
            var live = BuildLive(d, s, shiftNames, out var underlying);
            if (d.Lock == null || !d.Snapshots.TryGetValue(s.EmployeeId, out var snap)) return live;
            var locked = FromSnapshot(snap);
            var now = live.Days.ToDictionary(x => x.Date);
            foreach (var x in locked.Days)
            {
                if (!now.TryGetValue(x.Date, out var n)) continue;
                if (DayKey(x) != DayKey(n))
                    locked.ChangedAfterLock.Add(new MonthDriftDto
                    {
                        Date = x.Date, What = "Saved day changed",
                        Locked = $"{x.Status} ({Pay(x.PayableFraction)})", Now = $"{n.Status} ({Pay(n.PayableFraction)})",
                    });
            }
            locked.ChangedAfterLock.AddRange(underlying);
            if (live.Issue != null && locked.Issue == null)
                locked.ChangedAfterLock.Add(new MonthDriftDto { What = "Employment data", Locked = "Resolved", Now = live.IssueMessage ?? live.Issue });
            return locked;
        }

        private async Task<Dictionary<int, string>> ShiftNamesAsync(int org, CancellationToken ct) =>
            await _db.Shifts.AsNoTracking().Where(s => s.OrganizationId == org).ToDictionaryAsync(s => s.ShiftId, s => s.Name, ct);

        // ------------------------------------------------------------------ lock preconditions

        private List<LockCheckDto> Checks(MonthData d, IReadOnlyDictionary<int, MonthStatementDto> live)
        {
            var allDays = d.Days.Values.SelectMany(x => x).ToList();
            var openDays = allDays.Count(e => !e.Closed);
            var ended = d.Today > d.Last && openDays == 0;
            var unresolved = live.Values.Count(s => s.Issue != null) + d.InactiveWithAttendance.Count;
            var missing = allDays.Count(e => !(d.Stored.TryGetValue((e.Staff.EmployeeId, e.Day.Date), out var st) &&
                                              (st.IsFinal || st.Source == AttendanceSummarySources.HrOverride)));
            var incomplete = d.Stored.Values.Count(s => s.Status == DailyStatus.Incomplete && s.Source == AttendanceSummarySources.Rule);
            var pendingTeaching = d.TeachingMonth.Values.Sum(t => t.PendingReviews);
            return new List<LockCheckDto>
            {
                new() { Code = LockCheckCodes.NotLocked, Ok = d.Lock == null, Message = d.Lock == null ? "The month is not locked." : "The month is already locked." },
                new()
                {
                    Code = LockCheckCodes.MonthEnded, Ok = ended, Count = openDays,
                    Message = ended ? "The month has ended and every shift cut-off has passed."
                        : d.Today <= d.Last ? "The month hasn't ended yet." : $"{openDays} day(s) haven't reached their shift cut-off yet.",
                },
                new()
                {
                    Code = LockCheckCodes.EmploymentResolved, Ok = unresolved == 0, Count = unresolved,
                    Message = unresolved == 0 ? "Every staff member's employment data is complete."
                        : $"{unresolved} staff member(s) have unresolved employment data (missing joining date, or inactive without an exit date).",
                },
                new()
                {
                    Code = LockCheckCodes.AllDaysSaved, Ok = missing == 0, Count = missing,
                    Message = missing == 0 ? "Every day of every tracked staff member is saved." : $"{missing} staff day(s) aren't saved yet. Finalize the month first.",
                },
                new()
                {
                    Code = LockCheckCodes.NoIncomplete, Ok = incomplete == 0, Count = incomplete,
                    Message = incomplete == 0 ? "No incomplete days." : $"{incomplete} incomplete day(s) (checked in, never checked out) need HR to resolve them.",
                },
                new()
                {
                    Code = LockCheckCodes.NoPendingTeaching, Ok = pendingTeaching == 0, Count = pendingTeaching,
                    Message = pendingTeaching == 0 ? "No teaching reviews are pending." : $"{pendingTeaching} class(es) are running or awaiting review or correction.",
                },
            };
        }

        // ------------------------------------------------------------------ reading

        private static bool IsHrRole(string role) =>
            role.Trim().Replace(" ", "").ToUpperInvariant() is "HR" or "HRRECRUITER" or "HREXECUTIVE";

        private MonthRowDto Row(MonthData d, Staff s, MonthStatementDto stmt) => new()
        {
            EmployeeId = s.EmployeeId, Name = s.Name, Role = s.Role, AttendanceMode = s.AttendanceMode,
            Shifts = stmt.Days.Where(x => x.ShiftName != null).Select(x => x.ShiftName!).Distinct().OrderBy(x => x).ToList(),
            IsMentor = d.MentorByEmployee.ContainsKey(s.EmployeeId) || string.Equals(s.Role, "Mentor", StringComparison.OrdinalIgnoreCase),
            IsProvisional = stmt.IsProvisional, Issue = stmt.Issue, IssueMessage = stmt.IssueMessage,
            ChangedAfterLock = stmt.ChangedAfterLock.Count > 0, Figures = stmt.Figures,
        };

        private async Task<(MonthData Data, MonthOverviewDto Overview, Dictionary<int, MonthStatementDto> Statements)> OverviewAsync(
            OrganizationActor actor, int year, int month, MonthFilter filter, CancellationToken ct)
        {
            var d = await LoadMonthAsync(actor.OrganizationId, year, month, null, ct);
            var names = await ShiftNamesAsync(actor.OrganizationId, ct);
            var live = new Dictionary<int, MonthStatementDto>();
            var shown = new Dictionary<int, MonthStatementDto>();
            var rows = new List<MonthRowDto>();
            foreach (var s in d.Staff)
            {
                var stmt = Statement(d, s, names);
                live[s.EmployeeId] = stmt.IsLocked ? BuildLive(d, s, names, out _) : stmt;
                if (!stmt.IsLocked && stmt.Issue == null && stmt.Days.All(x => x.Status == DailyStatus.NotEmployed)) continue;
                shown[s.EmployeeId] = stmt;
                rows.Add(Row(d, s, stmt));
            }
            rows.AddRange(d.InactiveWithAttendance.Select(i => new MonthRowDto
            {
                EmployeeId = i.EmployeeId, Name = i.Name, Role = i.Role, IsProvisional = true,
                Issue = MonthIssueCodes.InactiveWithoutExitDate,
                IssueMessage = "Not active but has no exit date, and has attendance this month. Add the exit date or correct the status.",
            }));

            IEnumerable<MonthRowDto> filtered = rows;
            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var q = filter.Search.Trim();
                filtered = filtered.Where(r => r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || r.Role.Contains(q, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(filter.Role))
            {
                var role = filter.Role.Trim();
                filtered = role.Equals("HR", StringComparison.OrdinalIgnoreCase) ? filtered.Where(r => IsHrRole(r.Role))
                    : role.Equals("Mentor", StringComparison.OrdinalIgnoreCase) ? filtered.Where(r => r.IsMentor)
                    : filtered.Where(r => string.Equals(r.Role, role, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(filter.Shift))
                filtered = filtered.Where(r => r.Shifts.Contains(filter.Shift.Trim(), StringComparer.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(filter.Status))
            {
                filtered = filter.Status.Trim().ToLowerInvariant() switch
                {
                    "unresolved" => filtered.Where(r => r.Issue != null),
                    "provisional" => filtered.Where(r => r.IsProvisional),
                    "locked" => filtered.Where(r => !r.IsProvisional),
                    "incomplete" => filtered.Where(r => r.Figures.IncompleteDays > 0),
                    "absent" => filtered.Where(r => r.Figures.AbsentDays > 0),
                    "pending" => filtered.Where(r => r.Figures.PendingDays + r.Figures.PreviewDays + r.Figures.NoRecordDays > 0 || r.Figures.PendingReviews > 0),
                    _ => throw StaffAttendanceException.Invalid("INVALID_STATUS", "Choose Unresolved, Provisional, Locked, Incomplete, Absent or Pending."),
                };
            }
            var list = filtered.ToList();
            var checks = Checks(d, live);
            var isAdmin = actor.IsOrganizationAdmin;
            var state = d.Lock != null ? MonthStates.Locked : checks.First(c => c.Code == LockCheckCodes.MonthEnded).Ok ? MonthStates.Closed : MonthStates.Open;
            var overview = new MonthOverviewDto
            {
                Year = year, Month = month, State = state, ProcessingFrom = d.Policy.DailyProcessingFrom?.ToString("yyyy-MM-dd"),
                Version = d.Snapshots.Values.Select(s => (int?)s.Version).Max(), LockedBy = d.Lock?.LockedBy, LockedAtUtc = d.Lock?.LockedAtUtc,
                CanFinalize = state == MonthStates.Closed,
                CanRecompute = state == MonthStates.Closed && isAdmin,
                CanLock = isAdmin && checks.All(c => c.Ok),
                CanUnlock = isAdmin && d.Lock != null,
                Checks = checks,
                Total = rows.Count,
                Rows = list,
                Totals = Sum(list.Select(r => r.Figures)),
                ShiftNames = rows.SelectMany(r => r.Shifts).Distinct().OrderBy(x => x).ToList(),
            };
            return (d, overview, shown);
        }

        private static MonthFiguresDto Sum(IEnumerable<MonthFiguresDto> all)
        {
            var t = new MonthFiguresDto();
            foreach (var f in all)
            {
                foreach (var p in typeof(MonthFiguresDto).GetProperties())
                {
                    if (p.PropertyType == typeof(int)) p.SetValue(t, (int)p.GetValue(t)! + (int)p.GetValue(f)!);
                    else if (p.PropertyType == typeof(decimal)) p.SetValue(t, (decimal)p.GetValue(t)! + (decimal)p.GetValue(f)!);
                }
            }
            return t;
        }

        public async Task<MonthOverviewDto> GetMonthAsync(OrganizationActor actor, int year, int month, MonthFilter filter, CancellationToken ct = default)
        {
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            return (await OverviewAsync(actor, year, month, filter, ct)).Overview;
        }

        public async Task<MonthStatementDto> GetStatementAsync(OrganizationActor actor, int employeeId, int year, int month, CancellationToken ct = default)
        {
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            return await StatementForAsync(actor.OrganizationId, employeeId, year, month, withDrift: true, ct);
        }

        public Task<MonthStatementDto> GetMyStatementAsync(int organizationId, int employeeId, int year, int month, CancellationToken ct = default) =>
            StatementForAsync(organizationId, employeeId, year, month, withDrift: false, ct);

        private async Task<MonthStatementDto> StatementForAsync(int org, int employeeId, int year, int month, bool withDrift, CancellationToken ct)
        {
            var d = await LoadMonthAsync(org, year, month, new[] { employeeId }, ct);
            var s = d.Staff.FirstOrDefault() ?? throw StaffAttendanceException.NotFound("The staff member's attendance");
            var stmt = Statement(d, s, await ShiftNamesAsync(org, ct));
            if (!withDrift) stmt.ChangedAfterLock = new List<MonthDriftDto>();
            return stmt;
        }

        public async Task<List<MonthEventDto>> GetHistoryAsync(OrganizationActor actor, int year, int month, CancellationToken ct = default)
        {
            MonthRange(year, month);
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            return await _db.AttendanceMonthEvents.AsNoTracking()
                .Where(e => e.OrganizationId == actor.OrganizationId && e.Year == year && e.Month == month)
                .OrderByDescending(e => e.AtUtc).ThenByDescending(e => e.AttendanceMonthEventId)
                .Select(e => new MonthEventDto
                {
                    Id = e.AttendanceMonthEventId, Event = e.Event, Actor = e.ActorName, Role = e.ActorRole, AtUtc = e.AtUtc,
                    Reason = e.Reason, Details = e.DetailsJson, SnapshotVersion = e.SnapshotVersion,
                }).ToListAsync(ct);
        }

        // ------------------------------------------------------------------ export

        /// <summary>Stops a spreadsheet from running a cell as a formula (=, +, -, @, tab, carriage return).</summary>
        public static string CsvCell(string? value)
        {
            var v = value ?? string.Empty;
            if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
            return v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        }

        public async Task<byte[]> ExportAsync(OrganizationActor actor, int year, int month, MonthFilter filter, CancellationToken ct = default)
        {
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            var (_, o, _) = await OverviewAsync(actor, year, month, filter, ct);
            var sb = new StringBuilder();
            sb.AppendLine("Month,Employee ID,Name,Role,Mode,State,Issue,Scheduled days,Present,Late,Half days,Absent,Incomplete,Paid leave (provisional),Unpaid leave (provisional),Holidays,Weekly offs,Not employed,No-class days,Pending,Preview,Undecided,Overrides,Worked minutes,Late minutes,Early minutes,Scheduled classes,Held classes,Missed classes,Verified classes,Pending reviews,Credited teaching minutes,Base payable days,Late deduction,Sandwich deduction,Payable days");
            foreach (var r in o.Rows)
            {
                var f = r.Figures;
                var cells = new object?[]
                {
                    $"{year:D4}-{month:D2}", r.EmployeeId, r.Name, r.Role, r.AttendanceMode, r.IsProvisional ? "Provisional" : "Locked", r.Issue,
                    f.ScheduledDays, f.PresentDays, f.LateDays, f.HalfDays, f.AbsentDays, f.IncompleteDays, f.PaidLeaveDays, f.UnpaidLeaveDays,
                    f.HolidayDays, f.WeeklyOffDays, f.NotEmployedDays, f.NoClassDays, f.PendingDays, f.PreviewDays, f.NoRecordDays, f.OverrideDays,
                    f.WorkedMinutes, f.LateMinutes, f.EarlyMinutes, f.ScheduledClasses, f.HeldClasses, f.MissedClasses, f.VerifiedClasses,
                    f.PendingReviews, f.CreditedTeachingMinutes, f.BasePayableDays, f.LateDeductionDays, f.SandwichDeductionDays, f.PayableDays,
                };
                sb.AppendLine(string.Join(",", cells.Select(c => CsvCell(c switch
                {
                    null => "",
                    decimal m => m.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                    _ => Convert.ToString(c, System.Globalization.CultureInfo.InvariantCulture),
                }))));
            }
            await AddEventAsync(actor, year, month, AttendanceMonthEventTypes.Export, null, new { rows = o.Rows.Count, filter }, null, ct);
            await _db.SaveChangesAsync(ct);
            return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        }

        // ------------------------------------------------------------------ audit

        private async Task AddEventAsync(OrganizationActor actor, int year, int month, string type, string? reason, object? details, int? version, CancellationToken ct)
        {
            var role = actor.IsOrganizationAdmin ? "OrganizationAdmin"
                : actor.UserId is int uid ? (await _db.Users.AsNoTracking().Where(u => u.UserId == uid).Select(u => (UserRole?)u.Role).FirstOrDefaultAsync(ct))?.ToString() ?? "Unknown"
                : "Unknown";
            _db.AttendanceMonthEvents.Add(new AttendanceMonthEvent
            {
                OrganizationId = actor.OrganizationId, Year = year, Month = month, Event = type, ActorUserId = actor.UserId,
                ActorRole = role, ActorName = Trim(actor.Actor, 100), AtUtc = DateTime.UtcNow, Reason = reason,
                DetailsJson = details == null ? null : JsonSerializer.Serialize(details, Json), SnapshotVersion = version,
            });
        }

        private static string Trim(string? v, int max) => string.IsNullOrEmpty(v) ? "Unknown" : v.Length <= max ? v : v[..max];

        // ------------------------------------------------------------------ finalize, lock, unlock

        private static IEnumerable<DateOnly> MonthsIn(DateOnly from, DateOnly to)
        {
            for (var m = new DateOnly(from.Year, from.Month, 1); m <= to; m = m.AddMonths(1)) yield return m;
        }

        public async Task<FinalizeMonthResultDto> FinalizeMonthAsync(OrganizationActor actor, int year, int month, FinalizeMonthDto dto, CancellationToken ct = default)
        {
            var (first, _) = MonthRange(year, month);
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            if (dto.Recompute && !actor.IsOrganizationAdmin)
                throw StaffAttendanceException.Forbidden("Only the institute admin can recompute days that are already saved.");
            var only = dto.EmployeeIds is { Count: > 0 } ? dto.EmployeeIds.Distinct().ToList() : null;

            await using var gate = await _gate.EnterAsync(actor.OrganizationId, new[] { first }, ct);
            var d = await LoadMonthAsync(actor.OrganizationId, year, month, only, ct);
            if (only != null && d.Staff.Count != only.Count)
                throw StaffAttendanceException.Invalid("INVALID_EMPLOYEES", "Some of the chosen staff are not tracked staff of this institute.");
            if (d.Lock != null) throw StaffAttendanceException.Conflict("MONTH_LOCKED", LockedMessage);
            var all = d.Days.Values.SelectMany(x => x).ToList();
            if (d.Today <= d.Last || all.Any(e => !e.Closed))
                throw StaffAttendanceException.Conflict("MONTH_NOT_ENDED", "A month can be finalized only after it has ended and every shift cut-off has passed.");

            // Staff without a joining date: their employment window is unknown, so the month saves none of their days
            // (not even weekly offs). They stay unresolved, which blocks the lock, until HR records the joining date.
            var store = all.Where(e => e.Staff.HasJoiningDate || e.Skip != null).ToList();
            var unresolvedDays = all.Count - store.Count;
            var r = await StoreAsync(actor.OrganizationId, store, d.First, d.Last, replaceFinal: dto.Recompute, ct, logAs: actor);
            r.SkippedNoJoiningDate += unresolvedDays;
            var result = new FinalizeMonthResultDto
            {
                Year = year, Month = month, Staff = d.Staff.Count, Written = r.Written, Unchanged = r.Unchanged, SkippedOverride = r.SkippedOverride,
                SkippedLockedMonth = r.SkippedLockedMonth, SkippedNotClosed = r.SkippedNotClosed, SkippedNoJoiningDate = r.SkippedNoJoiningDate,
                SkippedTeachingOnly = r.SkippedTeachingOnly,
            };
            await AddEventAsync(actor, year, month, AttendanceMonthEventTypes.Finalize, null,
                new { recompute = dto.Recompute, employeeIds = only, result.Staff, result.Written, result.Unchanged, result.SkippedOverride, result.SkippedNoJoiningDate, result.SkippedTeachingOnly },
                null, ct);
            await _db.SaveChangesAsync(ct);
            return result;
        }

        public async Task<MonthOverviewDto> LockMonthAsync(OrganizationActor actor, int year, int month, CancellationToken ct = default)
        {
            var (first, _) = MonthRange(year, month);
            if (!actor.IsOrganizationAdmin) throw StaffAttendanceException.Forbidden("Only the institute admin can lock a month.");
            await EnsureStaffAttendanceAccessAsync(actor, ct);

            await using (await _gate.EnterAsync(actor.OrganizationId, new[] { first }, ct))
            {
                var d = await LoadMonthAsync(actor.OrganizationId, year, month, null, ct);
                var names = await ShiftNamesAsync(actor.OrganizationId, ct);
                var live = d.Staff.ToDictionary(s => s.EmployeeId, s => BuildLive(d, s, names, out _));
                var checks = Checks(d, live);
                if (checks.Any(c => !c.Ok))
                    throw StaffAttendanceException.Conflict("LOCK_PRECONDITIONS", "The month can't be locked yet: " +
                        string.Join(" ", checks.Where(c => !c.Ok).Select(c => c.Message)), checks);

                var version = (await _db.AttendanceMonthStatements.Where(s => s.OrganizationId == actor.OrganizationId && s.Year == year && s.Month == month)
                    .Select(s => (int?)s.Version).MaxAsync(ct) ?? 0) + 1;
                var at = DateTime.UtcNow;
                var by = Trim(actor.Actor, 100);
                var count = 0;
                foreach (var s in d.Staff)
                {
                    var stmt = live[s.EmployeeId];
                    if (stmt.Days.All(x => x.Status == DailyStatus.NotEmployed)) continue;
                    stmt.IsLocked = true;
                    stmt.IsProvisional = false;
                    stmt.Version = version;
                    stmt.LockedBy = by;
                    stmt.LockedAtUtc = at;
                    stmt.Explanation = Explain(stmt);
                    var f = stmt.Figures;
                    _db.AttendanceMonthStatements.Add(new AttendanceMonthStatement
                    {
                        OrganizationId = actor.OrganizationId, EmployeeId = s.EmployeeId, Year = year, Month = month, Version = version, ActiveKey = true,
                        AttendanceMode = s.AttendanceMode,
                        ScheduledDays = f.ScheduledDays, PresentDays = f.PresentDays, LateDays = f.LateDays, HalfDays = f.HalfDays, AbsentDays = f.AbsentDays,
                        IncompleteDays = f.IncompleteDays, PaidLeaveDays = f.PaidLeaveDays, UnpaidLeaveDays = f.UnpaidLeaveDays, HolidayDays = f.HolidayDays,
                        WeeklyOffDays = f.WeeklyOffDays, NotEmployedDays = f.NotEmployedDays, NoClassDays = f.NoClassDays, WorkedOnOffDays = f.WorkedOnOffDays,
                        EarlyLeaveDays = f.EarlyLeaveDays, OverrideDays = f.OverrideDays, ScheduledMinutes = f.ScheduledMinutes, WorkedMinutes = f.WorkedMinutes,
                        LateMinutes = f.LateMinutes, EarlyMinutes = f.EarlyMinutes, ScheduledClasses = f.ScheduledClasses, HeldClasses = f.HeldClasses,
                        MissedClasses = f.MissedClasses, VerifiedClasses = f.VerifiedClasses, ScheduledTeachingMinutes = f.ScheduledTeachingMinutes,
                        CreditedTeachingMinutes = f.CreditedTeachingMinutes, BasePayableDays = f.BasePayableDays, LateDeductionDays = f.LateDeductionDays,
                        SandwichDeductionDays = f.SandwichDeductionDays, PayableDays = f.PayableDays, RuleVersion = stmt.RuleVersion,
                        PolicyJson = JsonSerializer.Serialize(stmt.Policy, Json),
                        StatementJson = JsonSerializer.Serialize(stmt, Json),
                        DayHash = HashDays(stmt.Days),
                        LockedBy = by, LockedAtUtc = at,
                    });
                    count++;
                }
                _db.AttendanceMonthLocks.Add(new AttendanceMonthLock { OrganizationId = actor.OrganizationId, Year = year, Month = month, LockedBy = by, LockedAtUtc = at });
                await AddEventAsync(actor, year, month, AttendanceMonthEventTypes.Lock, null,
                    new { statements = count, payableDays = live.Values.Sum(s => s.Figures.PayableDays) }, version, ct);
                try
                {
                    await _db.SaveChangesAsync(ct);
                }
                catch (DbUpdateException)
                {
                    throw StaffAttendanceException.Conflict("ALREADY_LOCKED", "The month was locked by someone else just now.");
                }
            }
            return await GetMonthAsync(actor, year, month, new MonthFilter(), ct);
        }

        public async Task<MonthOverviewDto> UnlockMonthAsync(OrganizationActor actor, int year, int month, UnlockMonthDto dto, CancellationToken ct = default)
        {
            var (first, _) = MonthRange(year, month);
            if (!actor.IsOrganizationAdmin) throw StaffAttendanceException.Forbidden("Only the institute admin can unlock a month.");
            await EnsureStaffAttendanceAccessAsync(actor, ct);
            var reason = dto.Reason?.Trim() ?? string.Empty;
            if (reason.Length < 3) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Enter a reason (at least 3 characters).", new Dictionary<string, string> { ["reason"] = "Enter a reason (at least 3 characters)." });
            if (reason.Length > 500) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Keep the reason under 500 characters.", new Dictionary<string, string> { ["reason"] = "Keep the reason under 500 characters." });

            await using (await _gate.EnterAsync(actor.OrganizationId, new[] { first }, ct))
            {
                var lockRow = await _db.AttendanceMonthLocks.FirstOrDefaultAsync(l => l.OrganizationId == actor.OrganizationId && l.Year == year && l.Month == month, ct)
                    ?? throw StaffAttendanceException.Conflict("NOT_LOCKED", "This month isn't locked.");
                var active = await _db.AttendanceMonthStatements
                    .Where(s => s.OrganizationId == actor.OrganizationId && s.Year == year && s.Month == month && s.ActiveKey == true).ToListAsync(ct);
                var at = DateTime.UtcNow;
                var by = Trim(actor.Actor, 100);
                foreach (var s in active)
                {
                    s.ActiveKey = null;
                    s.SupersededAtUtc = at;
                    s.SupersededBy = by;
                }
                _db.AttendanceMonthLocks.Remove(lockRow);
                await AddEventAsync(actor, year, month, AttendanceMonthEventTypes.Unlock, reason,
                    new { supersededStatements = active.Count, lockedBy = lockRow.LockedBy, lockedAtUtc = lockRow.LockedAtUtc },
                    active.Select(s => (int?)s.Version).Max(), ct);
                await _db.SaveChangesAsync(ct);
            }
            return await GetMonthAsync(actor, year, month, new MonthFilter(), ct);
        }
    }
}
