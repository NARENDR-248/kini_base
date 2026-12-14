using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models.StaffAttendance;

namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>What one staff member's day looks like before any punch: employment, holiday, weekly off and shift.</summary>
    public sealed record WorkDay(
        DateOnly Date,
        bool Employed,
        string? Holiday,
        bool IsWeeklyOff,
        Shift? Shift,
        bool ShiftIsDefault,
        WeeklyOffPolicy? WeeklyOff,
        bool WeeklyOffIsDefault)
    {
        /// <summary>A working day the rules engine expects attendance for (D3: public holidays and weekly offs are not).</summary>
        public bool IsScheduled => Employed && Holiday == null && !IsWeeklyOff;
    }

    public interface IWorkCalendarService
    {
        /// <summary>
        /// Resolves each day from <paramref name="from"/> to <paramref name="to"/> (at most 62 days) for the given employees of
        /// one institute. Shift: the assignment covering the day, else the institute's default shift. Weekly off: the
        /// employee's override covering the day, else the default policy. Holidays: active public holidays for the whole
        /// institute or the employee's department. Optional and restricted holidays are working days in Phase 1 (taking one
        /// needs leave, Phase 3).
        /// </summary>
        Task<IReadOnlyDictionary<int, IReadOnlyList<WorkDay>>> ResolveAsync(int organizationId, IReadOnlyCollection<int> employeeIds,
            DateOnly from, DateOnly to, CancellationToken ct = default);
    }

    public class WorkCalendarService : IWorkCalendarService
    {
        public const int MaxDays = 62;
        private readonly ApplicationDbContext _db;

        public WorkCalendarService(ApplicationDbContext db) => _db = db;

        public static ShiftRule ToRule(Shift s) => new(s.ShiftId, s.StartTime, s.EndTime, s.BreakMinutes, s.GraceMinutes,
            s.EarlyLeaveMinutes, s.HalfDayMinMinutes, s.FullDayMinMinutes, s.CrossesMidnight);

        public async Task<IReadOnlyDictionary<int, IReadOnlyList<WorkDay>>> ResolveAsync(int organizationId, IReadOnlyCollection<int> employeeIds,
            DateOnly from, DateOnly to, CancellationToken ct = default)
        {
            if (to < from || to.DayNumber - from.DayNumber + 1 > MaxDays)
                throw StaffAttendanceException.Invalid("INVALID_RANGE", $"Choose a range of 1 to {MaxDays} days.");

            var ids = employeeIds.Distinct().ToList();
            var employees = await _db.Employees.AsNoTracking()
                .Where(e => e.OrganizationId == organizationId && !e.IsDeleted && ids.Contains(e.EmployeeId))
                .Select(e => new { e.EmployeeId, e.ExitDate })
                .ToListAsync(ct);
            var profiles = await _db.EmployeeProfiles.AsNoTracking()
                .Where(p => p.OrganizationId == organizationId && !p.IsDeleted && ids.Contains(p.EmployeeId))
                .Select(p => new { p.EmployeeId, p.DepartmentId, p.JoiningDate })
                .ToListAsync(ct);

            var shifts = await _db.Shifts.AsNoTracking().Where(s => s.OrganizationId == organizationId).ToListAsync(ct);
            var defaultShift = shifts.FirstOrDefault(s => s.IsDefault && s.IsActive);
            var assignments = await _db.ShiftAssignments.AsNoTracking()
                .Where(a => a.OrganizationId == organizationId && ids.Contains(a.EmployeeId) &&
                            a.EffectiveFrom <= to && (a.EffectiveTo == null || a.EffectiveTo >= from))
                .ToListAsync(ct);

            var policies = await _db.WeeklyOffPolicies.AsNoTracking().Where(p => p.OrganizationId == organizationId).ToListAsync(ct);
            var defaultPolicy = policies.FirstOrDefault(p => p.IsDefault && p.IsActive);
            var overrides = await _db.EmployeeWeeklyOffs.AsNoTracking()
                .Where(o => o.OrganizationId == organizationId && ids.Contains(o.EmployeeId) &&
                            o.EffectiveFrom <= to && (o.EffectiveTo == null || o.EffectiveTo >= from))
                .ToListAsync(ct);

            var holidays = await _db.Holidays.AsNoTracking()
                .Where(h => h.OrganizationId == organizationId && h.IsActive && h.Type == HolidayTypes.Public && h.Date >= from && h.Date <= to)
                .ToListAsync(ct);

            var result = new Dictionary<int, IReadOnlyList<WorkDay>>();
            foreach (var e in employees)
            {
                var profile = profiles.FirstOrDefault(p => p.EmployeeId == e.EmployeeId);
                DateOnly? joined = profile?.JoiningDate is DateTime j ? DateOnly.FromDateTime(j) : null;
                var days = new List<WorkDay>();
                for (var d = from; d <= to; d = d.AddDays(1))
                {
                    var employed = (joined == null || d >= joined) && (e.ExitDate == null || d <= e.ExitDate);

                    var holiday = holidays.FirstOrDefault(h => h.Date == d && (h.DepartmentId == null || h.DepartmentId == profile?.DepartmentId));

                    var assignment = assignments.FirstOrDefault(a => a.EmployeeId == e.EmployeeId && a.EffectiveFrom <= d && (a.EffectiveTo == null || a.EffectiveTo >= d));
                    var shift = assignment != null ? shifts.FirstOrDefault(s => s.ShiftId == assignment.ShiftId) : defaultShift;

                    var ov = overrides.FirstOrDefault(o => o.EmployeeId == e.EmployeeId && o.EffectiveFrom <= d && (o.EffectiveTo == null || o.EffectiveTo >= d));
                    var policy = ov != null ? policies.FirstOrDefault(p => p.WeeklyOffPolicyId == ov.WeeklyOffPolicyId) : defaultPolicy;

                    days.Add(new WorkDay(d, employed, holiday?.Name, policy != null && WeeklyOffPattern.IsWeeklyOff(policy.PatternJson, d),
                        shift, assignment == null, policy, ov == null));
                }
                result[e.EmployeeId] = days;
            }
            return result;
        }
    }
}
