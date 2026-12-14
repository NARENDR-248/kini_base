namespace TalentSphereAPI.DTOs.Career
{
    public class CareerProjectDto
    {
        public string? Title { get; set; }
        public string? Description { get; set; }
        public List<string>? Technologies { get; set; }
        public string? Link { get; set; }
    }

    public class CareerCertificationDto
    {
        public string? Name { get; set; }
        public string? Issuer { get; set; }
        public int? Year { get; set; }
        public string? CredentialUrl { get; set; }
    }

    public class CareerGoalDto
    {
        public int? Id { get; set; }
        public string? TargetRole { get; set; }
        public string? Timeframe { get; set; }
        public string? Notes { get; set; }
        public bool IsPrimary { get; set; }
    }

    /// <summary>
    /// Body of POST and PUT /api/career/profile. It never carries a student or organization id:
    /// both come from the login token. PUT replaces the whole profile with these values.
    /// </summary>
    public class CareerProfileInput
    {
        public string? Education { get; set; }
        public string? Qualification { get; set; }
        public string? College { get; set; }
        public int? GraduationYear { get; set; }
        public decimal? ExperienceYears { get; set; }
        public string? CurrentRole { get; set; }

        public List<string>? TechnicalSkills { get; set; }
        public List<string>? ProgrammingLanguages { get; set; }
        public List<string>? Frameworks { get; set; }
        public List<string>? Tools { get; set; }

        public List<CareerProjectDto>? Projects { get; set; }
        public List<CareerCertificationDto>? Certifications { get; set; }

        public List<CareerGoalDto>? Goals { get; set; }
        public List<string>? PreferredTechnologies { get; set; }
        public List<string>? PreferredLocations { get; set; }
        public string? WorkMode { get; set; }
        public decimal? ExpectedSalaryMin { get; set; }
        public decimal? ExpectedSalaryMax { get; set; }
        public string? SalaryCurrency { get; set; }
        public List<string>? CareerInterests { get; set; }
    }

    public class CareerProfileDto
    {
        public int Id { get; set; }
        public string? Education { get; set; }
        public string? Qualification { get; set; }
        public string? College { get; set; }
        public int? GraduationYear { get; set; }
        public decimal? ExperienceYears { get; set; }
        public string? CurrentRole { get; set; }

        public List<string> TechnicalSkills { get; set; } = new();
        public List<string> ProgrammingLanguages { get; set; } = new();
        public List<string> Frameworks { get; set; } = new();
        public List<string> Tools { get; set; } = new();

        public List<CareerProjectDto> Projects { get; set; } = new();
        public List<CareerCertificationDto> Certifications { get; set; } = new();

        public List<CareerGoalDto> Goals { get; set; } = new();
        public List<string> PreferredTechnologies { get; set; } = new();
        public List<string> PreferredLocations { get; set; } = new();
        public string? WorkMode { get; set; }
        public decimal? ExpectedSalaryMin { get; set; }
        public decimal? ExpectedSalaryMax { get; set; }
        public string SalaryCurrency { get; set; } = "INR";
        public List<string> CareerInterests { get; set; } = new();

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CareerCompletionItemDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int Points { get; set; }
        public bool Done { get; set; }
    }

    public class CareerCompletionSectionDto
    {
        public string Key { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public int Earned { get; set; }
        public int Max { get; set; }
        public int Percent { get; set; }
        public List<CareerCompletionItemDto> Items { get; set; } = new();
    }

    /// <summary>GET /api/career/profile/completion: computed from the saved profile, never stored.</summary>
    public class CareerProfileCompletionDto
    {
        public bool HasProfile { get; set; }
        public int Percent { get; set; }
        public int Earned { get; set; }
        public int Max { get; set; }
        public List<CareerCompletionSectionDto> Sections { get; set; } = new();
        /// <summary>Labels of the unfinished items, highest value first (the target role first among equals).</summary>
        public List<string> NextSteps { get; set; } = new();
        public DateTime? UpdatedAt { get; set; }
    }
}
