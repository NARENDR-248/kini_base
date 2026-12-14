namespace TalentSphereAPI.Services.Staff
{
    /// <summary>How one EmployeeAttendance row counts in a report.</summary>
    public enum AttendanceDayKind
    {
        /// <summary>A row with nothing recorded yet (no check-in, no HR status).</summary>
        Unrecorded,
        Present,
        Late,
        Absent,
        Leave,
        /// <summary>Checked in but not checked out, and not finalized by HR. Never a finalized day.</summary>
        Incomplete,
    }

    /// <summary>
    /// HRMS Phase 0 (B10, B11): one reading of EmployeeAttendances.Status for every report. Stored values stay as
    /// they are; older spellings ("Present", "Pending", "LateCheckout", "OnLeave") are mapped here.
    /// "LateCheckout" means the employee left late; it says nothing about arriving late, so it counts as present.
    /// No shift, scheduled-day or payable-day rule is applied here (later phases).
    /// </summary>
    public static class AttendanceDayStatus
    {
        public const string Present = "PRESENT";
        public const string Late = "LATE";
        public const string Absent = "ABSENT";
        public const string OnLeave = "ON_LEAVE";

        private static string Key(string? status) =>
            (status ?? string.Empty).Trim().Replace("-", "_").Replace(" ", "_").ToUpperInvariant();

        public static AttendanceDayKind Classify(string? status, DateTime? checkIn, DateTime? checkOut)
        {
            switch (Key(status))
            {
                case "ABSENT":
                    return AttendanceDayKind.Absent;
                case "ON_LEAVE" or "ONLEAVE" or "LEAVE":
                    return AttendanceDayKind.Leave;
                case "LATE" or "LATECHECKIN" or "LATE_CHECK_IN" or "LATE_CHECKIN":
                    return checkIn.HasValue && !checkOut.HasValue ? AttendanceDayKind.Incomplete : AttendanceDayKind.Late;
            }

            // PRESENT, LateCheckout, Pending or anything else: decided by what was actually recorded.
            if (!checkIn.HasValue)
                return Key(status) == "PRESENT" ? AttendanceDayKind.Present : AttendanceDayKind.Unrecorded;

            return checkOut.HasValue ? AttendanceDayKind.Present : AttendanceDayKind.Incomplete;
        }

        /// <summary>Status-only reading (HR dashboards that load only the status column).</summary>
        public static bool IsPresentStatus(string? status) =>
            Key(status) is "PRESENT" or "LATECHECKOUT" or "LATE_CHECKOUT";

        public static bool IsLateStatus(string? status) =>
            Key(status) is "LATE" or "LATECHECKIN" or "LATE_CHECK_IN" or "LATE_CHECKIN";
    }
}
