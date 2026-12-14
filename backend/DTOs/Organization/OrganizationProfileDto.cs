using TalentSphereAPI.Models;

namespace TalentSphereAPI.DTOs.Organization
{
    /// <summary>Organization as returned by the API. Never includes password or token hashes.</summary>
    public class OrganizationProfileDto
    {
        public int OrganizationId { get; set; }
        public string OrganizationName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Industry { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Website { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; }
        public string? LogoUrl { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? StatusReason { get; set; }
        public DateTime? StatusChangedAt { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? OwnerName { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? Address { get; set; }
        public string? GstNumber { get; set; }
        public bool HasGoogleSignIn { get; set; }
        public string? OrganizationCode { get; set; }
        public string? OrganizationType { get; set; }
        public string? Description { get; set; }
        public string? AlternatePhone { get; set; }
        public string? PinCode { get; set; }
        public string TimeZone { get; set; } = "Asia/Kolkata";
        public string Currency { get; set; } = "INR";
        public DateTime? ArchivedAt { get; set; }
        /// <summary>Legacy (pre-subscription, full access) or Enforced.</summary>
        public string SubscriptionPolicy { get; set; } = "Enforced";

        public static OrganizationProfileDto From(Models.Organization o) => new()
        {
            OrganizationId = o.OrganizationId,
            OrganizationName = o.OrganizationName,
            Email = o.Email,
            Phone = o.Phone,
            Industry = o.Industry,
            Country = o.Country,
            Website = o.Website,
            CreatedDate = o.CreatedDate,
            LogoUrl = o.LogoUrl,
            Status = o.Status.ToString(),
            StatusReason = o.StatusReason,
            StatusChangedAt = o.StatusChangedAt,
            ApprovedAt = o.ApprovedAt,
            OwnerName = o.OwnerName,
            City = o.City,
            State = o.State,
            Address = o.Address,
            GstNumber = o.GstNumber,
            HasGoogleSignIn = !string.IsNullOrEmpty(o.GoogleSubjectId),
            OrganizationCode = o.OrganizationCode,
            OrganizationType = o.OrganizationType,
            Description = o.Description,
            AlternatePhone = o.AlternatePhone,
            PinCode = o.PinCode,
            TimeZone = o.TimeZone,
            Currency = o.Currency,
            ArchivedAt = o.ArchivedAt,
            SubscriptionPolicy = o.SubscriptionPolicy.ToString()
        };
    }
}
