using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models
{
    public class EmployeeAttendance : BaseEntity
    {
        [Key]
        public int EmployeeAttendanceId { get; set; }

        // Organization / Tenant
        public int OrganizationId { get; set; }

        public Organization Organization { get; set; } = null!;

        // Employee
        public int EmployeeId { get; set; }

        public Employee Employee { get; set; } = null!;

        // Attendance Date
        public DateOnly AttendanceDate { get; set; }

        // Check In / Check Out
        public DateTime? CheckIn { get; set; }

        public DateTime? CheckOut { get; set; }

        // Working Hours
        public decimal WorkingHours { get; set; }

        // Attendance Status
        public string Status { get; set; } = "Pending";

        // Late Checkout
        public bool IsLateCheckout { get; set; }

        // Remarks
        public string? Remarks { get; set; }

        // HRMS Phase 1 (D1): the shift in effect at check-in.
        public int? ShiftId { get; set; }

        // HRMS Phase 1 (D8): device and network of each punch.
        public int? CheckInDeviceId { get; set; }
        public int? CheckOutDeviceId { get; set; }
        public string? CheckInIp { get; set; }
        public string? CheckOutIp { get; set; }

        // HRMS Phase 2 (D3): the punches as first recorded, kept the first time an approved correction changes this row
        // and never overwritten afterwards. Null on rows that were never corrected.
        public DateTime? OriginalCheckIn { get; set; }
        public DateTime? OriginalCheckOut { get; set; }

        /// <summary>Phase 2: how the row's current values came about. See <see cref="AttendanceRecordSources"/>.</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(20)]
        public string Source { get; set; } = AttendanceRecordSources.Punch;
    }

    public static class AttendanceRecordSources
    {
        public const string Punch = "Punch";
        public const string Correction = "Correction";
    }
}