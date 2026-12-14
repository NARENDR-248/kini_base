using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.DTOs.EmployeeAttendance;
using TalentSphereAPI.Services.Interfaces;
using TalentSphereAPI.Services;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EmployeeAttendanceController : ControllerBase
    {
        // Staff who record their own attendance: HR and Mentor (plus the legacy "Employee" login role that
        // existing accounts may still carry). The employee is always resolved from the token, never the request.
        private const string SelfServiceRoles = "Employee,Mentor,HR";

        private readonly IEmployeeAttendanceService _service;

        public EmployeeAttendanceController(
            IEmployeeAttendanceService service)
        {
            _service = service;
        }

        // ============================================================
        // EMPLOYEE / MENTOR CHECK-IN
        // ============================================================

        [HttpPost("check-in")]
        [Authorize(Roles = SelfServiceRoles)]
        [TalentSphereAPI.Services.StaffAttendance.StaffAttendanceErrors]
        public async Task<IActionResult> CheckIn(
            [FromBody] CheckInDto dto)
        {
            try
            {
                var result = await _service.CheckInAsync(dto);

                return Ok(new
                {
                    success = true,
                    message = "Check-in successful.",
                    data = result
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        // ============================================================
        // EMPLOYEE / MENTOR CHECK-OUT
        // ============================================================

        [HttpPost("check-out")]
        [Authorize(Roles = SelfServiceRoles)]
        [TalentSphereAPI.Services.StaffAttendance.StaffAttendanceErrors]
        public async Task<IActionResult> CheckOut(
            [FromBody] CheckOutDto dto)
        {
            try
            {
                var result = await _service.CheckOutAsync(dto);

                return Ok(new
                {
                    success = true,
                    message = "Check-out successful.",
                    data = result
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        // ============================================================
        // HRMS Phase 1 (D8): TODAY AND THIS DEVICE
        //
        // GET  /api/EmployeeAttendance/my/today   shift, live status, device and network state
        // POST /api/EmployeeAttendance/my/device  sends this browser for HR approval
        // ============================================================

        [HttpGet("my/today")]
        [Authorize(Roles = SelfServiceRoles)]
        [TalentSphereAPI.Services.StaffAttendance.StaffAttendanceErrors]
        public async Task<IActionResult> MyToday(
            [FromServices] EmployeeIdentityService identity,
            [FromServices] TalentSphereAPI.Services.StaffAttendance.IStaffTodayService today,
            CancellationToken ct)
        {
            var employee = await identity.GetCurrentEmployeeAsync();
            var data = await today.GetTodayAsync(employee.OrganizationId, employee.EmployeeId, ct);
            return Ok(new { success = true, data });
        }

        // GET /api/EmployeeAttendance/my/days?from=&to=  (Step 5) own daily statuses: stored days plus today's live status
        [HttpGet("my/days")]
        [Authorize(Roles = SelfServiceRoles)]
        [TalentSphereAPI.Services.StaffAttendance.StaffAttendanceErrors]
        public async Task<IActionResult> MyDays(
            [FromQuery] string? from,
            [FromQuery] string? to,
            [FromServices] EmployeeIdentityService identity,
            [FromServices] TalentSphereAPI.Services.StaffAttendance.IAttendanceSummaryService summaries,
            [FromServices] IDateTimeService clock,
            CancellationToken ct)
        {
            var employee = await identity.GetCurrentEmployeeAsync();
            var today = clock.Today();
            DateOnly Parse(string? text, DateOnly fallback) =>
                string.IsNullOrWhiteSpace(text) ? fallback
                : DateOnly.TryParseExact(text.Trim(), "yyyy-MM-dd", out var d) ? d
                : throw TalentSphereAPI.Services.StaffAttendance.StaffAttendanceException.Invalid("INVALID_DATE", "Enter dates as YYYY-MM-DD.");
            var data = await summaries.GetMyDaysAsync(employee.OrganizationId, employee.EmployeeId,
                Parse(from, today.AddDays(-30)), Parse(to, today), ct);
            return Ok(new { success = true, data });
        }

        // GET /api/EmployeeAttendance/my/month?year=&month=  (Step 6) own monthly statement: the saved snapshot when locked
        [HttpGet("my/month")]
        [Authorize(Roles = SelfServiceRoles)]
        [TalentSphereAPI.Services.StaffAttendance.StaffAttendanceErrors]
        public async Task<IActionResult> MyMonth(
            [FromQuery] int? year,
            [FromQuery] int? month,
            [FromServices] EmployeeIdentityService identity,
            [FromServices] TalentSphereAPI.Services.StaffAttendance.IMonthlyAttendanceService months,
            [FromServices] IDateTimeService clock,
            CancellationToken ct)
        {
            var employee = await identity.GetCurrentEmployeeAsync();
            var today = clock.Today();
            var data = await months.GetMyStatementAsync(employee.OrganizationId, employee.EmployeeId,
                year ?? today.Year, month ?? today.Month, ct);
            return Ok(new { success = true, data });
        }

        public static string RegisterMessage(TalentSphereAPI.Services.StaffAttendance.StaffSecurityStateDto state) =>
            !state.RequireApprovedDevice ? "Approved devices are not required, so this device was not registered."
            : state.DeviceStatus == TalentSphereAPI.Models.StaffAttendance.StaffDeviceStatuses.Approved ? "This device is approved."
            : state.DeviceStatus == TalentSphereAPI.Models.StaffAttendance.StaffDeviceStatuses.Revoked ? "This device was revoked. Ask HR to approve it again."
            : "This device has been sent to HR for approval.";

        [HttpPost("my/device")]
        [Authorize(Roles = SelfServiceRoles)]
        [TalentSphereAPI.Services.StaffAttendance.StaffAttendanceErrors]
        public async Task<IActionResult> RegisterMyDevice(
            [FromServices] EmployeeIdentityService identity,
            [FromServices] TalentSphereAPI.Services.StaffAttendance.IStaffTodayService today,
            CancellationToken ct)
        {
            var employee = await identity.GetCurrentEmployeeAsync();
            if (TalentSphereAPI.Services.Staff.StaffStatus.IsBlocked(employee.Status))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = TalentSphereAPI.Services.Staff.StaffStatus.BlockedMessage });
            var data = await today.RegisterDeviceAsync(employee.OrganizationId, employee.EmployeeId, ct);
            return Ok(new
            {
                success = true,
                message = RegisterMessage(data),
                data,
            });
        }

        // ============================================================
        // ORGANIZATION ATTENDANCE LIST
        // ORGANIZATION ADMIN ONLY
        //
        // GET:
        // /api/EmployeeAttendance
        // ============================================================

        [HttpGet]
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> GetAll(
            [FromQuery] AttendanceFilterDto filter)
        {
            var result = await _service.GetAllAsync(filter);

            return Ok(new
            {
                success = true,
                data = result
            });
        }

        // ============================================================
        // MY ATTENDANCE
        // EMPLOYEE / MENTOR
        //
        // IMPORTANT:
        // EmployeeId is NOT accepted from the frontend.
        // The service gets the employee ID from the logged-in user.
        //
        // GET:
        // /api/EmployeeAttendance/my
        //
        // Optional:
        // ?fromDate=2026-09-01&toDate=2026-09-14
        // ============================================================

        [HttpGet("my")]
        [Authorize(Roles = SelfServiceRoles)]
        public async Task<IActionResult> GetMyAttendance(
            [FromQuery] DateOnly? fromDate = null,
            [FromQuery] DateOnly? toDate = null)
        {
            try
            {
                if (fromDate.HasValue &&
                    toDate.HasValue &&
                    fromDate.Value > toDate.Value)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "FromDate cannot be greater than ToDate."
                    });
                }

                var result =
                    await _service.GetMyAttendanceAsync(
                        fromDate,
                        toDate);

                return Ok(new
                {
                    success = true,
                    data = result
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        // ============================================================
        // ATTENDANCE REPORT
        // ORGANIZATION ADMIN ONLY
        //
        // GET:
        // /api/EmployeeAttendance/report
        // ============================================================

        [HttpGet("report")]
        [Authorize(Roles = "OrganizationAdmin")]
        public async Task<IActionResult> GetReport(
            [FromQuery] DateOnly fromDate,
            [FromQuery] DateOnly toDate,
            [FromQuery] int? employeeId)
        {
            try
            {
                var result =
                    await _service.GetReportAsync(
                        fromDate,
                        toDate,
                        employeeId);

                return Ok(new
                {
                    success = true,
                    data = result
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        // ============================================================
        // MY ATTENDANCE REPORT
        // EMPLOYEE / MENTOR
        //
        // GET:
        // /api/EmployeeAttendance/my/report
        //
        // EmployeeId is taken from the logged-in user.
        // ============================================================

        [HttpGet("my/report")]
        [Authorize(Roles = SelfServiceRoles)]
        public async Task<IActionResult> GetMyReport(
            [FromQuery] DateOnly fromDate,
            [FromQuery] DateOnly toDate)
        {
            try
            {
                if (fromDate > toDate)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "FromDate cannot be greater than ToDate."
                    });
                }

                /*
                 * GetMyAttendanceAsync() already resolves the
                 * currently logged-in employee.
                 *
                 * We therefore fetch the employee's attendance
                 * and calculate the report without accepting
                 * an employeeId from the client.
                 */

                var attendance =
                    await _service.GetMyAttendanceAsync(
                        fromDate,
                        toDate);

                var attendanceList =
                    attendance.ToList();

                // Same calculation as the organization report (separate present, late, absent, leave
                // and incomplete counts).
                var report =
                    EmployeeAttendanceService.BuildReport(attendanceList);

                return Ok(new
                {
                    success = true,
                    data = report
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        success = false,
                        message = ex.Message
                    });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }

        // ============================================================
        // ATTENDANCE CORRECTION REQUEST
        // EMPLOYEE / MENTOR
        // ============================================================

        [HttpPost("correction-request")]
        [Authorize(Roles = SelfServiceRoles)]
        public async Task<IActionResult> RequestCorrection(
            [FromBody] AttendanceCorrectionRequestDto dto,
            [FromServices] IOrganizationActorResolver actors,
            [FromServices] TalentSphereAPI.Services.StaffAttendance.IAttendanceCorrectionService corrections)
        {
            try
            {
                // HRMS Phase 2 (D6): the request is now stored and decided through the correction workflow.
                var actor = await actors.ResolveAsync(User, HttpContext.RequestAborted);
                var saved = await corrections.SubmitLegacyAsync(actor, dto.EmployeeAttendanceId,
                    dto.RequestedCheckIn, dto.RequestedCheckOut, dto.Reason, HttpContext.RequestAborted);

                // Step 3: the workflow notifies the reviewers only; the old institute-wide notification is no longer sent.

                return Ok(new
                {
                    success = true,
                    message =
                        "Attendance correction request submitted successfully.",
                    data = saved
                });
            }
            catch (TalentSphereAPI.Services.StaffAttendance.StaffAttendanceException ex)
            {
                return StatusCode(ex.StatusCode, new
                {
                    success = false,
                    code = ex.Code,
                    message = ex.Message,
                    details = ex.Details
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (UnauthorizedAccessException ex)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        success = false,
                        message = ex.Message
                    });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new
                {
                    success = false,
                    message = ex.Message
                });
            }
        }
    }
}