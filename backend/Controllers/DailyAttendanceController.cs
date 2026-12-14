using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.StaffAttendance;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// HRMS Phase 1, Step 5: daily attendance board, incomplete-days queue, HR overrides and the admin recompute.
    /// The institute comes from the caller's account, never from the request.
    /// </summary>
    [ApiController]
    [Authorize]
    [StaffAttendanceErrors]
    [Route("api/hr/attendance")]
    public class DailyAttendanceController : ControllerBase
    {
        private readonly IOrganizationActorResolver _actors;
        private readonly IAttendanceSummaryService _summaries;
        private readonly IDateTimeService _clock;

        public DailyAttendanceController(IOrganizationActorResolver actors, IAttendanceSummaryService summaries, IDateTimeService clock)
        {
            _actors = actors;
            _summaries = summaries;
            _clock = clock;
        }

        private CancellationToken Ct => HttpContext.RequestAborted;
        private Task<OrganizationActor> ActorAsync() => _actors.ResolveAsync(User, Ct);
        private static OkObjectResult Data(object? data, string? message = null) => new(new { success = true, message, data });

        private static DateOnly ParseDate(string? text, DateOnly fallback, string field)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            return DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", out var d) ? d
                : throw StaffAttendanceException.Invalid("INVALID_DATE", $"Enter {field} as YYYY-MM-DD.");
        }

        [HttpGet("daily")]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> Daily([FromQuery] string? date, [FromQuery] string? status, [FromQuery] int? departmentId, [FromQuery] string? search) =>
            Data(await _summaries.GetBoardAsync(await ActorAsync(), ParseDate(date, _clock.Today(), "the date"), status, departmentId, search, Ct));

        [HttpGet("incomplete")]
        [HasPermission("Attendance", "View")]
        public async Task<IActionResult> Incomplete([FromQuery] string? from, [FromQuery] string? to)
        {
            var today = _clock.Today();
            return Data(await _summaries.GetIncompleteAsync(await ActorAsync(),
                ParseDate(from, today.AddDays(-30), "the start date"), ParseDate(to, today, "the end date"), Ct));
        }

        [HttpPost("days/{id:long}/override")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Override(long id, [FromBody] OverrideDayDto dto) =>
            Data(await _summaries.OverrideAsync(await ActorAsync(), id, dto, Ct), "Attendance day updated.");

        /// <summary>Institute admin only (the service refuses everyone else).</summary>
        [HttpPost("days/recompute")]
        [HasPermission("Attendance", "Edit")]
        public async Task<IActionResult> Recompute([FromBody] RecomputeDaysDto dto) =>
            Data(await _summaries.RecomputeAsync(await ActorAsync(), dto, Ct), "Daily statuses recomputed.");
    }
}
