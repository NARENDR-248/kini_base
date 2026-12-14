namespace TalentSphereAPI.Models
{
    /// <summary>
    /// AI Career Intelligence, Phase 1: a student's career profile (education, skills, projects,
    /// certifications and job preferences). One row per student (unique StudentId); the student and the
    /// organization always come from the student's login token, never from the request.
    /// List values (skills, projects, certifications, preferences) are stored as JSON text.
    /// </summary>
    public class CareerProfile
    {
        public int CareerProfileId { get; set; }

        public int StudentId { get; set; }
        public Student? Student { get; set; }

        /// <summary>The student's institute, copied from the token for tenant-scoped queries.</summary>
        public int OrganizationId { get; set; }
        public Organization? Organization { get; set; }

        // Education
        public string? Education { get; set; }
        public string? Qualification { get; set; }
        public string? College { get; set; }
        public int? GraduationYear { get; set; }

        // Experience. NULL = not answered; 0 = fresher.
        public decimal? ExperienceYears { get; set; }
        public string? CurrentRole { get; set; }

        // Skills (JSON string arrays)
        public string TechnicalSkillsJson { get; set; } = "[]";
        public string ProgrammingLanguagesJson { get; set; } = "[]";
        public string FrameworksJson { get; set; } = "[]";
        public string ToolsJson { get; set; } = "[]";

        // Work (JSON object arrays)
        public string ProjectsJson { get; set; } = "[]";
        public string CertificationsJson { get; set; } = "[]";

        // Career preferences
        public string PreferredTechnologiesJson { get; set; } = "[]";
        public string PreferredLocationsJson { get; set; } = "[]";
        /// <summary>Remote, Onsite, Hybrid or Flexible; NULL = not answered.</summary>
        public string? WorkMode { get; set; }
        public decimal? ExpectedSalaryMin { get; set; }
        public decimal? ExpectedSalaryMax { get; set; }
        public string SalaryCurrency { get; set; } = "INR";
        public string CareerInterestsJson { get; set; } = "[]";

        public ICollection<CareerGoal> Goals { get; set; } = new List<CareerGoal>();

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>A target job role on a student's career profile. At most one is primary.</summary>
    public class CareerGoal
    {
        public int CareerGoalId { get; set; }

        public int CareerProfileId { get; set; }
        public CareerProfile? CareerProfile { get; set; }

        public string TargetRole { get; set; } = string.Empty;
        /// <summary>0-6 months, 6-12 months, 1-2 years or 2+ years; NULL = not set.</summary>
        public string? Timeframe { get; set; }
        public string? Notes { get; set; }
        public bool IsPrimary { get; set; }
        public int SortOrder { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
