namespace TalentSphereAPI.Models
{
    /// <summary>Stored as text in Organizations.Status.</summary>
    public enum OrganizationStatus
    {
        /// <summary>Registered on the website; waiting for Super Admin review.</summary>
        PendingApproval,

        /// <summary>Approved and operating.</summary>
        Active,

        /// <summary>Access blocked by the Super Admin; all data kept.</summary>
        Suspended,

        /// <summary>Application declined.</summary>
        Rejected,

        /// <summary>Closed down by the Super Admin; hidden from default lists, all data kept.</summary>
        Archived
    }
}
