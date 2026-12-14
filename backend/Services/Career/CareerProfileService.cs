using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.DTOs.Career;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Career
{
    /// <summary>A career profile request that can't be completed; carries the HTTP status and field errors.</summary>
    public class CareerProfileException : Exception
    {
        public int StatusCode { get; }
        public string Code { get; }
        public IReadOnlyDictionary<string, string> Errors { get; }

        public CareerProfileException(int statusCode, string code, string message, IReadOnlyDictionary<string, string>? errors = null)
            : base(message)
        {
            StatusCode = statusCode;
            Code = code;
            Errors = errors ?? new Dictionary<string, string>();
        }
    }

    public interface ICareerProfileService
    {
        Task<CareerProfileDto> CreateAsync(int studentId, int organizationId, CareerProfileInput input, CancellationToken ct = default);
        Task<CareerProfileDto> GetAsync(int studentId, int organizationId, CancellationToken ct = default);
        Task<CareerProfileDto> UpdateAsync(int studentId, int organizationId, CareerProfileInput input, CancellationToken ct = default);
        Task<CareerProfileCompletionDto> GetCompletionAsync(int studentId, int organizationId, CancellationToken ct = default);
    }

    /// <summary>
    /// AI Career Intelligence, Phase 1: the signed-in student's own career profile. The student and the
    /// organization are always the ones in the login token; a profile is only ever read or written for a
    /// student row that exists, is not deleted and belongs to that organization.
    /// </summary>
    public class CareerProfileService : ICareerProfileService
    {
        public const int MaxTags = 30, MaxTagLength = 50, MaxProjects = 10, MaxCertifications = 15, MaxGoals = 5, MaxLocations = 10;
        public static readonly string[] WorkModes = { "Remote", "Onsite", "Hybrid", "Flexible" };
        public static readonly string[] Timeframes = { "0-6 months", "6-12 months", "1-2 years", "2+ years" };
        private const decimal MaxSalary = 100_000_000m;

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private static readonly Regex Currency = new("^[A-Z]{3}$", RegexOptions.Compiled);

        private readonly ApplicationDbContext _db;
        private readonly Func<DateTime> _now;

        public CareerProfileService(ApplicationDbContext db) : this(db, () => DateTime.UtcNow) { }

        public CareerProfileService(ApplicationDbContext db, Func<DateTime> now)
        {
            _db = db;
            _now = now;
        }

        public async Task<CareerProfileDto> CreateAsync(int studentId, int organizationId, CareerProfileInput input, CancellationToken ct = default)
        {
            await EnsureStudentAsync(studentId, organizationId, ct);
            if (await _db.CareerProfiles.AnyAsync(p => p.StudentId == studentId, ct))
                throw new CareerProfileException(409, "CAREER_PROFILE_EXISTS", "You already have a career profile. Update it instead.");

            var clean = Validate(input);
            var now = _now();
            var profile = new CareerProfile { StudentId = studentId, OrganizationId = organizationId, CreatedAt = now };
            Apply(profile, clean, now);
            _db.CareerProfiles.Add(profile);
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Two creates raced: the unique StudentId index kept only one. Anything else is a real failure.
                _db.Entry(profile).State = EntityState.Detached;
                if (!await _db.CareerProfiles.AsNoTracking().AnyAsync(p => p.StudentId == studentId, ct)) throw;
                throw new CareerProfileException(409, "CAREER_PROFILE_EXISTS", "You already have a career profile. Update it instead.");
            }
            return ToDto(profile);
        }

        public async Task<CareerProfileDto> GetAsync(int studentId, int organizationId, CancellationToken ct = default)
        {
            await EnsureStudentAsync(studentId, organizationId, ct);
            var profile = await LoadAsync(studentId, organizationId, tracking: false, ct)
                ?? throw NotFound();
            return ToDto(profile);
        }

        public async Task<CareerProfileDto> UpdateAsync(int studentId, int organizationId, CareerProfileInput input, CancellationToken ct = default)
        {
            await EnsureStudentAsync(studentId, organizationId, ct);
            var profile = await LoadAsync(studentId, organizationId, tracking: true, ct)
                ?? throw NotFound();
            var clean = Validate(input);
            Apply(profile, clean, _now());
            await _db.SaveChangesAsync(ct);
            return ToDto(profile);
        }

        public async Task<CareerProfileCompletionDto> GetCompletionAsync(int studentId, int organizationId, CancellationToken ct = default)
        {
            await EnsureStudentAsync(studentId, organizationId, ct);
            var profile = await LoadAsync(studentId, organizationId, tracking: false, ct);
            return Completion(profile == null ? null : ToDto(profile));
        }

        // ── Completion ──────────────────────────────────────────────────────────────────────────────

        /// <summary>Weighted checklist (100 points). Pure function of the saved profile.</summary>
        public static CareerProfileCompletionDto Completion(CareerProfileDto? p)
        {
            static CareerCompletionItemDto I(string key, string label, int points, bool done) => new() { Key = key, Label = label, Points = points, Done = done };

            var sections = new List<CareerCompletionSectionDto>
            {
                Section("education", "Education", new()
                {
                    I("education", "Add your highest education", 5, !string.IsNullOrEmpty(p?.Education)),
                    I("qualification", "Add your qualification", 5, !string.IsNullOrEmpty(p?.Qualification)),
                    I("college", "Add your college", 5, !string.IsNullOrEmpty(p?.College)),
                    I("graduationYear", "Add your graduation year", 5, p?.GraduationYear != null),
                }),
                Section("experience", "Experience", new()
                {
                    I("experienceYears", "Add your current experience", 10, p?.ExperienceYears != null),
                }),
                Section("skills", "Skills", new()
                {
                    I("technicalSkills", "Add at least 3 technical skills", 10, (p?.TechnicalSkills.Count ?? 0) >= 3),
                    I("programmingLanguages", "Add a programming language", 5, (p?.ProgrammingLanguages.Count ?? 0) > 0),
                    I("frameworks", "Add a framework", 5, (p?.Frameworks.Count ?? 0) > 0),
                    I("tools", "Add a tool or technology", 5, (p?.Tools.Count ?? 0) > 0),
                }),
                Section("portfolio", "Projects & certifications", new()
                {
                    I("projects", "Add a project", 10, (p?.Projects.Count ?? 0) > 0),
                    I("certifications", "Add a certification", 5, (p?.Certifications.Count ?? 0) > 0),
                }),
                Section("preferences", "Career preferences", new()
                {
                    I("targetRole", "Set a target job role", 10, p?.Goals.Any(g => g.IsPrimary) == true),
                    I("preferredTechnologies", "Choose preferred technologies", 5, (p?.PreferredTechnologies.Count ?? 0) > 0),
                    I("preferredLocations", "Add a preferred job location", 5, (p?.PreferredLocations.Count ?? 0) > 0),
                    I("workMode", "Choose remote or on-site", 4, !string.IsNullOrEmpty(p?.WorkMode)),
                    I("expectedSalary", "Add your expected salary", 3, p?.ExpectedSalaryMin != null || p?.ExpectedSalaryMax != null),
                    I("careerInterests", "Add your career interests", 3, (p?.CareerInterests.Count ?? 0) > 0),
                }),
            };

            var earned = sections.Sum(s => s.Earned);
            var max = sections.Sum(s => s.Max);
            return new CareerProfileCompletionDto
            {
                HasProfile = p != null,
                Earned = earned,
                Max = max,
                Percent = max == 0 ? 0 : (int)Math.Floor(earned * 100m / max),
                Sections = sections,
                NextSteps = sections.SelectMany(s => s.Items).Where(i => !i.Done).OrderByDescending(i => i.Points).ThenBy(i => i.Key == "targetRole" ? 0 : 1).Select(i => i.Label).ToList(),
                UpdatedAt = p?.UpdatedAt,
            };
        }

        private static CareerCompletionSectionDto Section(string key, string title, List<CareerCompletionItemDto> items)
        {
            var max = items.Sum(i => i.Points);
            var earned = items.Where(i => i.Done).Sum(i => i.Points);
            return new CareerCompletionSectionDto { Key = key, Title = title, Items = items, Max = max, Earned = earned, Percent = max == 0 ? 0 : (int)Math.Floor(earned * 100m / max) };
        }

        // ── Identity and loading ────────────────────────────────────────────────────────────────────

        private async Task EnsureStudentAsync(int studentId, int organizationId, CancellationToken ct)
        {
            if (studentId <= 0 || organizationId <= 0)
                throw new CareerProfileException(403, "STUDENT_IDENTITY_MISSING", "Sign in with a student account to use Career Intelligence.");
            var exists = await _db.Students.AsNoTracking()
                .AnyAsync(s => s.StudentId == studentId && s.OrganizationId == organizationId && !s.IsDeleted, ct);
            if (!exists)
                throw new CareerProfileException(403, "STUDENT_NOT_FOUND", "Your student account was not found for this institute.");
        }

        private Task<CareerProfile?> LoadAsync(int studentId, int organizationId, bool tracking, CancellationToken ct)
        {
            var query = _db.CareerProfiles.Include(p => p.Goals)
                .Where(p => p.StudentId == studentId && p.OrganizationId == organizationId);
            return (tracking ? query : query.AsNoTracking()).FirstOrDefaultAsync(ct);
        }

        private static CareerProfileException NotFound() =>
            new(404, "CAREER_PROFILE_NOT_FOUND", "You haven't created a career profile yet.");

        // ── Mapping ─────────────────────────────────────────────────────────────────────────────────

        private void Apply(CareerProfile profile, CareerProfileInput v, DateTime now)
        {
            profile.Education = v.Education;
            profile.Qualification = v.Qualification;
            profile.College = v.College;
            profile.GraduationYear = v.GraduationYear;
            profile.ExperienceYears = v.ExperienceYears;
            profile.CurrentRole = v.CurrentRole;
            profile.TechnicalSkillsJson = Write(v.TechnicalSkills);
            profile.ProgrammingLanguagesJson = Write(v.ProgrammingLanguages);
            profile.FrameworksJson = Write(v.Frameworks);
            profile.ToolsJson = Write(v.Tools);
            profile.ProjectsJson = Write(v.Projects);
            profile.CertificationsJson = Write(v.Certifications);
            profile.PreferredTechnologiesJson = Write(v.PreferredTechnologies);
            profile.PreferredLocationsJson = Write(v.PreferredLocations);
            profile.WorkMode = v.WorkMode;
            profile.ExpectedSalaryMin = v.ExpectedSalaryMin;
            profile.ExpectedSalaryMax = v.ExpectedSalaryMax;
            profile.SalaryCurrency = v.SalaryCurrency ?? "INR";
            profile.CareerInterestsJson = Write(v.CareerInterests);
            profile.UpdatedAt = now;

            // Goals: keep the rows whose id comes back, update them, add new ones and remove the rest.
            var incoming = v.Goals ?? new List<CareerGoalDto>();
            var keep = incoming.Where(g => g.Id != null).Select(g => g.Id!.Value).ToHashSet();
            foreach (var gone in profile.Goals.Where(g => !keep.Contains(g.CareerGoalId)).ToList())
            {
                profile.Goals.Remove(gone);
                _db.CareerGoals.Remove(gone);
            }
            for (var i = 0; i < incoming.Count; i++)
            {
                var g = incoming[i];
                var row = g.Id == null ? null : profile.Goals.FirstOrDefault(x => x.CareerGoalId == g.Id);
                if (row == null)
                {
                    row = new CareerGoal { CreatedAt = now };
                    profile.Goals.Add(row);
                }
                row.TargetRole = g.TargetRole!;
                row.Timeframe = g.Timeframe;
                row.Notes = g.Notes;
                row.IsPrimary = g.IsPrimary;
                row.SortOrder = i;
                row.UpdatedAt = now;
            }
        }

        public static CareerProfileDto ToDto(CareerProfile p) => new()
        {
            Id = p.CareerProfileId,
            Education = p.Education,
            Qualification = p.Qualification,
            College = p.College,
            GraduationYear = p.GraduationYear,
            ExperienceYears = p.ExperienceYears,
            CurrentRole = p.CurrentRole,
            TechnicalSkills = Read<string>(p.TechnicalSkillsJson),
            ProgrammingLanguages = Read<string>(p.ProgrammingLanguagesJson),
            Frameworks = Read<string>(p.FrameworksJson),
            Tools = Read<string>(p.ToolsJson),
            Projects = Read<CareerProjectDto>(p.ProjectsJson),
            Certifications = Read<CareerCertificationDto>(p.CertificationsJson),
            Goals = p.Goals.OrderBy(g => g.SortOrder).Select(g => new CareerGoalDto
            {
                Id = g.CareerGoalId, TargetRole = g.TargetRole, Timeframe = g.Timeframe, Notes = g.Notes, IsPrimary = g.IsPrimary,
            }).ToList(),
            PreferredTechnologies = Read<string>(p.PreferredTechnologiesJson),
            PreferredLocations = Read<string>(p.PreferredLocationsJson),
            WorkMode = p.WorkMode,
            ExpectedSalaryMin = p.ExpectedSalaryMin,
            ExpectedSalaryMax = p.ExpectedSalaryMax,
            SalaryCurrency = p.SalaryCurrency,
            CareerInterests = Read<string>(p.CareerInterestsJson),
            CreatedAt = p.CreatedAt,
            UpdatedAt = p.UpdatedAt,
        };

        private static string Write<T>(List<T>? values) => JsonSerializer.Serialize(values ?? new List<T>(), Json);

        private static List<T> Read<T>(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<T>();
            try { return JsonSerializer.Deserialize<List<T>>(json, Json) ?? new List<T>(); }
            catch (JsonException) { return new List<T>(); }
        }

        // ── Validation ──────────────────────────────────────────────────────────────────────────────

        /// <summary>Trims and checks every value; returns the cleaned input or throws 400 with field errors.</summary>
        private CareerProfileInput Validate(CareerProfileInput? input)
        {
            if (input == null)
                throw new CareerProfileException(400, "VALIDATION_FAILED", "Send the career profile details.");

            var errors = new Dictionary<string, string>();
            var year = _now().Year;

            var clean = new CareerProfileInput
            {
                Education = Text(input.Education, "education", 100, errors),
                Qualification = Text(input.Qualification, "qualification", 150, errors),
                College = Text(input.College, "college", 200, errors),
                CurrentRole = Text(input.CurrentRole, "currentRole", 120, errors),
                GraduationYear = input.GraduationYear,
                ExperienceYears = input.ExperienceYears == null ? null : Math.Round(input.ExperienceYears.Value, 1),
                TechnicalSkills = Tags(input.TechnicalSkills, "technicalSkills", MaxTags, errors),
                ProgrammingLanguages = Tags(input.ProgrammingLanguages, "programmingLanguages", MaxTags, errors),
                Frameworks = Tags(input.Frameworks, "frameworks", MaxTags, errors),
                Tools = Tags(input.Tools, "tools", MaxTags, errors),
                PreferredTechnologies = Tags(input.PreferredTechnologies, "preferredTechnologies", MaxTags, errors),
                PreferredLocations = Tags(input.PreferredLocations, "preferredLocations", MaxLocations, errors),
                CareerInterests = Tags(input.CareerInterests, "careerInterests", MaxTags, errors),
                ExpectedSalaryMin = input.ExpectedSalaryMin,
                ExpectedSalaryMax = input.ExpectedSalaryMax,
            };

            if (clean.GraduationYear is { } gy && (gy < 1950 || gy > year + 6))
                errors["graduationYear"] = $"Enter a graduation year between 1950 and {year + 6}.";
            if (clean.ExperienceYears is { } exp && (exp < 0 || exp > 50))
                errors["experienceYears"] = "Experience must be between 0 and 50 years.";

            // Work mode and salary
            var mode = input.WorkMode?.Trim();
            if (!string.IsNullOrEmpty(mode))
            {
                clean.WorkMode = WorkModes.FirstOrDefault(m => m.Equals(mode, StringComparison.OrdinalIgnoreCase));
                if (clean.WorkMode == null) errors["workMode"] = "Choose Remote, Onsite, Hybrid or Flexible.";
            }
            if (clean.ExpectedSalaryMin is { } smin && (smin < 0 || smin > MaxSalary))
                errors["expectedSalaryMin"] = "Enter a valid minimum salary.";
            if (clean.ExpectedSalaryMax is { } smax && (smax < 0 || smax > MaxSalary))
                errors["expectedSalaryMax"] = "Enter a valid maximum salary.";
            if (clean.ExpectedSalaryMin is { } a && clean.ExpectedSalaryMax is { } b && a > b && !errors.ContainsKey("expectedSalaryMin"))
                errors["expectedSalaryMax"] = "Maximum salary can't be less than the minimum.";
            var currency = input.SalaryCurrency?.Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(currency)) clean.SalaryCurrency = "INR";
            else if (!Currency.IsMatch(currency)) errors["salaryCurrency"] = "Use a 3-letter currency code such as INR.";
            else clean.SalaryCurrency = currency;

            // Projects
            var projects = input.Projects ?? new List<CareerProjectDto>();
            if (projects.Count > MaxProjects) errors["projects"] = $"Add up to {MaxProjects} projects.";
            clean.Projects = projects.Take(MaxProjects).Select((p, i) => new CareerProjectDto
            {
                Title = Required(p?.Title, $"projects[{i}].title", "Enter the project title.", 120, errors),
                Description = Text(p?.Description, $"projects[{i}].description", 1000, errors),
                Technologies = Tags(p?.Technologies, $"projects[{i}].technologies", 15, errors),
                Link = Url(p?.Link, $"projects[{i}].link", errors),
            }).ToList();

            // Certifications
            var certs = input.Certifications ?? new List<CareerCertificationDto>();
            if (certs.Count > MaxCertifications) errors["certifications"] = $"Add up to {MaxCertifications} certifications.";
            clean.Certifications = certs.Take(MaxCertifications).Select((c, i) =>
            {
                if (c?.Year is { } cy && (cy < 1980 || cy > year + 1))
                    errors[$"certifications[{i}].year"] = $"Enter a year between 1980 and {year + 1}.";
                return new CareerCertificationDto
                {
                    Name = Required(c?.Name, $"certifications[{i}].name", "Enter the certification name.", 150, errors),
                    Issuer = Text(c?.Issuer, $"certifications[{i}].issuer", 120, errors),
                    Year = c?.Year,
                    CredentialUrl = Url(c?.CredentialUrl, $"certifications[{i}].credentialUrl", errors),
                };
            }).ToList();

            // Career goals (target roles)
            var goals = input.Goals ?? new List<CareerGoalDto>();
            if (goals.Count > MaxGoals) errors["goals"] = $"Add up to {MaxGoals} career goals.";
            clean.Goals = goals.Take(MaxGoals).Select((g, i) =>
            {
                var timeframe = g?.Timeframe?.Trim();
                string? tf = null;
                if (!string.IsNullOrEmpty(timeframe))
                {
                    tf = Timeframes.FirstOrDefault(t => t.Equals(timeframe, StringComparison.OrdinalIgnoreCase));
                    if (tf == null) errors[$"goals[{i}].timeframe"] = "Choose a timeframe from the list.";
                }
                return new CareerGoalDto
                {
                    Id = g?.Id,
                    TargetRole = Required(g?.TargetRole, $"goals[{i}].targetRole", "Enter the target job role.", 120, errors),
                    Timeframe = tf,
                    Notes = Text(g?.Notes, $"goals[{i}].notes", 500, errors),
                    IsPrimary = g?.IsPrimary == true,
                };
            }).ToList();
            if (clean.Goals.Count(g => g.IsPrimary) > 1)
                errors["goals"] = "Only one career goal can be your primary target role.";
            else if (clean.Goals.Count > 0 && !clean.Goals.Any(g => g.IsPrimary))
                clean.Goals[0].IsPrimary = true;
            var dupe = clean.Goals.Where(g => g.TargetRole != null).GroupBy(g => g.TargetRole!, StringComparer.OrdinalIgnoreCase).FirstOrDefault(x => x.Count() > 1);
            if (dupe != null && !errors.ContainsKey("goals"))
                errors["goals"] = $"\"{dupe.Key}\" is listed more than once.";

            if (errors.Count > 0)
                throw new CareerProfileException(400, "VALIDATION_FAILED", "Please correct the highlighted fields.", errors);
            return clean;
        }

        private static string? Text(string? value, string field, int max, Dictionary<string, string> errors)
        {
            var v = value?.Trim();
            if (string.IsNullOrEmpty(v)) return null;
            if (v.Length > max) errors[field] = $"Use {max} characters or fewer.";
            return v;
        }

        private static string? Required(string? value, string field, string message, int max, Dictionary<string, string> errors)
        {
            var v = Text(value, field, max, errors);
            if (v == null) errors[field] = message;
            return v;
        }

        private static List<string> Tags(List<string>? values, string field, int maxCount, Dictionary<string, string> errors)
        {
            var result = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in values ?? new List<string>())
            {
                var v = Regex.Replace(raw ?? string.Empty, @"\s+", " ").Trim();
                if (v.Length == 0) continue;
                if (v.Length > MaxTagLength) { errors[field] = $"Each entry must be {MaxTagLength} characters or fewer."; continue; }
                if (seen.Add(v)) result.Add(v);
            }
            if (result.Count > maxCount) errors[field] = $"Add up to {maxCount} entries.";
            return result;
        }

        private static string? Url(string? value, string field, Dictionary<string, string> errors)
        {
            var v = value?.Trim();
            if (string.IsNullOrEmpty(v)) return null;
            if (v.Length > 300 || !Uri.TryCreate(v, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                errors[field] = "Enter a full link starting with https://";
            return v;
        }
    }
}
