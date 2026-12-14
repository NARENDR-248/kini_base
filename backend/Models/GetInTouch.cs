namespace TalentSphereAPI.Models
{
    public class GetInTouch
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string MobileNumber { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Whose enquiry this is: an institute (its public website's contact form) or NULL for
        /// Kini EduHub itself (the /platform demo and contact forms). Set by the server, never the browser.
        /// Rows from before this column existed stay NULL with a NULL Source (owner unknown).
        /// </summary>
        public int? OrganizationId { get; set; }

        /// <summary>Where it came from: see <see cref="EnquirySources"/>. NULL on rows from before the column.</summary>
        public string? Source { get; set; }

        /// <summary>Where the institute is with it: see <see cref="EnquiryStatuses"/>. Existing rows became "New".</summary>
        public string Status { get; set; } = EnquiryStatuses.New;
        public DateTime? StatusUpdatedAt { get; set; }
        /// <summary>The institute user who last changed the status.</summary>
        public int? StatusUpdatedBy { get; set; }

        // ---- Phase 7D: assignment and follow-ups ----
        /// <summary>The employee responsible (same institute, active, with a login). NULL = the institute admin handles it.</summary>
        public int? AssignedEmployeeId { get; set; }
        public DateTime? AssignedAt { get; set; }
        /// <summary>"OrganizationAdmin:3" or "User:12".</summary>
        public string? AssignedBy { get; set; }
        /// <summary>Earliest pending follow-up (kept in step with the follow-ups), for the upcoming/overdue filters.</summary>
        public DateTime? NextFollowUpAt { get; set; }

        // ---- Phase 7G: conversion to an admission (through the existing guest enrollment flow) ----
        /// <summary>The course offered when staff started the admission.</summary>
        public int? ConversionCourseId { get; set; }
        public DateTime? ConversionStartedAt { get; set; }
        public string? ConversionStartedBy { get; set; }
        /// <summary>The enquirer's application (linked by email automatically, or by staff). One enquiry per application.</summary>
        public int? CourseEnrollmentId { get; set; }
        /// <summary>When that application was approved (the student account exists from then on).</summary>
        public DateTime? ConvertedAt { get; set; }
    }

    public static class EnquiryStatuses
    {
        public const string New = "New";
        public const string InProgress = "InProgress";
        public const string Resolved = "Resolved";
        public static readonly string[] All = { New, InProgress, Resolved };
    }

    public static class EnquirySources
    {
        public const string PlatformDemo = "platform-demo";
        public const string PlatformContact = "platform-contact";
        public const string InstituteSite = "institute-site";
        /// <summary>A counselor callback asked for through the institute's public AI assistant.</summary>
        public const string AiAssistant = "ai-assistant";
    }
}

