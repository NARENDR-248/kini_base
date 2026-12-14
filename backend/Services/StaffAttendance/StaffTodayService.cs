using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models.StaffAttendance;

namespace TalentSphereAPI.Services.StaffAttendance
{
    public class StaffTodayShiftDto
    {
        public int ShiftId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Start { get; set; } = string.Empty;
        public string End { get; set; } = string.Empty;
        public int GraceMinutes { get; set; }
    }

    public class StaffSecurityStateDto
    {
        public bool RequireApprovedDevice { get; set; }
        /// <summary>Approved, Pending, Revoked or NotRegistered.</summary>
        public string DeviceStatus { get; set; } = StaffDeviceStates.NotRegistered;
        public string? DeviceLabel { get; set; }
        /// <summary>Set only when the server just issued this browser a device id; the browser keeps it.</summary>
        public string? DeviceId { get; set; }
        public bool NetworkRestricted { get; set; }
        public bool NetworkAllowed { get; set; }
        public bool SingleSession { get; set; }
    }

    /// <summary>The signed-in staff member's day so far, decided live by the rules engine (nothing is stored).</summary>
    public class StaffTodayDto
    {
        public string Date { get; set; } = string.Empty;
        /// <summary>Working, Holiday, WeeklyOff or NotEmployed.</summary>
        public string DayType { get; set; } = "Working";
        public string? HolidayName { get; set; }
        public StaffTodayShiftDto? Shift { get; set; }
        public DateTime? CheckIn { get; set; }
        public DateTime? CheckOut { get; set; }
        /// <summary>A <see cref="DailyStatus"/> value; Pending until the day is decided.</summary>
        public string Status { get; set; } = DailyStatus.Pending;
        public bool IsLate { get; set; }
        public int LateMinutes { get; set; }
        public bool IsEarlyLeave { get; set; }
        public int EarlyMinutes { get; set; }
        public int WorkedMinutes { get; set; }
        public StaffSecurityStateDto Security { get; set; } = new();
    }

    public interface IStaffTodayService
    {
        Task<StaffTodayDto> GetTodayAsync(int organizationId, int employeeId, CancellationToken ct = default);
        /// <summary>Sends this browser for HR approval when the institute requires approved devices.</summary>
        Task<StaffSecurityStateDto> RegisterDeviceAsync(int organizationId, int employeeId, CancellationToken ct = default);
    }

    public class StaffTodayService : IStaffTodayService
    {
        private readonly ApplicationDbContext _db;
        private readonly IWorkCalendarService _calendar;
        private readonly IStaffPunchGuard _guard;
        private readonly IStaffSecuritySettingsProvider _settings;
        private readonly DateTimeService _clock;
        private readonly IHttpContextAccessor? _http;

        public StaffTodayService(ApplicationDbContext db, IWorkCalendarService calendar, IStaffPunchGuard guard,
            IStaffSecuritySettingsProvider settings, DateTimeService clock, IHttpContextAccessor? http = null)
        {
            _db = db;
            _calendar = calendar;
            _guard = guard;
            _settings = settings;
            _clock = clock;
            _http = http;
        }

        public async Task<StaffTodayDto> GetTodayAsync(int organizationId, int employeeId, CancellationToken ct = default)
        {
            var today = _clock.Today();
            var day = (await _calendar.ResolveAsync(organizationId, new[] { employeeId }, today, today, ct))[employeeId][0];
            var mode = await _db.Employees.AsNoTracking().Where(e => e.EmployeeId == employeeId && e.OrganizationId == organizationId)
                .Select(e => e.AttendanceMode).FirstOrDefaultAsync(ct) ?? AttendanceModes.Office;
            var row = await _db.EmployeeAttendances.AsNoTracking()
                .Where(a => a.OrganizationId == organizationId && a.EmployeeId == employeeId && a.AttendanceDate == today)
                .Select(a => new { a.CheckIn, a.CheckOut, a.ShiftId }).FirstOrDefaultAsync(ct);

            // The shift recorded at check-in wins over today's resolved shift (an assignment changed later in the day).
            var shift = day.Shift;
            if (row?.ShiftId is int recorded && recorded != shift?.ShiftId)
                shift = await _db.Shifts.AsNoTracking().FirstOrDefaultAsync(s => s.ShiftId == recorded && s.OrganizationId == organizationId, ct) ?? shift;

            var result = day.Employed
                ? AttendanceRuleEngine.Evaluate(new DayInput
                {
                    Date = today,
                    Shift = shift == null ? null : WorkCalendarService.ToRule(shift),
                    IsHoliday = day.Holiday != null,
                    IsWeeklyOff = day.IsWeeklyOff,
                    CheckIn = row?.CheckIn,
                    CheckOut = row?.CheckOut,
                    AttendanceMode = mode,
                    DayClosed = false,
                })
                : null;

            return new StaffTodayDto
            {
                Date = today.ToString("yyyy-MM-dd"),
                DayType = !day.Employed ? "NotEmployed" : day.Holiday != null ? "Holiday" : day.IsWeeklyOff ? "WeeklyOff" : "Working",
                HolidayName = day.Holiday,
                Shift = shift == null ? null : new StaffTodayShiftDto
                {
                    ShiftId = shift.ShiftId,
                    Name = shift.Name,
                    Start = shift.StartTime.ToString("HH:mm"),
                    End = shift.EndTime.ToString("HH:mm"),
                    GraceMinutes = shift.GraceMinutes,
                },
                CheckIn = row?.CheckIn,
                CheckOut = row?.CheckOut,
                Status = result?.Status ?? DailyStatus.NotEmployed,
                IsLate = result?.IsLate ?? false,
                LateMinutes = result?.LateMinutes ?? 0,
                IsEarlyLeave = result?.IsEarlyLeave ?? false,
                EarlyMinutes = result?.EarlyMinutes ?? 0,
                WorkedMinutes = result?.WorkedMinutes ?? 0,
                Security = await SecurityAsync(organizationId, employeeId, register: false, ct),
            };
        }

        public Task<StaffSecurityStateDto> RegisterDeviceAsync(int organizationId, int employeeId, CancellationToken ct = default) =>
            SecurityAsync(organizationId, employeeId, register: true, ct);

        private async Task<StaffSecurityStateDto> SecurityAsync(int organizationId, int employeeId, bool register, CancellationToken ct)
        {
            var settings = await _settings.GetAsync(organizationId, ct);
            var device = settings.RequireApprovedDevice
                ? await _guard.GetDeviceAsync(organizationId, employeeId, register, ct)
                : new MyDeviceState(StaffDeviceStates.NotRegistered, null, null);
            return new StaffSecurityStateDto
            {
                RequireApprovedDevice = settings.RequireApprovedDevice,
                DeviceStatus = device.Status,
                DeviceLabel = device.Label,
                DeviceId = device.DeviceId,
                NetworkRestricted = settings.IpAllowList.Count > 0,
                NetworkAllowed = IpAllowList.Allows(settings.IpAllowList, _http?.HttpContext?.Connection.RemoteIpAddress),
                SingleSession = settings.SingleStaffSession,
            };
        }
    }
}
