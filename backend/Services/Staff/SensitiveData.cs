namespace TalentSphereAPI.Services.Staff
{
    /// <summary>
    /// HRMS Phase 0 (B8): Aadhaar, PAN, bank account, UAN and PF numbers are masked in every response and PDF
    /// unless full values are explicitly requested by the employee themself or by someone holding the
    /// "EmployeeSensitiveData" permission (organization admins hold every permission). EmployeeProfile Edit
    /// alone does not reveal them. A masked value sent back by a form never replaces the stored value.
    /// These values must never be written to logs or notifications.
    /// </summary>
    public static class SensitiveData
    {
        public const string PermissionModule = "EmployeeSensitiveData";
        public const string ViewPolicy = "Permission:" + PermissionModule + ":view";

        public const char MaskChar = '*';

        /// <summary>All but the last four characters replaced; short values fully masked.</summary>
        public static string? Mask(string? value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            var v = value.Trim();
            if (v.Length <= 4) return new string(MaskChar, v.Length);
            return new string(MaskChar, v.Length - 4) + v[^4..];
        }

        /// <summary>A value produced by <see cref="Mask"/> (real identifiers never contain '*').</summary>
        public static bool IsMasked(string? value) =>
            !string.IsNullOrEmpty(value) && value.Contains(MaskChar);

        /// <summary>The value to store: a masked echo keeps the stored value; otherwise the new value (blank clears).</summary>
        public static string? Resolve(string? incoming, string? stored)
        {
            if (IsMasked(incoming)) return stored;
            return string.IsNullOrWhiteSpace(incoming) ? null : incoming.Trim();
        }

        public static string? Show(string? value, bool reveal) => reveal ? value : Mask(value);
    }
}
