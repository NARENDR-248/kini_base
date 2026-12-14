using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.StaffAttendance;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// HRMS Phase 1, Step 6: monthly attendance statements, finalization, locking and the month history.
    /// Every endpoint: the institute admin or HR of the same institute only (shared staff-attendance rule, checked
    /// before anything is read or written), on top of the Attendance permission. Locking and unlocking: the institute
    /// admin only. Attendance only: no salary figures.
    /// </summary>
    [ApiController]
    [Authorize]
    [StaffAttendanceAccess]
    [StaffAttendanceErrors]
    [Route("api/hr/attendance/month")]
    public class MonthlyAttendanceController : ControllerBase
    {
        private readonly IMonthlyAttendanceService _months;

        public MonthlyAttendanceController(IMonthlyAttendanceService months) => _months = months;

        private OrganizationActor Actor => StaffAttendanceAccessAttribute.Caller(HttpContext).Actor;
        private CancellationToken Ct => HttpContext.RequestAborted;

        /// <summary>Every staff member's statement for the month, the totals and the lock preconditions.</summary>
        [HttpGet]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> GetMonth([FromQuery] int year, [FromQuery] int month, [FromQuery] string? search,
            [FromQuery] string? role, [FromQuery] string? shift, [FromQuery] string? status) =>
            Ok(new { success = true, data = await _months.GetMonthAsync(Actor, year, month, new MonthFilter(search, role, shift, status), Ct) });

        /// <summary>One staff member's statement with the day-by-day breakdown.</summary>
        [HttpGet("employee/{employeeId:int}")]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> GetStatement(int employeeId, [FromQuery] int year, [FromQuery] int month) =>
            Ok(new { success = true, data = await _months.GetStatementAsync(Actor, employeeId, year, month, Ct) });

        /// <summary>CSV of the statements shown with the same filters (spreadsheet formulas neutralized).</summary>
        [HttpGet("export")]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> Export([FromQuery] int year, [FromQuery] int month, [FromQuery] string? search,
            [FromQuery] string? role, [FromQuery] string? shift, [FromQuery] string? status)
        {
            var bytes = await _months.ExportAsync(Actor, year, month, new MonthFilter(search, role, shift, status), Ct);
            return File(bytes, "text/csv", $"attendance-statements-{year:D4}-{month:D2}.csv");
        }

        /// <summary>The month's audit trail: finalizations, locks, unlocks and exports.</summary>
        [HttpGet("history")]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> History([FromQuery] int year, [FromQuery] int month) =>
            Ok(new { success = true, data = await _months.GetHistoryAsync(Actor, year, month, Ct) });

        /// <summary>Saves every missing day of an ended month (HR overrides kept). Recompute: institute admin only.</summary>
        [HttpPost("finalize")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Finalize([FromQuery] int year, [FromQuery] int month, [FromBody] FinalizeMonthDto? dto) =>
            Ok(new { success = true, message = "Month finalized.", data = await _months.FinalizeMonthAsync(Actor, year, month, dto ?? new FinalizeMonthDto(), Ct) });

        /// <summary>Locks the month and saves every statement (institute admin only).</summary>
        [HttpPost("lock")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Lock([FromQuery] int year, [FromQuery] int month) =>
            Ok(new { success = true, message = "Month locked.", data = await _months.LockMonthAsync(Actor, year, month, Ct) });

        /// <summary>Unlocks the month with a reason (institute admin only). The saved statements are kept as superseded.</summary>
        [HttpPost("unlock")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Unlock([FromQuery] int year, [FromQuery] int month, [FromBody] UnlockMonthDto dto) =>
            Ok(new { success = true, message = "Month unlocked.", data = await _months.UnlockMonthAsync(Actor, year, month, dto, Ct) });
    }
}
