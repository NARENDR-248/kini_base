namespace TalentSphereAPI.DTOs.StaffAttendance
{
    // HRMS Phase 1, Step 3: shift, work-calendar and policy configuration. Times are "HH:mm" and dates "yyyy-MM-dd",
    // both in the institute's local time; the server parses them strictly.

    public class ShiftDto
    {
        public int ShiftId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string StartTime { get; set; } = string.Empty;
        public string EndTime { get; set; } = string.Empty;
        public int BreakMinutes { get; set; }
        public int GraceMinutes { get; set; }
        public int EarlyLeaveMinutes { get; set; }
        public int HalfDayMinMinutes { get; set; }
        public int FullDayMinMinutes { get; set; }
        public int ScheduledMinutes { get; set; }
        public bool CrossesMidnight { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActive { get; set; }
        public int CurrentAssignees { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }

    public class SaveShiftDto
    {
        public string? Name { get; set; }
        public string? StartTime { get; set; }
        public string? EndTime { get; set; }
        public int BreakMinutes { get; set; }
        public int GraceMinutes { get; set; } = 10;
        public int EarlyLeaveMinutes { get; set; } = 10;
        public int HalfDayMinMinutes { get; set; } = 240;
        public int FullDayMinMinutes { get; set; } = 420;
        public bool CrossesMidnight { get; set; }
    }

    public class ShiftAssignmentDto
    {
        public int ShiftAssignmentId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public int ShiftId { get; set; }
        public string ShiftName { get; set; } = string.Empty;
        public string EffectiveFrom { get; set; } = string.Empty;
        public string? EffectiveTo { get; set; }
        public string? AssignedBy { get; set; }
        public DateTime AssignedAtUtc { get; set; }
    }

    /// <summary>Assigns one shift (or weekly-off policy) to one or more employees from a date, optionally to a date.</summary>
    public class CreateAssignmentDto
    {
        public List<int> EmployeeIds { get; set; } = new();
        public int ShiftId { get; set; }
        public int WeeklyOffPolicyId { get; set; }
        public string? EffectiveFrom { get; set; }
        public string? EffectiveTo { get; set; }
    }

    public class AssignmentResultDto
    {
        public int Created { get; set; }
        /// <summary>Staff whose open-ended earlier assignment was ended the day before the new one (and, for a dated change, resumes the day after it).</summary>
        public List<string> ClosedPrevious { get; set; } = new();
    }

    public class HolidayDto
    {
        public int HolidayId { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Weekday { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string? CreatedBy { get; set; }
    }

    public class SaveHolidayDto
    {
        public string? Date { get; set; }
        public string? Name { get; set; }
        public string? Type { get; set; }
        public int? DepartmentId { get; set; }
    }

    public class ImportHolidaysDto
    {
        public List<SaveHolidayDto> Rows { get; set; } = new();
    }

    public class WeeklyOffRuleDto
    {
        public string Day { get; set; } = string.Empty;
        /// <summary>Which occurrences in the month (1–5); empty means every week.</summary>
        public List<int>? Weeks { get; set; }
    }

    public class WeeklyOffPolicyDto
    {
        public int WeeklyOffPolicyId { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<WeeklyOffRuleDto> Rules { get; set; } = new();
        public string Description { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
        public int CurrentAssignees { get; set; }
        public string? UpdatedBy { get; set; }
    }

    public class SaveWeeklyOffPolicyDto
    {
        public string? Name { get; set; }
        public List<WeeklyOffRuleDto> Rules { get; set; } = new();
    }

    public class EmployeeWeeklyOffDto
    {
        public int EmployeeWeeklyOffId { get; set; }
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public int WeeklyOffPolicyId { get; set; }
        public string PolicyName { get; set; } = string.Empty;
        public string EffectiveFrom { get; set; } = string.Empty;
        public string? EffectiveTo { get; set; }
    }

    public class AttendancePolicyDto
    {
        public int MissedCheckoutGraceMinutes { get; set; }
        public int? LatesPerHalfDay { get; set; }
        public bool IncompleteIsPayable { get; set; }
        public bool HolidayPaid { get; set; }
        public bool WeeklyOffPaid { get; set; }
        public bool SandwichRule { get; set; }
        // D8 staff security switches (admin only, like the rest of the policy).
        public bool RequireApprovedDevice { get; set; }
        public bool SingleStaffSession { get; set; }
        public List<string> CheckInIpAllowList { get; set; } = new();
        /// <summary>Step 5: yyyy-MM-dd from which daily statuses are stored; null = automatic processing off.</summary>
        public string? DailyProcessingFrom { get; set; }
        /// <summary>The caller's own address as the server sees it (set by the controller).</summary>
        public string? CurrentIp { get; set; }
        public bool IsSaved { get; set; }
        public bool CanEdit { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime? UpdatedAtUtc { get; set; }
    }

    public class SaveAttendancePolicyDto
    {
        public int MissedCheckoutGraceMinutes { get; set; } = 120;
        public int? LatesPerHalfDay { get; set; }
        public bool IncompleteIsPayable { get; set; }
        public bool HolidayPaid { get; set; } = true;
        public bool WeeklyOffPaid { get; set; } = true;
        public bool SandwichRule { get; set; }
        // D8. Null keeps the saved value, so a client that does not know these switches never changes them.
        public bool? RequireApprovedDevice { get; set; }
        public bool? SingleStaffSession { get; set; }
        public List<string>? CheckInIpAllowList { get; set; }
        /// <summary>Step 5. Null keeps the saved value; "" turns processing off; "yyyy-MM-dd" (today or later) turns it on.</summary>
        public string? DailyProcessingFrom { get; set; }
    }

    public class SetupEmployeeDto
    {
        public int EmployeeId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string AttendanceMode { get; set; } = string.Empty;
        public string? JoiningDate { get; set; }
        public string? ExitDate { get; set; }
        /// <summary>Today's shift; IsDefaultShift is true when it comes from the institute default rather than an assignment.</summary>
        public string? ShiftName { get; set; }
        public bool IsDefaultShift { get; set; }
        public string? WeeklyOffName { get; set; }
        public bool IsDefaultWeeklyOff { get; set; }
    }

    public class DepartmentOptionDto
    {
        public int DepartmentId { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class SetupOverviewDto
    {
        public int ActiveShifts { get; set; }
        public string? DefaultShift { get; set; }
        public int HolidaysThisYear { get; set; }
        public string? DefaultWeeklyOff { get; set; }
        public int Staff { get; set; }
        public int StaffOnDefaultShift { get; set; }
        public bool PolicySaved { get; set; }
        public bool CanEditPolicy { get; set; }
        public List<DepartmentOptionDto> Departments { get; set; } = new();
    }

    /// <summary>One day of an employee's work calendar: what the rules engine will be given for that date.</summary>
    public class WorkCalendarDayDto
    {
        public string Date { get; set; } = string.Empty;
        public string Weekday { get; set; } = string.Empty;
        public bool Employed { get; set; }
        public string? Holiday { get; set; }
        public bool IsWeeklyOff { get; set; }
        public bool IsScheduled { get; set; }
        public string? ShiftName { get; set; }
        public string? ShiftTime { get; set; }
        public int ScheduledMinutes { get; set; }
    }

    public class WorkCalendarDto
    {
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;
        public string AttendanceMode { get; set; } = string.Empty;
        public int Year { get; set; }
        public int Month { get; set; }
        public int ScheduledDays { get; set; }
        public int Holidays { get; set; }
        public int WeeklyOffs { get; set; }
        public List<WorkCalendarDayDto> Days { get; set; } = new();
    }
}
