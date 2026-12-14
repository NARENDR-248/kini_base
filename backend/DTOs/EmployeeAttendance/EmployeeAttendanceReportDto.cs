namespace TalentSphereAPI.DTOs.EmployeeAttendance
{
    public class EmployeeAttendanceReportDto
    {
        public int EmployeeId { get; set; }

        public string EmployeeName { get; set; } = string.Empty;

        /// <summary>
        /// Kept for existing screens: the number of attendance rows recorded in the range (same as
        /// <see cref="TotalRecordedDays"/>). It is NOT a count of scheduled or payable working days.
        /// </summary>
        public int TotalWorkingDays { get; set; }

        public decimal TotalWorkingHours { get; set; }

        /// <summary>Average hours over completed days (checked in and out); incomplete days are excluded.</summary>
        public decimal AverageWorkingHours { get; set; }

        // HRMS Phase 0 (B11): each day counted once, by what was recorded. Scheduled and payable days come later.
        public int PresentDays { get; set; }

        public int LateDays { get; set; }

        public int AbsentDays { get; set; }

        public int LeaveDays { get; set; }

        /// <summary>Checked in but never checked out (and not finalized by HR). Never a finalized day.</summary>
        public int IncompleteDays { get; set; }

        /// <summary>Present + late. Days the employee attended; not the same as working or payable days.</summary>
        public int AttendedDays { get; set; }

        public int TotalRecordedDays { get; set; }
    }
}