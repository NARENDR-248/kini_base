using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Models.StaffAttendance;

namespace TalentSphereAPI.Services.StaffAttendance
{
    public interface IAttendanceSetupService
    {
        Task<SetupOverviewDto> GetOverviewAsync(OrganizationActor actor, CancellationToken ct = default);
        Task<List<SetupEmployeeDto>> GetEmployeesAsync(OrganizationActor actor, CancellationToken ct = default);

        Task<List<ShiftDto>> GetShiftsAsync(OrganizationActor actor, bool includeInactive, CancellationToken ct = default);
        Task<ShiftDto> CreateShiftAsync(OrganizationActor actor, SaveShiftDto dto, CancellationToken ct = default);
        Task<ShiftDto> UpdateShiftAsync(OrganizationActor actor, int shiftId, SaveShiftDto dto, CancellationToken ct = default);
        Task<ShiftDto> SetDefaultShiftAsync(OrganizationActor actor, int shiftId, CancellationToken ct = default);
        /// <summary>Deletes an unused shift, or deactivates one that past attendance refers to. Refused for the default shift or one still assigned.</summary>
        Task<string> DeleteShiftAsync(OrganizationActor actor, int shiftId, CancellationToken ct = default);

        Task<List<ShiftAssignmentDto>> GetShiftAssignmentsAsync(OrganizationActor actor, int? employeeId, CancellationToken ct = default);
        Task<AssignmentResultDto> AssignShiftAsync(OrganizationActor actor, CreateAssignmentDto dto, CancellationToken ct = default);
        Task DeleteShiftAssignmentAsync(OrganizationActor actor, int assignmentId, CancellationToken ct = default);

        Task<List<HolidayDto>> GetHolidaysAsync(OrganizationActor actor, int year, CancellationToken ct = default);
        Task<HolidayDto> CreateHolidayAsync(OrganizationActor actor, SaveHolidayDto dto, CancellationToken ct = default);
        Task<HolidayDto> UpdateHolidayAsync(OrganizationActor actor, int holidayId, SaveHolidayDto dto, CancellationToken ct = default);
        Task DeleteHolidayAsync(OrganizationActor actor, int holidayId, CancellationToken ct = default);
        /// <summary>All rows are checked first; nothing is saved unless every row is valid.</summary>
        Task<int> ImportHolidaysAsync(OrganizationActor actor, ImportHolidaysDto dto, CancellationToken ct = default);

        Task<List<WeeklyOffPolicyDto>> GetWeeklyOffPoliciesAsync(OrganizationActor actor, CancellationToken ct = default);
        Task<WeeklyOffPolicyDto> CreateWeeklyOffPolicyAsync(OrganizationActor actor, SaveWeeklyOffPolicyDto dto, CancellationToken ct = default);
        Task<WeeklyOffPolicyDto> UpdateWeeklyOffPolicyAsync(OrganizationActor actor, int policyId, SaveWeeklyOffPolicyDto dto, CancellationToken ct = default);
        Task<WeeklyOffPolicyDto> SetDefaultWeeklyOffPolicyAsync(OrganizationActor actor, int policyId, CancellationToken ct = default);
        Task DeleteWeeklyOffPolicyAsync(OrganizationActor actor, int policyId, CancellationToken ct = default);

        Task<List<EmployeeWeeklyOffDto>> GetEmployeeWeeklyOffsAsync(OrganizationActor actor, int? employeeId, CancellationToken ct = default);
        Task<AssignmentResultDto> AssignWeeklyOffAsync(OrganizationActor actor, CreateAssignmentDto dto, CancellationToken ct = default);
        Task DeleteEmployeeWeeklyOffAsync(OrganizationActor actor, int id, CancellationToken ct = default);

        Task<AttendancePolicyDto> GetPolicyAsync(OrganizationActor actor, CancellationToken ct = default);
        /// <summary>Organization admin only (plan §7).</summary>
        Task<AttendancePolicyDto> SavePolicyAsync(OrganizationActor actor, SaveAttendancePolicyDto dto, CancellationToken ct = default);

        Task<WorkCalendarDto> GetWorkCalendarAsync(OrganizationActor actor, int employeeId, int year, int month, CancellationToken ct = default);
    }

    /// <summary>
    /// HRMS Phase 1, Step 3: shift master and assignments (D1, D2), holidays and weekly offs (D3) and the institute
    /// attendance policy (D4–D6). Everything is limited to the caller's institute. Changes that would alter days in a locked
    /// month are refused (D5). Each change records who made it; the full audit log is Phase 2.
    /// </summary>
    public class AttendanceSetupService : IAttendanceSetupService
    {
        public const int MaxBulk = 200;
        public const int MaxImportRows = 366;
        private static readonly string[] HolidayTypeList = { HolidayTypes.Public, HolidayTypes.Optional, HolidayTypes.Restricted };

        private readonly ApplicationDbContext _db;
        private readonly IWorkCalendarService _calendar;
        private readonly DateTimeService _clock;

        private readonly Microsoft.Extensions.Caching.Memory.IMemoryCache? _cache;

        public AttendanceSetupService(ApplicationDbContext db, IWorkCalendarService calendar, DateTimeService clock,
            Microsoft.Extensions.Caching.Memory.IMemoryCache? cache = null)
        {
            _cache = cache;
            _db = db;
            _calendar = calendar;
            _clock = clock;
        }

        // ------------------------------------------------------------------ overview

        public async Task<SetupOverviewDto> GetOverviewAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var today = _clock.Today();
            var yearStart = new DateOnly(today.Year, 1, 1);
            var yearEnd = new DateOnly(today.Year, 12, 31);
            var staff = await StaffQuery(org).Select(e => e.EmployeeId).ToListAsync(ct);
            var assigned = await _db.ShiftAssignments.AsNoTracking()
                .Where(a => a.OrganizationId == org && staff.Contains(a.EmployeeId) && a.EffectiveFrom <= today && (a.EffectiveTo == null || a.EffectiveTo >= today))
                .Select(a => a.EmployeeId).Distinct().CountAsync(ct);

            return new SetupOverviewDto
            {
                ActiveShifts = await _db.Shifts.CountAsync(s => s.OrganizationId == org && s.IsActive, ct),
                DefaultShift = await _db.Shifts.Where(s => s.OrganizationId == org && s.IsDefault && s.IsActive).Select(s => s.Name).FirstOrDefaultAsync(ct),
                HolidaysThisYear = await _db.Holidays.CountAsync(h => h.OrganizationId == org && h.IsActive && h.Date >= yearStart && h.Date <= yearEnd, ct),
                DefaultWeeklyOff = await _db.WeeklyOffPolicies.Where(p => p.OrganizationId == org && p.IsDefault && p.IsActive).Select(p => p.Name).FirstOrDefaultAsync(ct),
                Staff = staff.Count,
                StaffOnDefaultShift = staff.Count - assigned,
                PolicySaved = await _db.AttendancePolicies.AnyAsync(p => p.OrganizationId == org, ct),
                CanEditPolicy = actor.IsOrganizationAdmin,
                Departments = await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org)
                    .OrderBy(d => d.Name).Select(d => new DepartmentOptionDto { DepartmentId = d.DepartmentId, Name = d.Name }).ToListAsync(ct),
            };
        }

        /// <summary>Staff whose attendance the rules cover: not deleted, and not inactive, resigned or terminated.</summary>
        private IQueryable<global::Employee> StaffQuery(int org) =>
            _db.Employees.AsNoTracking().Where(e => e.OrganizationId == org && !e.IsDeleted && !LeftStatuses.Contains(e.Status.ToUpper()));

        /// <summary>Employee statuses that mean the person no longer works here (stored in mixed case, e.g. "RESIGNED").</summary>
        private static readonly string[] LeftStatuses = { "INACTIVE", "RESIGNED", "TERMINATED", "EXITED", "RELIEVED" };

        public async Task<List<SetupEmployeeDto>> GetEmployeesAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var today = _clock.Today();
            var employees = await StaffQuery(org)
                .OrderBy(e => e.FirstName).ThenBy(e => e.LastName)
                .Select(e => new { e.EmployeeId, e.FirstName, e.LastName, e.Role, e.Status, e.AttendanceMode, e.ExitDate })
                .ToListAsync(ct);
            var ids = employees.Select(e => e.EmployeeId).ToList();
            var profiles = await _db.EmployeeProfiles.AsNoTracking()
                .Where(p => p.OrganizationId == org && !p.IsDeleted && ids.Contains(p.EmployeeId))
                .Select(p => new { p.EmployeeId, p.DepartmentId, p.JoiningDate }).ToListAsync(ct);
            var departments = await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org).ToDictionaryAsync(d => d.DepartmentId, d => d.Name, ct);
            var days = await _calendar.ResolveAsync(org, ids, today, today, ct);

            return employees.Select(e =>
            {
                var p = profiles.FirstOrDefault(x => x.EmployeeId == e.EmployeeId);
                var day = days.TryGetValue(e.EmployeeId, out var list) ? list[0] : null;
                return new SetupEmployeeDto
                {
                    EmployeeId = e.EmployeeId,
                    Name = $"{e.FirstName} {e.LastName}".Trim(),
                    Role = e.Role,
                    Status = e.Status,
                    DepartmentId = p?.DepartmentId,
                    DepartmentName = p?.DepartmentId is int d && departments.TryGetValue(d, out var dn) ? dn : null,
                    AttendanceMode = e.AttendanceMode,
                    JoiningDate = p?.JoiningDate is DateTime j ? DateText(DateOnly.FromDateTime(j)) : null,
                    ExitDate = e.ExitDate is DateOnly x ? DateText(x) : null,
                    ShiftName = day?.Shift?.Name,
                    IsDefaultShift = day?.ShiftIsDefault ?? true,
                    WeeklyOffName = day?.WeeklyOff?.Name,
                    IsDefaultWeeklyOff = day?.WeeklyOffIsDefault ?? true,
                };
            }).ToList();
        }

        // ------------------------------------------------------------------ shifts

        public async Task<List<ShiftDto>> GetShiftsAsync(OrganizationActor actor, bool includeInactive, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var today = _clock.Today();
            var shifts = await _db.Shifts.AsNoTracking()
                .Where(s => s.OrganizationId == org && (includeInactive || s.IsActive))
                .OrderByDescending(s => s.IsDefault).ThenBy(s => s.StartTime).ThenBy(s => s.Name)
                .ToListAsync(ct);
            var counts = await _db.ShiftAssignments.AsNoTracking()
                .Where(a => a.OrganizationId == org && a.EffectiveFrom <= today && (a.EffectiveTo == null || a.EffectiveTo >= today))
                .GroupBy(a => a.ShiftId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var names = await ActorNamesAsync(shifts.Select(s => s.UpdatedBy), ct);
            return shifts.Select(s => ToDto(s, counts.GetValueOrDefault(s.ShiftId), names)).ToList();
        }

        public async Task<ShiftDto> CreateShiftAsync(OrganizationActor actor, SaveShiftDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var shift = new Shift { OrganizationId = org, CreatedBy = actor.Actor, CreatedAtUtc = DateTime.UtcNow };
            await ApplyShiftAsync(org, shift, dto, ct);
            shift.UpdatedBy = actor.Actor;
            shift.UpdatedAtUtc = DateTime.UtcNow;
            // The first shift becomes the default, so staff without an assignment have one from day one (D1).
            shift.IsDefault = !await _db.Shifts.AnyAsync(s => s.OrganizationId == org && s.IsActive && s.IsDefault, ct);
            _db.Shifts.Add(shift);
            await SaveUniqueAsync("SHIFT_NAME_TAKEN", "A shift with this name already exists.", ct);
            return ToDto(shift, 0, await ActorNamesAsync(new[] { shift.UpdatedBy }, ct));
        }

        public async Task<ShiftDto> UpdateShiftAsync(OrganizationActor actor, int shiftId, SaveShiftDto dto, CancellationToken ct = default)
        {
            var shift = await FindShiftAsync(actor.OrganizationId, shiftId, ct);
            if (!shift.IsActive) throw StaffAttendanceException.Conflict("SHIFT_INACTIVE", "This shift is no longer in use and cannot be edited.");
            await ApplyShiftAsync(actor.OrganizationId, shift, dto, ct);
            shift.UpdatedBy = actor.Actor;
            shift.UpdatedAtUtc = DateTime.UtcNow;
            await SaveUniqueAsync("SHIFT_NAME_TAKEN", "A shift with this name already exists.", ct);
            return (await GetShiftsAsync(actor, true, ct)).First(s => s.ShiftId == shiftId);
        }

        public async Task<ShiftDto> SetDefaultShiftAsync(OrganizationActor actor, int shiftId, CancellationToken ct = default)
        {
            var shift = await FindShiftAsync(actor.OrganizationId, shiftId, ct);
            if (!shift.IsActive) throw StaffAttendanceException.Conflict("SHIFT_INACTIVE", "An inactive shift cannot be the default.");
            var others = await _db.Shifts.Where(s => s.OrganizationId == actor.OrganizationId && s.IsDefault && s.ShiftId != shiftId).ToListAsync(ct);
            foreach (var o in others) { o.IsDefault = false; o.UpdatedBy = actor.Actor; o.UpdatedAtUtc = DateTime.UtcNow; }
            shift.IsDefault = true;
            shift.UpdatedBy = actor.Actor;
            shift.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return (await GetShiftsAsync(actor, true, ct)).First(s => s.ShiftId == shiftId);
        }

        public async Task<string> DeleteShiftAsync(OrganizationActor actor, int shiftId, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var shift = await FindShiftAsync(org, shiftId, ct);
            if (shift.IsDefault && shift.IsActive)
                throw StaffAttendanceException.Conflict("SHIFT_IS_DEFAULT", "This is the default shift. Make another shift the default first.");
            var today = _clock.Today();
            if (await _db.ShiftAssignments.AnyAsync(a => a.OrganizationId == org && a.ShiftId == shiftId && (a.EffectiveTo == null || a.EffectiveTo >= today), ct))
                throw StaffAttendanceException.Conflict("SHIFT_IN_USE", "Staff are assigned to this shift now or from a future date. End or remove those assignments first.");

            var referenced = await _db.ShiftAssignments.AnyAsync(a => a.OrganizationId == org && a.ShiftId == shiftId, ct) ||
                             await _db.EmployeeAttendances.AnyAsync(a => a.ShiftId == shiftId, ct) ||
                             await _db.AttendanceDaySummaries.AnyAsync(s => s.OrganizationId == org && s.ShiftId == shiftId, ct);
            if (referenced)
            {
                // Past days keep the shift they were worked under (D2), so the row stays and is hidden from new use.
                shift.IsActive = false;
                shift.IsDefault = false;
                shift.UpdatedBy = actor.Actor;
                shift.UpdatedAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);
                return "Shift deactivated. Past attendance still shows it.";
            }
            _db.Shifts.Remove(shift);
            await _db.SaveChangesAsync(ct);
            return "Shift deleted.";
        }

        private async Task ApplyShiftAsync(int org, Shift shift, SaveShiftDto dto, CancellationToken ct)
        {
            var errors = new Dictionary<string, string>();
            var name = dto.Name?.Trim() ?? "";
            if (name.Length is 0 or > 100) errors["name"] = "Enter a name of up to 100 characters.";
            var start = ParseTime(dto.StartTime);
            var end = ParseTime(dto.EndTime);
            if (start == null) errors["startTime"] = "Enter the start time as HH:mm.";
            if (end == null) errors["endTime"] = "Enter the end time as HH:mm.";

            // D1: day shifts only for now; the data model already carries CrossesMidnight for option B later.
            if (dto.CrossesMidnight || (start != null && end != null && end <= start))
                errors["endTime"] = "Shifts must start and end on the same day. Night shifts are not supported yet.";

            if (start != null && end != null && end > start)
            {
                var length = (int)(end.Value - start.Value).TotalMinutes;
                if (dto.BreakMinutes < 0 || dto.BreakMinutes >= length || dto.BreakMinutes > 240)
                    errors["breakMinutes"] = "The break must be 0–240 minutes and shorter than the shift.";
                var scheduled = length - Math.Max(0, dto.BreakMinutes);
                if (dto.FullDayMinMinutes < 1 || dto.FullDayMinMinutes > scheduled)
                    errors["fullDayMinMinutes"] = $"The full-day minimum must be between 1 and the shift's {scheduled} working minutes.";
                if (dto.HalfDayMinMinutes < 1 || dto.HalfDayMinMinutes >= dto.FullDayMinMinutes)
                    errors["halfDayMinMinutes"] = "The half-day minimum must be at least 1 minute and less than the full-day minimum.";
            }
            if (dto.GraceMinutes is < 0 or > 120) errors["graceMinutes"] = "Grace must be 0–120 minutes.";
            if (dto.EarlyLeaveMinutes is < 0 or > 120) errors["earlyLeaveMinutes"] = "The early-leave allowance must be 0–120 minutes.";
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);

            var lowered = name.ToLower();
            if (await _db.Shifts.AnyAsync(s => s.OrganizationId == org && s.ShiftId != shift.ShiftId && s.Name.ToLower() == lowered, ct))
                throw StaffAttendanceException.Conflict("SHIFT_NAME_TAKEN", "A shift with this name already exists.");

            shift.Name = name;
            shift.StartTime = start!.Value;
            shift.EndTime = end!.Value;
            shift.BreakMinutes = dto.BreakMinutes;
            shift.GraceMinutes = dto.GraceMinutes;
            shift.EarlyLeaveMinutes = dto.EarlyLeaveMinutes;
            shift.HalfDayMinMinutes = dto.HalfDayMinMinutes;
            shift.FullDayMinMinutes = dto.FullDayMinMinutes;
            shift.CrossesMidnight = false;
        }

        private async Task<Shift> FindShiftAsync(int org, int shiftId, CancellationToken ct) =>
            await _db.Shifts.FirstOrDefaultAsync(s => s.OrganizationId == org && s.ShiftId == shiftId, ct)
            ?? throw StaffAttendanceException.NotFound("The shift");

        private static ShiftDto ToDto(Shift s, int assignees, IReadOnlyDictionary<string, string> names) => new()
        {
            ShiftId = s.ShiftId,
            Name = s.Name,
            StartTime = TimeText(s.StartTime),
            EndTime = TimeText(s.EndTime),
            BreakMinutes = s.BreakMinutes,
            GraceMinutes = s.GraceMinutes,
            EarlyLeaveMinutes = s.EarlyLeaveMinutes,
            HalfDayMinMinutes = s.HalfDayMinMinutes,
            FullDayMinMinutes = s.FullDayMinMinutes,
            ScheduledMinutes = WorkCalendarService.ToRule(s).ScheduledMinutes(new DateOnly(2000, 1, 3)),
            CrossesMidnight = s.CrossesMidnight,
            IsDefault = s.IsDefault,
            IsActive = s.IsActive,
            CurrentAssignees = assignees,
            UpdatedBy = s.UpdatedBy != null && names.TryGetValue(s.UpdatedBy, out var n) ? n : s.UpdatedBy,
            UpdatedAtUtc = s.UpdatedAtUtc,
        };

        // ------------------------------------------------------------------ shift assignments

        public async Task<List<ShiftAssignmentDto>> GetShiftAssignmentsAsync(OrganizationActor actor, int? employeeId, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var rows = await (from a in _db.ShiftAssignments.AsNoTracking()
                              join e in _db.Employees.AsNoTracking() on a.EmployeeId equals e.EmployeeId
                              join s in _db.Shifts.AsNoTracking() on a.ShiftId equals s.ShiftId
                              where a.OrganizationId == org && (employeeId == null || a.EmployeeId == employeeId)
                              orderby e.FirstName, a.EffectiveFrom descending
                              select new { a, e.FirstName, e.LastName, s.Name }).ToListAsync(ct);
            var names = await ActorNamesAsync(rows.Select(r => r.a.AssignedBy), ct);
            return rows.Select(r => new ShiftAssignmentDto
            {
                ShiftAssignmentId = r.a.ShiftAssignmentId,
                EmployeeId = r.a.EmployeeId,
                EmployeeName = $"{r.FirstName} {r.LastName}".Trim(),
                ShiftId = r.a.ShiftId,
                ShiftName = r.Name,
                EffectiveFrom = DateText(r.a.EffectiveFrom),
                EffectiveTo = r.a.EffectiveTo is DateOnly t ? DateText(t) : null,
                AssignedBy = r.a.AssignedBy != null && names.TryGetValue(r.a.AssignedBy, out var n) ? n : r.a.AssignedBy,
                AssignedAtUtc = r.a.AssignedAtUtc,
            }).ToList();
        }

        public async Task<AssignmentResultDto> AssignShiftAsync(OrganizationActor actor, CreateAssignmentDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var shift = await _db.Shifts.AsNoTracking().FirstOrDefaultAsync(s => s.OrganizationId == org && s.ShiftId == dto.ShiftId, ct)
                        ?? throw StaffAttendanceException.NotFound("The shift");
            if (!shift.IsActive) throw StaffAttendanceException.Conflict("SHIFT_INACTIVE", "This shift is no longer in use.");
            var (from, to, employees) = await ValidateAssignmentAsync(org, dto, ct);

            var existing = await _db.ShiftAssignments
                .Where(a => a.OrganizationId == org && dto.EmployeeIds.Contains(a.EmployeeId)).ToListAsync(ct);
            var result = new AssignmentResultDto();
            var conflicts = new List<string>();
            foreach (var (employeeId, name) in employees)
            {
                var ranges = existing.Where(a => a.EmployeeId == employeeId)
                    .Select(a => new Range(a.EffectiveFrom, a.EffectiveTo, v => a.EffectiveTo = v, resume => _db.ShiftAssignments.Add(new ShiftAssignment
                    {
                        OrganizationId = org, EmployeeId = a.EmployeeId, ShiftId = a.ShiftId, EffectiveFrom = resume,
                        AssignedBy = actor.Actor, AssignedAtUtc = DateTime.UtcNow,
                    }))).ToList();
                if (!TryFit(ranges, from, to, out var closed))
                {
                    conflicts.Add(name);
                    continue;
                }
                if (closed) result.ClosedPrevious.Add(name);
                _db.ShiftAssignments.Add(new ShiftAssignment
                {
                    OrganizationId = org, EmployeeId = employeeId, ShiftId = shift.ShiftId,
                    EffectiveFrom = from, EffectiveTo = to, AssignedBy = actor.Actor, AssignedAtUtc = DateTime.UtcNow,
                });
                result.Created++;
            }
            if (conflicts.Count > 0)
                throw StaffAttendanceException.Conflict("ASSIGNMENT_OVERLAP",
                    "These staff already have a shift for part of these dates. End or remove that assignment first: " + string.Join(", ", conflicts) + ".",
                    new { employees = conflicts });
            await SaveUniqueAsync("ASSIGNMENT_OVERLAP", "An assignment starting on this date already exists.", ct);
            return result;
        }

        public async Task DeleteShiftAssignmentAsync(OrganizationActor actor, int assignmentId, CancellationToken ct = default)
        {
            var a = await _db.ShiftAssignments.FirstOrDefaultAsync(x => x.OrganizationId == actor.OrganizationId && x.ShiftAssignmentId == assignmentId, ct)
                    ?? throw StaffAttendanceException.NotFound("The assignment");
            await EnsureUnlockedAsync(actor.OrganizationId, a.EffectiveFrom, a.EffectiveTo, ct);
            _db.ShiftAssignments.Remove(a);
            await _db.SaveChangesAsync(ct);
        }

        // ------------------------------------------------------------------ holidays

        public async Task<List<HolidayDto>> GetHolidaysAsync(OrganizationActor actor, int year, CancellationToken ct = default)
        {
            if (year is < 2000 or > 2100) throw StaffAttendanceException.Invalid("INVALID_YEAR", "Choose a year between 2000 and 2100.");
            var org = actor.OrganizationId;
            var from = new DateOnly(year, 1, 1);
            var to = new DateOnly(year, 12, 31);
            var rows = await _db.Holidays.AsNoTracking()
                .Where(h => h.OrganizationId == org && h.IsActive && h.Date >= from && h.Date <= to)
                .OrderBy(h => h.Date).ThenBy(h => h.DepartmentId).ToListAsync(ct);
            var departments = await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org).ToDictionaryAsync(d => d.DepartmentId, d => d.Name, ct);
            var names = await ActorNamesAsync(rows.Select(r => r.CreatedBy), ct);
            return rows.Select(h => ToDto(h, departments, names)).ToList();
        }

        public async Task<HolidayDto> CreateHolidayAsync(OrganizationActor actor, SaveHolidayDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var departments = await DepartmentIdsAsync(org, ct);
            var (date, name, type, dept) = ValidateHoliday(dto, departments, out var errors);
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);
            await EnsureUnlockedAsync(org, date, date, ct);
            await EnsureNoHolidayClashAsync(org, date, dept, null, ct);
            var h = new Holiday { OrganizationId = org, Date = date, Name = name, Type = type, DepartmentId = dept, CreatedBy = actor.Actor, CreatedAtUtc = DateTime.UtcNow };
            _db.Holidays.Add(h);
            await SaveUniqueAsync("HOLIDAY_EXISTS", "There is already a holiday on this date.", ct);
            return await HolidayDtoAsync(org, h, ct);
        }

        public async Task<HolidayDto> UpdateHolidayAsync(OrganizationActor actor, int holidayId, SaveHolidayDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var h = await _db.Holidays.FirstOrDefaultAsync(x => x.OrganizationId == org && x.HolidayId == holidayId && x.IsActive, ct)
                    ?? throw StaffAttendanceException.NotFound("The holiday");
            var departments = await DepartmentIdsAsync(org, ct);
            var (date, name, type, dept) = ValidateHoliday(dto, departments, out var errors);
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);
            await EnsureUnlockedAsync(org, h.Date, h.Date, ct);
            await EnsureUnlockedAsync(org, date, date, ct);
            await EnsureNoHolidayClashAsync(org, date, dept, h.HolidayId, ct);
            h.Date = date; h.Name = name; h.Type = type; h.DepartmentId = dept;
            await SaveUniqueAsync("HOLIDAY_EXISTS", "There is already a holiday on this date.", ct);
            return await HolidayDtoAsync(org, h, ct);
        }

        public async Task DeleteHolidayAsync(OrganizationActor actor, int holidayId, CancellationToken ct = default)
        {
            var h = await _db.Holidays.FirstOrDefaultAsync(x => x.OrganizationId == actor.OrganizationId && x.HolidayId == holidayId && x.IsActive, ct)
                    ?? throw StaffAttendanceException.NotFound("The holiday");
            // Removing a past holiday changes past statuses, so it is allowed only while that month is not locked (D3, D5).
            await EnsureUnlockedAsync(actor.OrganizationId, h.Date, h.Date, ct);
            _db.Holidays.Remove(h);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<int> ImportHolidaysAsync(OrganizationActor actor, ImportHolidaysDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            if (dto.Rows.Count is 0 or > MaxImportRows)
                throw StaffAttendanceException.Invalid("INVALID_IMPORT", $"Import between 1 and {MaxImportRows} holidays at a time.");
            var departments = await DepartmentIdsAsync(org, ct);
            var rowErrors = new List<object>();
            var valid = new List<(DateOnly Date, string Name, string Type, int? Dept)>();
            for (var i = 0; i < dto.Rows.Count; i++)
            {
                var v = ValidateHoliday(dto.Rows[i], departments, out var errors);
                if (errors.Count == 0)
                {
                    if (valid.Any(x => x.Date == v.Date && (x.Dept == null || v.Dept == null || x.Dept == v.Dept)))
                        errors["date"] = "This date appears more than once in the file.";
                    else if (await HolidayClashAsync(org, v.Date, v.Dept, null, ct) is string clash)
                        errors["date"] = clash;
                    else if (await LockedMonthAsync(org, v.Date, v.Date, ct) is string locked)
                        errors["date"] = locked;
                }
                if (errors.Count > 0) rowErrors.Add(new { row = i + 1, errors });
                else valid.Add(v);
            }
            if (rowErrors.Count > 0)
                throw StaffAttendanceException.Invalid("IMPORT_ROWS_INVALID", $"{rowErrors.Count} of {dto.Rows.Count} rows need fixing. Nothing was imported.", rowErrors);

            foreach (var v in valid)
                _db.Holidays.Add(new Holiday { OrganizationId = org, Date = v.Date, Name = v.Name, Type = v.Type, DepartmentId = v.Dept, CreatedBy = actor.Actor, CreatedAtUtc = DateTime.UtcNow });
            await SaveUniqueAsync("HOLIDAY_EXISTS", "A holiday in the file was added by someone else meanwhile. Reload and try again.", ct);
            return valid.Count;
        }

        private static (DateOnly Date, string Name, string Type, int? Dept) ValidateHoliday(SaveHolidayDto dto, HashSet<int> departments, out Dictionary<string, string> errors)
        {
            errors = new Dictionary<string, string>();
            var date = ParseDate(dto.Date);
            if (date == null) errors["date"] = "Enter the date as yyyy-MM-dd.";
            else if (date.Value.Year is < 2000 or > 2100) errors["date"] = "Choose a date between 2000 and 2100.";
            var name = dto.Name?.Trim() ?? "";
            if (name.Length is 0 or > 150) errors["name"] = "Enter a name of up to 150 characters.";
            var type = HolidayTypeList.FirstOrDefault(t => string.Equals(t, dto.Type?.Trim() ?? HolidayTypes.Public, StringComparison.OrdinalIgnoreCase));
            if (type == null) errors["type"] = "Choose Public, Optional or Restricted.";
            if (dto.DepartmentId is int d && !departments.Contains(d)) errors["departmentId"] = "Choose one of this institute's departments.";
            return (date ?? default, name, type ?? HolidayTypes.Public, dto.DepartmentId);
        }

        /// <summary>The database index cannot catch an institute-wide duplicate (MySQL allows repeated NULL departments), so it is checked here.</summary>
        private async Task EnsureNoHolidayClashAsync(int org, DateOnly date, int? dept, int? exceptId, CancellationToken ct)
        {
            if (await HolidayClashAsync(org, date, dept, exceptId, ct) is string message)
                throw StaffAttendanceException.Conflict("HOLIDAY_EXISTS", message);
        }

        private async Task<string?> HolidayClashAsync(int org, DateOnly date, int? dept, int? exceptId, CancellationToken ct)
        {
            var clash = await _db.Holidays.AsNoTracking()
                .Where(h => h.OrganizationId == org && h.IsActive && h.Date == date && h.HolidayId != (exceptId ?? 0) &&
                            (dept == null || h.DepartmentId == null || h.DepartmentId == dept))
                .Select(h => new { h.Name, h.DepartmentId }).FirstOrDefaultAsync(ct);
            if (clash == null) return null;
            return clash.DepartmentId == null
                ? $"{DateText(date)} is already a holiday for the whole institute ({clash.Name})."
                : $"{DateText(date)} already has a department holiday ({clash.Name}). Remove it before adding an overlapping one.";
        }

        private async Task<HashSet<int>> DepartmentIdsAsync(int org, CancellationToken ct) =>
            (await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org).Select(d => d.DepartmentId).ToListAsync(ct)).ToHashSet();

        private async Task<HolidayDto> HolidayDtoAsync(int org, Holiday h, CancellationToken ct)
        {
            var departments = await _db.Departments.AsNoTracking().Where(d => d.OrganizationId == org).ToDictionaryAsync(d => d.DepartmentId, d => d.Name, ct);
            return ToDto(h, departments, await ActorNamesAsync(new[] { h.CreatedBy }, ct));
        }

        private static HolidayDto ToDto(Holiday h, IReadOnlyDictionary<int, string> departments, IReadOnlyDictionary<string, string> names) => new()
        {
            HolidayId = h.HolidayId,
            Date = DateText(h.Date),
            Weekday = h.Date.DayOfWeek.ToString(),
            Name = h.Name,
            Type = h.Type,
            DepartmentId = h.DepartmentId,
            DepartmentName = h.DepartmentId is int d && departments.TryGetValue(d, out var n) ? n : null,
            CreatedBy = h.CreatedBy != null && names.TryGetValue(h.CreatedBy, out var c) ? c : h.CreatedBy,
        };

        // ------------------------------------------------------------------ weekly offs

        public async Task<List<WeeklyOffPolicyDto>> GetWeeklyOffPoliciesAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var today = _clock.Today();
            var policies = await _db.WeeklyOffPolicies.AsNoTracking().Where(p => p.OrganizationId == org && p.IsActive)
                .OrderByDescending(p => p.IsDefault).ThenBy(p => p.Name).ToListAsync(ct);
            var counts = await _db.EmployeeWeeklyOffs.AsNoTracking()
                .Where(o => o.OrganizationId == org && o.EffectiveFrom <= today && (o.EffectiveTo == null || o.EffectiveTo >= today))
                .GroupBy(o => o.WeeklyOffPolicyId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
            var names = await ActorNamesAsync(policies.Select(p => p.UpdatedBy), ct);
            return policies.Select(p => ToDto(p, counts.GetValueOrDefault(p.WeeklyOffPolicyId), names)).ToList();
        }

        public async Task<WeeklyOffPolicyDto> CreateWeeklyOffPolicyAsync(OrganizationActor actor, SaveWeeklyOffPolicyDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var (name, json) = await ValidatePolicyAsync(org, dto, null, ct);
            var p = new WeeklyOffPolicy
            {
                OrganizationId = org, Name = name, PatternJson = json, UpdatedBy = actor.Actor, UpdatedAtUtc = DateTime.UtcNow,
                IsDefault = !await _db.WeeklyOffPolicies.AnyAsync(x => x.OrganizationId == org && x.IsActive && x.IsDefault, ct),
            };
            _db.WeeklyOffPolicies.Add(p);
            await _db.SaveChangesAsync(ct);
            return ToDto(p, 0, await ActorNamesAsync(new[] { p.UpdatedBy }, ct));
        }

        public async Task<WeeklyOffPolicyDto> UpdateWeeklyOffPolicyAsync(OrganizationActor actor, int policyId, SaveWeeklyOffPolicyDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var p = await FindPolicyAsync(org, policyId, ct);
            var (name, json) = await ValidatePolicyAsync(org, dto, policyId, ct);
            // A pattern change applies to every day it covers that is not yet final; locked months keep their
            // finalized summaries (D5), so the change is allowed.
            p.Name = name;
            p.PatternJson = json;
            p.UpdatedBy = actor.Actor;
            p.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return (await GetWeeklyOffPoliciesAsync(actor, ct)).First(x => x.WeeklyOffPolicyId == policyId);
        }

        public async Task<WeeklyOffPolicyDto> SetDefaultWeeklyOffPolicyAsync(OrganizationActor actor, int policyId, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var p = await FindPolicyAsync(org, policyId, ct);
            foreach (var o in await _db.WeeklyOffPolicies.Where(x => x.OrganizationId == org && x.IsDefault && x.WeeklyOffPolicyId != policyId).ToListAsync(ct))
            {
                o.IsDefault = false; o.UpdatedBy = actor.Actor; o.UpdatedAtUtc = DateTime.UtcNow;
            }
            p.IsDefault = true;
            p.UpdatedBy = actor.Actor;
            p.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            return (await GetWeeklyOffPoliciesAsync(actor, ct)).First(x => x.WeeklyOffPolicyId == policyId);
        }

        public async Task DeleteWeeklyOffPolicyAsync(OrganizationActor actor, int policyId, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var p = await FindPolicyAsync(org, policyId, ct);
            if (p.IsDefault) throw StaffAttendanceException.Conflict("POLICY_IS_DEFAULT", "This is the default weekly-off pattern. Make another one the default first.");
            if (await _db.EmployeeWeeklyOffs.AnyAsync(o => o.OrganizationId == org && o.WeeklyOffPolicyId == policyId, ct))
                throw StaffAttendanceException.Conflict("POLICY_IN_USE", "Staff have this pattern assigned. Remove those assignments first.");
            _db.WeeklyOffPolicies.Remove(p);
            await _db.SaveChangesAsync(ct);
        }

        private async Task<(string Name, string Json)> ValidatePolicyAsync(int org, SaveWeeklyOffPolicyDto dto, int? exceptId, CancellationToken ct)
        {
            var errors = new Dictionary<string, string>();
            var name = dto.Name?.Trim() ?? "";
            if (name.Length is 0 or > 100) errors["name"] = "Enter a name of up to 100 characters.";
            var rules = (dto.Rules ?? new()).Select(r => new
            {
                day = Enum.TryParse<DayOfWeek>(r.Day?.Trim(), true, out var d) && Enum.IsDefined(d) ? d.ToString() : r.Day?.Trim() ?? "",
                weeks = r.Weeks is { Count: > 0 } w ? w.Distinct().OrderBy(x => x).ToArray() : null,
            }).ToList();
            if (rules.Count > 14) errors["rules"] = "Use at most 14 rules.";
            if (rules.GroupBy(r => r.day).Any(g => g.Count() > 1)) errors["rules"] = "Each day can appear only once; list its weeks together.";
            var json = JsonSerializer.Serialize(rules, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull });
            if (!errors.ContainsKey("rules") && !WeeklyOffPattern.IsValid(json, out var patternError)) errors["rules"] = patternError!;
            if (json.Length > 1000) errors["rules"] = "The pattern is too long.";
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);

            var lowered = name.ToLower();
            if (await _db.WeeklyOffPolicies.AnyAsync(p => p.OrganizationId == org && p.IsActive && p.WeeklyOffPolicyId != (exceptId ?? 0) && p.Name.ToLower() == lowered, ct))
                throw StaffAttendanceException.Conflict("POLICY_NAME_TAKEN", "A weekly-off pattern with this name already exists.");
            return (name, json);
        }

        private async Task<WeeklyOffPolicy> FindPolicyAsync(int org, int policyId, CancellationToken ct) =>
            await _db.WeeklyOffPolicies.FirstOrDefaultAsync(p => p.OrganizationId == org && p.WeeklyOffPolicyId == policyId && p.IsActive, ct)
            ?? throw StaffAttendanceException.NotFound("The weekly-off pattern");

        private static WeeklyOffPolicyDto ToDto(WeeklyOffPolicy p, int assignees, IReadOnlyDictionary<string, string> names)
        {
            var rules = JsonSerializer.Deserialize<List<WeeklyOffRuleDto>>(p.PatternJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            return new WeeklyOffPolicyDto
            {
                WeeklyOffPolicyId = p.WeeklyOffPolicyId,
                Name = p.Name,
                Rules = rules,
                Description = Describe(rules),
                IsDefault = p.IsDefault,
                CurrentAssignees = assignees,
                UpdatedBy = p.UpdatedBy != null && names.TryGetValue(p.UpdatedBy, out var n) ? n : p.UpdatedBy,
            };
        }

        /// <summary>"Sunday; 2nd and 4th Saturday" — readable text for a pattern.</summary>
        public static string Describe(IEnumerable<WeeklyOffRuleDto> rules)
        {
            static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{n}th" };
            var parts = rules.Select(r => r.Weeks is { Count: > 0 } w
                ? $"{JoinAnd(w.Select(Ordinal).ToList())} {r.Day}"
                : r.Day).ToList();
            return parts.Count == 0 ? "No weekly off" : string.Join("; ", parts);
        }

        private static string JoinAnd(IReadOnlyList<string> items) =>
            items.Count <= 1 ? string.Join("", items) : string.Join(", ", items.Take(items.Count - 1)) + " and " + items[^1];

        public async Task<List<EmployeeWeeklyOffDto>> GetEmployeeWeeklyOffsAsync(OrganizationActor actor, int? employeeId, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var rows = await (from o in _db.EmployeeWeeklyOffs.AsNoTracking()
                              join e in _db.Employees.AsNoTracking() on o.EmployeeId equals e.EmployeeId
                              join p in _db.WeeklyOffPolicies.AsNoTracking() on o.WeeklyOffPolicyId equals p.WeeklyOffPolicyId
                              where o.OrganizationId == org && (employeeId == null || o.EmployeeId == employeeId)
                              orderby e.FirstName, o.EffectiveFrom descending
                              select new { o, e.FirstName, e.LastName, p.Name }).ToListAsync(ct);
            return rows.Select(r => new EmployeeWeeklyOffDto
                {
                    EmployeeWeeklyOffId = r.o.EmployeeWeeklyOffId,
                    EmployeeId = r.o.EmployeeId,
                    EmployeeName = $"{r.FirstName} {r.LastName}".Trim(),
                    WeeklyOffPolicyId = r.o.WeeklyOffPolicyId,
                    PolicyName = r.Name,
                    EffectiveFrom = DateText(r.o.EffectiveFrom),
                    EffectiveTo = r.o.EffectiveTo is DateOnly t2 ? DateText(t2) : null,
                }).ToList();
        }

        public async Task<AssignmentResultDto> AssignWeeklyOffAsync(OrganizationActor actor, CreateAssignmentDto dto, CancellationToken ct = default)
        {
            var org = actor.OrganizationId;
            var policy = await FindPolicyAsync(org, dto.WeeklyOffPolicyId, ct);
            var (from, to, employees) = await ValidateAssignmentAsync(org, dto, ct);
            var existing = await _db.EmployeeWeeklyOffs.Where(o => o.OrganizationId == org && dto.EmployeeIds.Contains(o.EmployeeId)).ToListAsync(ct);
            var result = new AssignmentResultDto();
            var conflicts = new List<string>();
            foreach (var (employeeId, name) in employees)
            {
                var ranges = existing.Where(o => o.EmployeeId == employeeId)
                    .Select(o => new Range(o.EffectiveFrom, o.EffectiveTo, v => o.EffectiveTo = v, resume => _db.EmployeeWeeklyOffs.Add(new EmployeeWeeklyOff
                    {
                        OrganizationId = org, EmployeeId = o.EmployeeId, WeeklyOffPolicyId = o.WeeklyOffPolicyId, EffectiveFrom = resume,
                    }))).ToList();
                if (!TryFit(ranges, from, to, out var closed)) { conflicts.Add(name); continue; }
                if (closed) result.ClosedPrevious.Add(name);
                _db.EmployeeWeeklyOffs.Add(new EmployeeWeeklyOff { OrganizationId = org, EmployeeId = employeeId, WeeklyOffPolicyId = policy.WeeklyOffPolicyId, EffectiveFrom = from, EffectiveTo = to });
                result.Created++;
            }
            if (conflicts.Count > 0)
                throw StaffAttendanceException.Conflict("ASSIGNMENT_OVERLAP",
                    "These staff already have a weekly-off pattern for part of these dates. End or remove it first: " + string.Join(", ", conflicts) + ".",
                    new { employees = conflicts });
            await SaveUniqueAsync("ASSIGNMENT_OVERLAP", "An assignment starting on this date already exists.", ct);
            return result;
        }

        public async Task DeleteEmployeeWeeklyOffAsync(OrganizationActor actor, int id, CancellationToken ct = default)
        {
            var o = await _db.EmployeeWeeklyOffs.FirstOrDefaultAsync(x => x.OrganizationId == actor.OrganizationId && x.EmployeeWeeklyOffId == id, ct)
                    ?? throw StaffAttendanceException.NotFound("The assignment");
            await EnsureUnlockedAsync(actor.OrganizationId, o.EffectiveFrom, o.EffectiveTo, ct);
            _db.EmployeeWeeklyOffs.Remove(o);
            await _db.SaveChangesAsync(ct);
        }

        // ------------------------------------------------------------------ shared assignment rules (D2)

        private sealed record Range(DateOnly From, DateOnly? To, Action<DateOnly?> SetTo, Action<DateOnly> Resume);

        /// <summary>
        /// Checks a new range against an employee's existing ones. An open-ended range that started earlier is ended the day
        /// before the new one starts (the usual "change shift from date"); when the new range has an end date, the earlier
        /// assignment resumes the day after it (a temporary change). Any other overlap is refused.
        /// </summary>
        private static bool TryFit(IReadOnlyList<Range> existing, DateOnly from, DateOnly? to, out bool closedPrevious)
        {
            closedPrevious = false;
            var overlapping = existing.Where(r => r.From <= (to ?? DateOnly.MaxValue) && from <= (r.To ?? DateOnly.MaxValue)).ToList();
            if (overlapping.Any(r => !(r.To == null && r.From < from))) return false;
            foreach (var r in overlapping)
            {
                r.SetTo(from.AddDays(-1));
                if (to is DateOnly end) r.Resume(end.AddDays(1));
                closedPrevious = true;
            }
            return true;
        }

        private async Task<(DateOnly From, DateOnly? To, List<(int Id, string Name)> Employees)> ValidateAssignmentAsync(int org, CreateAssignmentDto dto, CancellationToken ct)
        {
            var errors = new Dictionary<string, string>();
            var ids = (dto.EmployeeIds ?? new()).Distinct().ToList();
            dto.EmployeeIds = ids;
            if (ids.Count is 0 or > MaxBulk) errors["employeeIds"] = $"Choose between 1 and {MaxBulk} staff.";
            var from = ParseDate(dto.EffectiveFrom);
            if (from == null) errors["effectiveFrom"] = "Enter the start date as yyyy-MM-dd.";
            DateOnly? to = null;
            if (!string.IsNullOrWhiteSpace(dto.EffectiveTo))
            {
                to = ParseDate(dto.EffectiveTo);
                if (to == null) errors["effectiveTo"] = "Enter the end date as yyyy-MM-dd, or leave it empty.";
                else if (from != null && to < from) errors["effectiveTo"] = "The end date must be on or after the start date.";
            }
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);

            var employees = await StaffQuery(org).Where(e => ids.Contains(e.EmployeeId))
                .Select(e => new { e.EmployeeId, e.FirstName, e.LastName }).ToListAsync(ct);
            if (employees.Count != ids.Count)
                throw StaffAttendanceException.Invalid("EMPLOYEE_NOT_FOUND", "Some of the chosen staff are not active staff of this institute.");
            await EnsureUnlockedAsync(org, from!.Value, to, ct);
            return (from.Value, to, employees.Select(e => (e.EmployeeId, $"{e.FirstName} {e.LastName}".Trim())).ToList());
        }

        // ------------------------------------------------------------------ policy (D4–D6)

        public async Task<AttendancePolicyDto> GetPolicyAsync(OrganizationActor actor, CancellationToken ct = default)
        {
            var p = await _db.AttendancePolicies.AsNoTracking().FirstOrDefaultAsync(x => x.OrganizationId == actor.OrganizationId, ct);
            var saved = p != null;
            p ??= new AttendancePolicy { OrganizationId = actor.OrganizationId };
            var names = await ActorNamesAsync(new[] { p.UpdatedBy }, ct);
            return new AttendancePolicyDto
            {
                MissedCheckoutGraceMinutes = p.MissedCheckoutGraceMinutes,
                LatesPerHalfDay = p.LatesPerHalfDay,
                IncompleteIsPayable = p.IncompleteIsPayable,
                HolidayPaid = p.HolidayPaid,
                WeeklyOffPaid = p.WeeklyOffPaid,
                SandwichRule = p.SandwichRule,
                RequireApprovedDevice = p.RequireApprovedDevice,
                SingleStaffSession = p.SingleStaffSession,
                CheckInIpAllowList = IpAllowList.Parse(p.CheckInIpAllowListJson),
                DailyProcessingFrom = p.DailyProcessingFrom?.ToString("yyyy-MM-dd"),
                IsSaved = saved,
                CanEdit = actor.IsOrganizationAdmin,
                UpdatedBy = saved && p.UpdatedBy != null && names.TryGetValue(p.UpdatedBy, out var n) ? n : p.UpdatedBy,
                UpdatedAtUtc = saved ? p.UpdatedAtUtc : null,
            };
        }

        public async Task<AttendancePolicyDto> SavePolicyAsync(OrganizationActor actor, SaveAttendancePolicyDto dto, CancellationToken ct = default)
        {
            if (!actor.IsOrganizationAdmin)
                throw StaffAttendanceException.Forbidden("Only the institute admin can change the attendance policy.");
            var errors = new Dictionary<string, string>();
            if (dto.MissedCheckoutGraceMinutes is < 0 or > 720) errors["missedCheckoutGraceMinutes"] = "Enter 0–720 minutes.";
            if (dto.LatesPerHalfDay is < 1 or > 31) errors["latesPerHalfDay"] = "Enter 1–31, or leave it off.";
            List<string>? ipList = null;
            if (dto.CheckInIpAllowList != null)
            {
                ipList = new List<string>();
                var bad = new List<string>();
                foreach (var entry in dto.CheckInIpAllowList.Where(e => !string.IsNullOrWhiteSpace(e)))
                {
                    if (IpAllowList.TryNormalize(entry, out var n)) { if (!ipList.Contains(n)) ipList.Add(n); }
                    else bad.Add(entry.Trim());
                }
                if (bad.Count > 0) errors["checkInIpAllowList"] = $"Not an IP address or range: {string.Join(", ", bad.Take(5))}.";
                else if (ipList.Count > IpAllowList.MaxEntries) errors["checkInIpAllowList"] = $"Enter at most {IpAllowList.MaxEntries} addresses or ranges.";
            }
            var saved0 = await _db.AttendancePolicies.AsNoTracking().Where(x => x.OrganizationId == actor.OrganizationId)
                .Select(x => x.DailyProcessingFrom).FirstOrDefaultAsync(ct);
            var processingFrom = saved0;
            if (dto.DailyProcessingFrom != null)
            {
                var text = dto.DailyProcessingFrom.Trim();
                if (text.Length == 0) processingFrom = null;
                else if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", out var from))
                    errors["dailyProcessingFrom"] = "Enter a date as YYYY-MM-DD.";
                else if (from != saved0 && from < _clock.Today())
                    // Starting in the past would mark earlier days absent, including staff without a joining date.
                    errors["dailyProcessingFrom"] = "Choose today or a later date.";
                else processingFrom = from;
            }
            if (errors.Count > 0) throw StaffAttendanceException.Invalid("VALIDATION_FAILED", "Check the highlighted fields.", errors);

            var p = await _db.AttendancePolicies.FirstOrDefaultAsync(x => x.OrganizationId == actor.OrganizationId, ct);
            if (p == null)
            {
                p = new AttendancePolicy { OrganizationId = actor.OrganizationId };
                _db.AttendancePolicies.Add(p);
            }
            p.MissedCheckoutGraceMinutes = dto.MissedCheckoutGraceMinutes;
            p.LatesPerHalfDay = dto.LatesPerHalfDay;
            p.IncompleteIsPayable = dto.IncompleteIsPayable;
            p.HolidayPaid = dto.HolidayPaid;
            p.WeeklyOffPaid = dto.WeeklyOffPaid;
            p.SandwichRule = dto.SandwichRule;
            if (dto.RequireApprovedDevice is bool devices) p.RequireApprovedDevice = devices;
            if (dto.SingleStaffSession is bool single) p.SingleStaffSession = single;
            if (ipList != null) p.CheckInIpAllowListJson = ipList.Count == 0 ? null : JsonSerializer.Serialize(ipList);
            p.DailyProcessingFrom = processingFrom;
            p.UpdatedBy = actor.Actor;
            p.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);
            StaffSecuritySettingsProvider.Invalidate(_cache, actor.OrganizationId);
            return await GetPolicyAsync(actor, ct);
        }

        // ------------------------------------------------------------------ work calendar preview

        public async Task<WorkCalendarDto> GetWorkCalendarAsync(OrganizationActor actor, int employeeId, int year, int month, CancellationToken ct = default)
        {
            if (year is < 2000 or > 2100 || month is < 1 or > 12) throw StaffAttendanceException.Invalid("INVALID_MONTH", "Choose a valid month.");
            var employee = await _db.Employees.AsNoTracking()
                .Where(e => e.OrganizationId == actor.OrganizationId && !e.IsDeleted && e.EmployeeId == employeeId)
                .Select(e => new { e.FirstName, e.LastName, e.AttendanceMode }).FirstOrDefaultAsync(ct)
                ?? throw StaffAttendanceException.NotFound("The employee");
            var from = new DateOnly(year, month, 1);
            var to = from.AddMonths(1).AddDays(-1);
            var days = (await _calendar.ResolveAsync(actor.OrganizationId, new[] { employeeId }, from, to, ct))[employeeId];
            return new WorkCalendarDto
            {
                EmployeeId = employeeId,
                EmployeeName = $"{employee.FirstName} {employee.LastName}".Trim(),
                AttendanceMode = employee.AttendanceMode,
                Year = year,
                Month = month,
                ScheduledDays = days.Count(d => d.IsScheduled),
                Holidays = days.Count(d => d.Employed && d.Holiday != null),
                WeeklyOffs = days.Count(d => d.Employed && d.Holiday == null && d.IsWeeklyOff),
                Days = days.Select(d => new WorkCalendarDayDto
                {
                    Date = DateText(d.Date),
                    Weekday = d.Date.DayOfWeek.ToString(),
                    Employed = d.Employed,
                    Holiday = d.Holiday,
                    IsWeeklyOff = d.IsWeeklyOff,
                    IsScheduled = d.IsScheduled,
                    ShiftName = d.Shift?.Name,
                    ShiftTime = d.Shift is Shift s ? $"{TimeText(s.StartTime)}–{TimeText(s.EndTime)}" : null,
                    ScheduledMinutes = d.IsScheduled && d.Shift != null ? WorkCalendarService.ToRule(d.Shift).ScheduledMinutes(d.Date) : 0,
                }).ToList(),
            };
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Refuses a change touching any locked month between the two dates (an open end means every later month).</summary>
        private async Task EnsureUnlockedAsync(int org, DateOnly from, DateOnly? to, CancellationToken ct)
        {
            if (await LockedMonthAsync(org, from, to, ct) is string message)
                throw StaffAttendanceException.Conflict("MONTH_LOCKED", message);
        }

        private async Task<string?> LockedMonthAsync(int org, DateOnly? from, DateOnly? to, CancellationToken ct)
        {
            var fromKey = from is DateOnly f ? f.Year * 12 + f.Month : int.MinValue;
            var toKey = to is DateOnly t ? t.Year * 12 + t.Month : int.MaxValue;
            var locked = await _db.AttendanceMonthLocks.AsNoTracking()
                .Where(l => l.OrganizationId == org && l.Year * 12 + l.Month >= fromKey && l.Year * 12 + l.Month <= toKey)
                .OrderBy(l => l.Year).ThenBy(l => l.Month).Select(l => new { l.Year, l.Month }).FirstOrDefaultAsync(ct);
            return locked == null ? null
                : $"{CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(locked.Month)} {locked.Year} is locked, so its attendance can no longer change.";
        }

        /// <summary>Maps stored actor keys ("User:37", "OrganizationAdmin:1") to names people recognise.</summary>
        private async Task<IReadOnlyDictionary<string, string>> ActorNamesAsync(IEnumerable<string?> actors, CancellationToken ct)
        {
            var keys = actors.Where(a => a != null).Distinct().ToList();
            var map = new Dictionary<string, string>();
            var userIds = keys.Where(k => k!.StartsWith("User:")).Select(k => int.TryParse(k![5..], out var id) ? id : 0).Where(id => id > 0).ToList();
            var users = await _db.Users.AsNoTracking().Where(u => userIds.Contains(u.UserId))
                .Select(u => new { u.UserId, u.FirstName, u.LastName }).ToListAsync(ct);
            foreach (var u in users) map[$"User:{u.UserId}"] = $"{u.FirstName} {u.LastName}".Trim();
            foreach (var k in keys.Where(k => k!.StartsWith("OrganizationAdmin:"))) map[k!] = "Institute admin";
            return map;
        }

        private async Task SaveUniqueAsync(string code, string message, CancellationToken ct)
        {
            try { await _db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (ex.InnerException?.Message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase) == true)
            {
                throw StaffAttendanceException.Conflict(code, message);
            }
        }

        public static string DateText(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public static string TimeText(TimeOnly t) => t.ToString("HH:mm", CultureInfo.InvariantCulture);

        public static DateOnly? ParseDate(string? s) =>
            DateOnly.TryParseExact(s?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

        public static TimeOnly? ParseTime(string? s) =>
            TimeOnly.TryParseExact(s?.Trim(), new[] { "HH:mm", "H:mm" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
    }
}
