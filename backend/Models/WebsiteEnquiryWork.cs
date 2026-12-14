namespace TalentSphereAPI.Models
{
    /// <summary>Phase 7D: a follow-up scheduled on a website enquiry.</summary>
    public class WebsiteEnquiryFollowUp
    {
        public int Id { get; set; }
        public int EnquiryId { get; set; }
        public int OrganizationId { get; set; }
        public DateTime DueAt { get; set; }
        public string Note { get; set; } = string.Empty;
        /// <summary>"Pending", "Done" or "Cancelled".</summary>
        public string Status { get; set; } = "Pending";
        public string? Outcome { get; set; }
        public DateTime CreatedAt { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public string? CreatedByName { get; set; }
        public DateTime? ClosedAt { get; set; }
        public string? ClosedBy { get; set; }
        public string? ClosedByName { get; set; }
    }

    /// <summary>Phase 7D: one change on a website enquiry (status, assignment, follow-up), with who did it and when.</summary>
    public class WebsiteEnquiryActivity
    {
        public long Id { get; set; }
        public int EnquiryId { get; set; }
        public int OrganizationId { get; set; }
        /// <summary>See <see cref="WebsiteEnquiryActivityTypes"/>.</summary>
        public string Type { get; set; } = string.Empty;
        public string? FromValue { get; set; }
        public string? ToValue { get; set; }
        public string? Note { get; set; }
        /// <summary>"OrganizationAdmin:3" or "User:12".</summary>
        public string Actor { get; set; } = string.Empty;
        /// <summary>Name at the time, so the history still reads correctly if the person later leaves.</summary>
        public string? ActorName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public static class WebsiteEnquiryActivityTypes
    {
        public const string StatusChanged = "StatusChanged";
        public const string Assigned = "Assigned";
        public const string Unassigned = "Unassigned";
        public const string FollowUpScheduled = "FollowUpScheduled";
        public const string FollowUpDone = "FollowUpDone";
        public const string FollowUpCancelled = "FollowUpCancelled";
    }
}
