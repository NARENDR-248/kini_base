using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.DTOs.StaffAttendance;
using TalentSphereAPI.Services;
using TalentSphereAPI.Services.StaffAttendance;

namespace TalentSphereAPI.Controllers
{
    /// <summary>
    /// HRMS Phase 1, Step 3: shift master and assignments, holidays and weekly offs, and the institute attendance policy.
    /// The institute comes from the caller's account, never from the request. Viewing needs Shifts:view and changing needs
    /// Shifts:add/edit/delete (the institute admin always passes); saving the policy is limited to the institute admin.
    /// </summary>
    [ApiController]
    [Authorize]
    [StaffAttendanceErrors]
    [Route("api/hr")]
    public class AttendanceSetupController : ControllerBase
    {
        private readonly IOrganizationActorResolver _actors;
        private readonly IAttendanceSetupService _setup;

        private readonly IStaffDeviceAdminService? _devices;

        public AttendanceSetupController(IOrganizationActorResolver actors, IAttendanceSetupService setup, IStaffDeviceAdminService? devices = null)
        {
            _devices = devices;
            _actors = actors;
            _setup = setup;
        }

        private CancellationToken Ct => HttpContext.RequestAborted;
        private Task<OrganizationActor> ActorAsync() => _actors.ResolveAsync(User, Ct);
        private static OkObjectResult Data(object? data, string? message = null) => new(new { success = true, message, data });

        // ---------------------------------------------------------------- overview

        [HttpGet("attendance-setup/overview")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> Overview() => Data(await _setup.GetOverviewAsync(await ActorAsync(), Ct));

        [HttpGet("attendance-setup/employees")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> Employees() => Data(await _setup.GetEmployeesAsync(await ActorAsync(), Ct));

        /// <summary>One employee's month as the rules will see it: employment, holidays, weekly offs and shift per day.</summary>
        [HttpGet("attendance-setup/calendar")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> Calendar([FromQuery] int employeeId, [FromQuery] int year, [FromQuery] int month) =>
            Data(await _setup.GetWorkCalendarAsync(await ActorAsync(), employeeId, year, month, Ct));

        // ---------------------------------------------------------------- staff devices (D8)

        [HttpGet("staff-devices")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> StaffDevices([FromQuery] string? status) =>
            Data(await Devices.ListAsync(await ActorAsync(), status, Ct));

        [HttpPost("staff-devices/{id:int}/approve")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> ApproveStaffDevice(int id) =>
            Data(await Devices.ApproveAsync(await ActorAsync(), id, Ct), "Device approved.");

        [HttpPost("staff-devices/{id:int}/revoke")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> RevokeStaffDevice(int id) =>
            Data(await Devices.RevokeAsync(await ActorAsync(), id, Ct), "Device revoked.");

        private IStaffDeviceAdminService Devices => _devices ?? throw new InvalidOperationException("Staff device service is not registered.");

        // ---------------------------------------------------------------- shifts

        [HttpGet("shifts")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> Shifts([FromQuery] bool includeInactive = false) =>
            Data(await _setup.GetShiftsAsync(await ActorAsync(), includeInactive, Ct));

        [HttpPost("shifts")]
        [HasPermission("Shifts", "Add")]
        public async Task<IActionResult> CreateShift([FromBody] SaveShiftDto dto) =>
            Data(await _setup.CreateShiftAsync(await ActorAsync(), dto, Ct), "Shift created.");

        [HttpPut("shifts/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> UpdateShift(int id, [FromBody] SaveShiftDto dto) =>
            Data(await _setup.UpdateShiftAsync(await ActorAsync(), id, dto, Ct), "Shift saved.");

        [HttpPost("shifts/{id:int}/default")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> SetDefaultShift(int id) =>
            Data(await _setup.SetDefaultShiftAsync(await ActorAsync(), id, Ct), "Default shift changed.");

        [HttpDelete("shifts/{id:int}")]
        [HasPermission("Shifts", "Delete")]
        public async Task<IActionResult> DeleteShift(int id)
        {
            var message = await _setup.DeleteShiftAsync(await ActorAsync(), id, Ct);
            return Data(null, message);
        }

        // ---------------------------------------------------------------- shift assignments

        [HttpGet("shift-assignments")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> ShiftAssignments([FromQuery] int? employeeId) =>
            Data(await _setup.GetShiftAssignmentsAsync(await ActorAsync(), employeeId, Ct));

        [HttpPost("shift-assignments")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> AssignShift([FromBody] CreateAssignmentDto dto) =>
            Data(await _setup.AssignShiftAsync(await ActorAsync(), dto, Ct), "Shift assigned.");

        [HttpDelete("shift-assignments/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> DeleteShiftAssignment(int id)
        {
            await _setup.DeleteShiftAssignmentAsync(await ActorAsync(), id, Ct);
            return Data(null, "Assignment removed.");
        }

        // ---------------------------------------------------------------- holidays

        [HttpGet("holidays")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> Holidays([FromQuery] int year) =>
            Data(await _setup.GetHolidaysAsync(await ActorAsync(), year, Ct));

        [HttpPost("holidays")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> CreateHoliday([FromBody] SaveHolidayDto dto) =>
            Data(await _setup.CreateHolidayAsync(await ActorAsync(), dto, Ct), "Holiday added.");

        [HttpPost("holidays/import")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> ImportHolidays([FromBody] ImportHolidaysDto dto)
        {
            var count = await _setup.ImportHolidaysAsync(await ActorAsync(), dto, Ct);
            return Data(new { imported = count }, $"{count} holidays imported.");
        }

        [HttpPut("holidays/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> UpdateHoliday(int id, [FromBody] SaveHolidayDto dto) =>
            Data(await _setup.UpdateHolidayAsync(await ActorAsync(), id, dto, Ct), "Holiday saved.");

        [HttpDelete("holidays/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> DeleteHoliday(int id)
        {
            await _setup.DeleteHolidayAsync(await ActorAsync(), id, Ct);
            return Data(null, "Holiday removed.");
        }

        // ---------------------------------------------------------------- weekly offs

        [HttpGet("weekly-offs")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> WeeklyOffs() => Data(await _setup.GetWeeklyOffPoliciesAsync(await ActorAsync(), Ct));

        [HttpPost("weekly-offs")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> CreateWeeklyOff([FromBody] SaveWeeklyOffPolicyDto dto) =>
            Data(await _setup.CreateWeeklyOffPolicyAsync(await ActorAsync(), dto, Ct), "Weekly-off pattern created.");

        [HttpPut("weekly-offs/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> UpdateWeeklyOff(int id, [FromBody] SaveWeeklyOffPolicyDto dto) =>
            Data(await _setup.UpdateWeeklyOffPolicyAsync(await ActorAsync(), id, dto, Ct), "Weekly-off pattern saved.");

        [HttpPost("weekly-offs/{id:int}/default")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> SetDefaultWeeklyOff(int id) =>
            Data(await _setup.SetDefaultWeeklyOffPolicyAsync(await ActorAsync(), id, Ct), "Default weekly off changed.");

        [HttpDelete("weekly-offs/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> DeleteWeeklyOff(int id)
        {
            await _setup.DeleteWeeklyOffPolicyAsync(await ActorAsync(), id, Ct);
            return Data(null, "Weekly-off pattern deleted.");
        }

        [HttpGet("weekly-offs/assignments")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> WeeklyOffAssignments([FromQuery] int? employeeId) =>
            Data(await _setup.GetEmployeeWeeklyOffsAsync(await ActorAsync(), employeeId, Ct));

        [HttpPost("weekly-offs/assignments")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> AssignWeeklyOff([FromBody] CreateAssignmentDto dto) =>
            Data(await _setup.AssignWeeklyOffAsync(await ActorAsync(), dto, Ct), "Weekly-off pattern assigned.");

        [HttpDelete("weekly-offs/assignments/{id:int}")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> DeleteWeeklyOffAssignment(int id)
        {
            await _setup.DeleteEmployeeWeeklyOffAsync(await ActorAsync(), id, Ct);
            return Data(null, "Assignment removed.");
        }

        // ---------------------------------------------------------------- policy

        [HttpGet("attendance-policy")]
        [HasPermission("Shifts", "View")]
        public async Task<IActionResult> Policy() => Data(WithCaller(await _setup.GetPolicyAsync(await ActorAsync(), Ct)));

        /// <summary>Institute admin only; the service refuses everyone else even with Shifts:edit.</summary>
        [HttpPut("attendance-policy")]
        [HasPermission("Shifts", "Edit")]
        public async Task<IActionResult> SavePolicy([FromBody] SaveAttendancePolicyDto dto) =>
            Data(WithCaller(await _setup.SavePolicyAsync(await ActorAsync(), dto, Ct)), "Attendance policy saved.");

        /// <summary>The address this request came from, so the admin can add the office network to the check-in list.</summary>
        private AttendancePolicyDto WithCaller(AttendancePolicyDto dto)
        {
            var ip = HttpContext?.Connection.RemoteIpAddress;
            dto.CurrentIp = ip == null ? null : IpAllowList.Normalize(ip).ToString();
            return dto;
        }
    }
}
