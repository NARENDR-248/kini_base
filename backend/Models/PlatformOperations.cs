namespace TalentSphereAPI.Models
{
    // =====================================================================
    // Super Admin Phase 6: platform support tickets, announcements,
    // notification preferences, email outbox and platform settings.
    //
    // Not to be confused with organization-internal HR tickets (feature
    // hr.tickets) or HR announcements (HrAnnouncements), which stay as they are.
    // =====================================================================

    public enum SupportTicketStatus { Open, Assigned, InProgress, WaitingForOrganization, Resolved, Closed, Reopened }

    public enum SupportTicketPriority { Low, Medium, High, Critical }

    public enum SupportAuthorType { Organization, Platform, System }

    /// <summary>An organization's request for help from Kini EduHub staff.</summary>
    public class PlatformSupportTicket
    {
        public int TicketId { get; set; }

        /// <summary>SUP-{yyyy}-{TicketId:D6}; set in the same transaction as the insert.</summary>
        public string? TicketNumber { get; set; }

        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        /// <summary>Who opened it: "OrganizationAdmin" (id = OrganizationId) or "Platform" (SuperAdminId).</summary>
        public string CreatedByType { get; set; } = "OrganizationAdmin";
        public int? CreatedById { get; set; }
        public string? CreatedByName { get; set; }
        public string ContactEmail { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? RelatedModule { get; set; }
        public SupportTicketPriority Priority { get; set; } = SupportTicketPriority.Medium;
        public SupportTicketStatus Status { get; set; } = SupportTicketStatus.Open;

        public int? AssignedToSuperAdminId { get; set; }
        public SuperAdmin? AssignedTo { get; set; }

        // ---- SLA (all UTC). Due dates already include business hours and pauses. ----
        public DateTime? FirstResponseDueAt { get; set; }
        public DateTime? FirstResponseAt { get; set; }
        public DateTime? ResolutionDueAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public DateTime? ClosedAt { get; set; }

        /// <summary>Set while the ticket waits for the organization; the SLA clock is paused.</summary>
        public DateTime? SlaPausedAt { get; set; }

        /// <summary>Total paused wall-clock seconds (information; due dates are shifted when a pause ends).</summary>
        public long SlaPausedSeconds { get; set; }

        public int ReopenCount { get; set; }
        public DateTime LastActivityAt { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }

    public class PlatformSupportMessage
    {
        public long MessageId { get; set; }
        public int TicketId { get; set; }
        public PlatformSupportTicket? Ticket { get; set; }
        public SupportAuthorType AuthorType { get; set; }
        public int? AuthorId { get; set; }
        public string? AuthorName { get; set; }
        public string Body { get; set; } = string.Empty;

        /// <summary>Internal notes are visible to platform staff only; never returned to organizations.</summary>
        public bool IsInternal { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    public class PlatformSupportAttachment
    {
        public long AttachmentId { get; set; }
        public int TicketId { get; set; }
        public PlatformSupportTicket? Ticket { get; set; }
        public long? MessageId { get; set; }
        public PlatformSupportMessage? Message { get; set; }
        public bool IsInternal { get; set; }

        /// <summary>Path relative to the private storage root. Never sent to the browser.</summary>
        public string StoragePath { get; set; } = string.Empty;

        public string OriginalFileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public string Sha256 { get; set; } = string.Empty;
        public SupportAuthorType UploadedByType { get; set; }
        public int? UploadedById { get; set; }

        /// <summary>NotScanned until a malware scanner is configured (Phase 7).</summary>
        public string ScanStatus { get; set; } = "NotScanned";

        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Append-only trail of ticket changes.</summary>
    public class PlatformSupportTicketHistory
    {
        public long HistoryId { get; set; }
        public int TicketId { get; set; }
        public PlatformSupportTicket? Ticket { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? FromValue { get; set; }
        public string? ToValue { get; set; }
        public SupportAuthorType ActorType { get; set; }
        public int? ActorId { get; set; }
        public string? ActorName { get; set; }
        public string? Note { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Configurable targets per priority. Defaults are proposals, not service commitments.</summary>
    public class PlatformSupportSlaPolicy
    {
        public SupportTicketPriority Priority { get; set; }
        public int FirstResponseMinutes { get; set; }
        public int ResolutionMinutes { get; set; }

        /// <summary>When true the clock runs 24x7 for this priority instead of business hours.</summary>
        public bool RoundTheClock { get; set; }

        public bool IsActive { get; set; } = true;
        public DateTime UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
    }

    // ---------------------------------------------------------------------
    // Announcements
    // ---------------------------------------------------------------------

    public enum AnnouncementStatus { Draft, Scheduled, Published, Unpublished, Archived }

    public enum AnnouncementScope { All, Organizations, Plans }

    public class PlatformAnnouncement
    {
        public int AnnouncementId { get; set; }
        public string Title { get; set; } = string.Empty;

        /// <summary>Plain text (line breaks kept). Never rendered as HTML.</summary>
        public string Body { get; set; } = string.Empty;

        public string Type { get; set; } = "GeneralInformation";
        public string Priority { get; set; } = "Normal";
        public AnnouncementScope TargetScope { get; set; } = AnnouncementScope.All;

        /// <summary>JSON array of audience codes: OrganizationAdmins, Mentors, Employees, HR, Students, PlatformStaff.</summary>
        public string AudienceJson { get; set; } = "[]";

        public AnnouncementStatus Status { get; set; } = AnnouncementStatus.Draft;
        public DateTime? PublishAt { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public DateTime? PublishedAt { get; set; }

        /// <summary>Set once in-app notifications were created; prevents duplicates.</summary>
        public DateTime? NotifiedAt { get; set; }

        public string? AttachmentPath { get; set; }
        public string? AttachmentName { get; set; }
        public string? AttachmentType { get; set; }

        public int? CreatedBy { get; set; }
        public int? UpdatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");

        public List<PlatformAnnouncementTarget> Targets { get; set; } = new();
    }

    public class PlatformAnnouncementTarget
    {
        public int AnnouncementId { get; set; }
        public PlatformAnnouncement? Announcement { get; set; }

        /// <summary>"Organization" or "Plan".</summary>
        public string TargetType { get; set; } = string.Empty;

        public int TargetId { get; set; }
    }

    public class PlatformAnnouncementRead
    {
        public int AnnouncementId { get; set; }
        public PlatformAnnouncement? Announcement { get; set; }

        /// <summary>SuperAdmin, OrganizationAdmin, User (Users.UserId) or Student.</summary>
        public string ReaderType { get; set; } = string.Empty;

        public int ReaderId { get; set; }
        public DateTime ReadAt { get; set; }
    }

    // ---------------------------------------------------------------------
    // Notifications, email outbox and settings
    // ---------------------------------------------------------------------

    public class PlatformNotificationPreference
    {
        /// <summary>SuperAdmin or OrganizationAdmin.</summary>
        public string RecipientType { get; set; } = string.Empty;

        public int RecipientId { get; set; }

        /// <summary>A NotificationType name.</summary>
        public string NotificationType { get; set; } = string.Empty;

        public bool InApp { get; set; } = true;
        public bool Email { get; set; } = true;
        public DateTime UpdatedAt { get; set; }
    }

    public enum OutboxStatus { Pending, Sent, Failed }

    /// <summary>Queued email; sent by a background worker with retries. DedupKey prevents duplicates.</summary>
    public class PlatformEmailOutbox
    {
        public long Id { get; set; }
        public string ToEmail { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string HtmlBody { get; set; } = string.Empty;
        public string DedupKey { get; set; } = string.Empty;
        public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
        public int Attempts { get; set; }
        public DateTime NextAttemptAt { get; set; }

        /// <summary>Exception type only; never message bodies, credentials or tokens.</summary>
        public string? LastError { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? SentAt { get; set; }
    }

    /// <summary>Platform-wide settings sections stored as JSON. Never holds secrets.</summary>
    public class PlatformSetting
    {
        public string Key { get; set; } = string.Empty;
        public string ValueJson { get; set; } = "{}";
        public DateTime UpdatedAt { get; set; }
        public int? UpdatedBy { get; set; }
        public string ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString("N");
    }
}
