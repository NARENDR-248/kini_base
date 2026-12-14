using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.HR;
using TalentSphereAPI.Services;
using TalentSphereAPI.Models.StaffAttendance;
using TalentSphereAPI.Services.StaffAttendance;

namespace TalentSphereAPI.Controllers
{
    [ApiController]
    [Authorize]
    // Every endpoint: the institute admin or HR of the same institute only, checked before anything is read or written.
    [StaffAttendanceAccess]
    [StaffAttendanceErrors]
    [Route("api/hr/attendance")]
    public class HrAttendanceController : ControllerBase
    {
        private readonly IHrAttendanceService _service;
        private IAttendanceMonthGate? _gate;

        public HrAttendanceController(
            IHrAttendanceService service,
            IAttendanceMonthGate? gate = null)
        {
            _service = service;
            _gate = gate;
        }

        /// <summary>Phase 2 (D5): HR's direct changes are saved with the day's new status and a change-log entry.</summary>
        private IAttendanceChangeRecorder Recorder
        {
            get
            {
                var services = HttpContext.RequestServices;
                if (services.GetService(typeof(IAttendanceChangeRecorder)) is IAttendanceChangeRecorder recorder) return recorder;
                var db = (ApplicationDbContext)services.GetService(typeof(ApplicationDbContext))!;
                var summaries = services.GetService(typeof(IAttendanceSummaryService)) as IAttendanceSummaryService
                    ?? new AttendanceSummaryService(db, new WorkCalendarService(db),
                        services.GetService(typeof(IDateTimeService)) as IDateTimeService ?? new DateTimeService());
                return new AttendanceChangeRecorder(db, summaries);
            }
        }

        /// <summary>Step 6: raw attendance inside a locked month can't be created or changed (S5).</summary>
        private IAttendanceMonthGate Gate => _gate ??=
            HttpContext.RequestServices.GetService(typeof(IAttendanceMonthGate)) as IAttendanceMonthGate
            ?? new AttendanceMonthGate((ApplicationDbContext)HttpContext.RequestServices.GetService(typeof(ApplicationDbContext))!);


        // ============================================================
        // 1. SUMMARY
        // ============================================================

        [HttpGet("summary")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetSummary()
        {
            return Ok(
                await _service.GetSummaryAsync());
        }


        // ============================================================
        // 2. OVERVIEW
        // ============================================================

        [HttpGet("overview")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetOverview(
            [FromQuery] HrAttendanceOverviewQueryDto query)
        {
            try
            {
                return Ok(
                    await _service.GetOverviewAsync(query));
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    error = new
                    {
                        code = "VALIDATION_ERROR",
                        message = ex.Message
                    }
                });
            }
        }


        // ============================================================
        // 3. DISTRIBUTION
        // ============================================================

        [HttpGet("distribution")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetDistribution(
            [FromQuery] DateOnly? date)
        {
            return Ok(
                await _service.GetDistributionAsync(date));
        }


        // ============================================================
        // 4. LIST
        // ============================================================

        [HttpGet]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetAttendance(
            [FromQuery] HrAttendanceFilterDto filter)
        {
            return Ok(
                await _service.GetAttendanceAsync(filter));
        }


        // ============================================================
        // 5. DETAIL
        // ============================================================

        [HttpGet("{attendanceId:int}")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetById(
            int attendanceId)
        {
            var result =
                await _service.GetByIdAsync(
                    attendanceId);

            if (result == null)
            {
                return NotFound(new
                {
                    error = new
                    {
                        code = "NOT_FOUND",
                        message = "Attendance record not found."
                    }
                });
            }

            return Ok(result);
        }


        // ============================================================
        // 6. MARK
        // ============================================================

        [HttpPost("mark")]
        [HasPermission("Attendance", "edit")]
        public async Task<IActionResult> MarkAttendance(
            [FromBody] HrMarkAttendanceDto dto)
        {
            var markedEmployeeId = HrAttendanceService.ParseEmployeeId(dto.EmployeeId);
            if (IsOwnEmployee(markedEmployeeId))
                return OwnRecordRefused();

            var reason = AttendanceChangeRecorder.RequireReason(dto.Reason);
            var actor = StaffAttendanceAccessAttribute.Caller(HttpContext).Actor;
            var org = actor.OrganizationId;
            await using var monthGate = await Gate.EnterAsync(org, new[] { dto.Date }, HttpContext.RequestAborted);
            if (await Gate.IsLockedAsync(org, dto.Date, HttpContext.RequestAborted))
                return MonthLockedRefused();

            try
            {
                var result =
                    await Recorder.RunAsync(actor, markedEmployeeId, dto.Date, AttendanceChangeSources.HrMark, reason,
                        () => _service.MarkAttendanceAsync(dto), HttpContext.RequestAborted);

                return CreatedAtAction(
                    nameof(GetById),
                    new
                    {
                        attendanceId =
                            result.AttendanceId
                    },
                    result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    error = new
                    {
                        code = "VALIDATION_ERROR",
                        message = ex.Message
                    }
                });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new
                {
                    error = new
                    {
                        code = "NOT_FOUND",
                        message = ex.Message
                    }
                });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new
                {
                    error = new
                    {
                        code = "CONFLICT",
                        message = ex.Message
                    }
                });
            }
        }


        // ============================================================
        // 7. CORRECT
        // ============================================================

        [HttpPut("{attendanceId:int}")]
        [HasPermission("Attendance", "edit")]
        public async Task<IActionResult> UpdateAttendance(
            int attendanceId,
            [FromBody] HrUpdateAttendanceDto dto)
        {
            var editedEmployeeId = await _service.GetAttendanceEmployeeIdAsync(attendanceId);
            if (IsOwnEmployee(editedEmployeeId))
                return OwnRecordRefused();

            var reason = AttendanceChangeRecorder.RequireReason(dto.Reason);
            var actor = StaffAttendanceAccessAttribute.Caller(HttpContext).Actor;
            var org = actor.OrganizationId;
            var date = await _service.GetAttendanceDateAsync(attendanceId);
            await using var monthGate = date is DateOnly d
                ? await Gate.EnterAsync(org, new[] { d }, HttpContext.RequestAborted)
                : null;
            if (date is DateOnly day && await Gate.IsLockedAsync(org, day, HttpContext.RequestAborted))
                return MonthLockedRefused();

            try
            {
                var result = date is DateOnly changedDay && editedEmployeeId is int changedEmployee
                    ? await Recorder.RunAsync(actor, changedEmployee, changedDay, AttendanceChangeSources.HrEdit, reason,
                        () => _service.UpdateAttendanceAsync(attendanceId, dto), HttpContext.RequestAborted)
                    : null;

                if (result == null)
                {
                    return NotFound(new
                    {
                        error = new
                        {
                            code = "NOT_FOUND",
                            message =
                                "Attendance record not found."
                        }
                    });
                }

                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new
                {
                    error = new
                    {
                        code = "VALIDATION_ERROR",
                        message = ex.Message
                    }
                });
            }
        }


        // ============================================================
        // 8. EMPLOYEE HISTORY
        // ============================================================

        [HttpGet("employee/{employeeId}")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetEmployeeHistory(
     string employeeId,
     [FromQuery] DateOnly? startDate,
     [FromQuery] DateOnly? endDate)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(employeeId))
                {
                    return BadRequest(new
                    {
                        error = new
                        {
                            code = "VALIDATION_ERROR",
                            message = "EmployeeId is required."
                        }
                    });
                }

                var normalized =
                    employeeId.Trim();

                if (normalized.StartsWith(
                        "EMP-",
                        StringComparison.OrdinalIgnoreCase))
                {
                    normalized =
                        normalized.Substring(4);
                }

                if (!int.TryParse(
                        normalized,
                        out var numericEmployeeId) ||
                    numericEmployeeId <= 0)
                {
                    return BadRequest(new
                    {
                        error = new
                        {
                            code = "VALIDATION_ERROR",
                            message = "Invalid employeeId."
                        }
                    });
                }

                return Ok(
                    await _service.GetEmployeeHistoryAsync(
                        numericEmployeeId,
                        startDate,
                        endDate));
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new
                {
                    error = new
                    {
                        code = "NOT_FOUND",
                        message = ex.Message
                    }
                });
            }
        }

        // ============================================================
        // 9. EXPORT
        // ============================================================

        [HttpGet("export")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> Export(
            [FromQuery] HrAttendanceFilterDto filter)
        {
            var file =
                await _service.ExportAsync(filter);

            return File(
                file,
                "text/csv",
                $"Attendance_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv");
        }


        // ============================================================
        // 10. FILTERS
        // ============================================================

        [HttpGet("filters")]
        [HasPermission("Attendance", "view")]
        public async Task<IActionResult> GetFilters()
        {
            return Ok(
                await _service.GetFiltersAsync());
        }

        // ============================================================
        // OWN RECORD
        // Nobody creates or changes their own attendance here; self check-in and check-out stay in EmployeeAttendance.
        // ============================================================

        private bool IsOwnEmployee(int? employeeId) =>
            employeeId is int id && id > 0 &&
            StaffAttendanceAccessAttribute.Caller(HttpContext).EmployeeId == id;

        private ObjectResult MonthLockedRefused() =>
            StatusCode(409, new
            {
                success = false,
                code = "MONTH_LOCKED",
                message = AttendanceSummaryService.LockedMessage
            });

        private ObjectResult OwnRecordRefused() =>
            StatusCode(403, new
            {
                success = false,
                code = "OWN_RECORD",
                message = StaffAttendanceAccess.OwnRecordMessage
            });
    }
}
