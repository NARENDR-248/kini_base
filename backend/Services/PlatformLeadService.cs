using System.Net.Mail;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;

namespace TalentSphereAPI.Services
{
    /// <summary>A "Book a demo" or contact enquiry from the Kini EduHub /platform page.</summary>
    public class PlatformEnquiryDto
    {
        /// <summary>"demo" or "contact".</summary>
        public string? Kind { get; set; }
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Mobile { get; set; }
        public string? InstituteName { get; set; }
        public string? City { get; set; }
        public int? Students { get; set; }
        /// <summary>One of <see cref="PlatformLeadService.InstituteTypes"/> (optional).</summary>
        public string? InstituteType { get; set; }
        public string? Message { get; set; }
        /// <summary>Hidden field real visitors never fill (spam trap).</summary>
        public string? Website { get; set; }
    }

    public class PlatformLeadDto
    {
        public int Id { get; set; }
        public string Source { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Mobile { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>
    /// Leads for Kini EduHub itself (demo and contact requests from /platform), stored in the existing
    /// get_in_touches table with OrganizationId = NULL and a platform Source. Institute website enquiries
    /// in the same table belong to their institute and are never listed here.
    /// </summary>
    public class PlatformLeadService
    {
        private static readonly Regex Digits = new("[^0-9]", RegexOptions.Compiled);

        /// <summary>The choices offered on the /platform demo form.</summary>
        public static readonly string[] InstituteTypes = { "Coaching centre", "Training institute", "Academy", "Technical institution", "Other" };
        private readonly ApplicationDbContext _db;
        private readonly ILogger<PlatformLeadService> _logger;
        private readonly TimeProvider _clock;

        public PlatformLeadService(ApplicationDbContext db, ILogger<PlatformLeadService> logger, TimeProvider? clock = null)
        {
            _db = db;
            _logger = logger;
            _clock = clock ?? TimeProvider.System;
        }

        private static string Clean(string? value, int max) =>
            new string((value ?? string.Empty).Trim().Where(c => !char.IsControl(c) || c == '\n').ToArray()) is var s && s.Length > max ? s[..max] : s;

        /// <summary>Validates and stores an enquiry. Returns false (and stores nothing) for the spam trap.</summary>
        public async Task<bool> CreateAsync(PlatformEnquiryDto dto, CancellationToken ct = default)
        {
            if (!string.IsNullOrWhiteSpace(dto.Website))
            {
                _logger.LogInformation("Platform enquiry dropped by the spam trap");
                return false;
            }

            var kind = (dto.Kind ?? "demo").Trim().ToLowerInvariant();
            var errors = new Dictionary<string, string>();
            if (kind is not ("demo" or "contact")) errors["kind"] = "Choose a demo or a question.";

            var name = Clean(dto.Name, 100);
            if (name.Length < 2) errors["name"] = "Enter your name.";

            var email = Clean(dto.Email, 254);
            if (!IsEmail(email)) errors["email"] = "Enter a valid email address.";

            var mobile = Digits.Replace(dto.Mobile ?? string.Empty, string.Empty);
            if (mobile.Length == 12 && mobile.StartsWith("91")) mobile = mobile[2..];
            if (!Regex.IsMatch(mobile, "^[6-9][0-9]{9}$")) errors["mobile"] = "Enter a 10-digit mobile number.";

            var institute = Clean(dto.InstituteName, 150);
            if (kind == "demo" && institute.Length < 2) errors["instituteName"] = "Enter your institute's name.";
            var city = Clean(dto.City, 80);
            if (dto.Students is < 0 or > 1_000_000) errors["students"] = "Enter a number of students.";
            var instituteType = InstituteTypes.FirstOrDefault(t => string.Equals(t, dto.InstituteType?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(dto.InstituteType) && instituteType == null) errors["instituteType"] = "Choose an institute type.";

            var message = Clean(dto.Message, 1500);
            if (kind == "contact" && message.Length < 5) errors["message"] = "Tell us what you'd like to know.";

            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var subject = kind == "demo"
                ? $"Demo request: {institute}{(city.Length > 0 ? ", " + city : string.Empty)}"
                : $"Question from {(institute.Length > 0 ? institute : name)}";
            var body = new StringBuilder();
            if (institute.Length > 0) body.Append("Institute: ").Append(institute).Append('\n');
            if (instituteType != null) body.Append("Type: ").Append(instituteType).Append('\n');
            if (city.Length > 0) body.Append("City: ").Append(city).Append('\n');
            if (dto.Students is int students) body.Append("Students: ").Append(students).Append('\n');
            if (message.Length > 0) body.Append(body.Length > 0 ? "\n" : string.Empty).Append(message);

            _db.GetInTouches.Add(new GetInTouch
            {
                Name = name,
                Email = email,
                MobileNumber = mobile,
                Subject = subject.Length > 200 ? subject[..200] : subject,
                Message = body.Length == 0 ? "(no message)" : body.ToString(),
                CreatedDate = _clock.GetUtcNow().UtcDateTime,
                OrganizationId = null,
                Source = kind == "demo" ? EnquirySources.PlatformDemo : EnquirySources.PlatformContact,
            });
            await _db.SaveChangesAsync(ct);
            return true;
        }

        /// <summary>Kini EduHub's own leads only (platform sources, no institute).</summary>
        public async Task<PagedDto<PlatformLeadDto>> ListAsync(string? source, string? search, int page, int pageSize, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var query = _db.GetInTouches.AsNoTracking()
                .Where(x => x.OrganizationId == null &&
                            (x.Source == EnquirySources.PlatformDemo || x.Source == EnquirySources.PlatformContact));
            if (source is EnquirySources.PlatformDemo or EnquirySources.PlatformContact) query = query.Where(x => x.Source == source);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x => x.Name.Contains(term) || x.Email.Contains(term) || x.Subject.Contains(term) || x.MobileNumber.Contains(term));
            }

            var total = await query.CountAsync(ct);
            var rows = await query.OrderByDescending(x => x.CreatedDate).ThenByDescending(x => x.Id)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(x => new PlatformLeadDto
                {
                    Id = x.Id, Source = x.Source!, Name = x.Name, Email = x.Email, Mobile = x.MobileNumber,
                    Subject = x.Subject, Message = x.Message, CreatedAt = x.CreatedDate,
                })
                .ToListAsync(ct);
            return new PagedDto<PlatformLeadDto> { Data = rows, TotalRecords = total, Page = page, PageSize = pageSize };
        }

        private static bool IsEmail(string value)
        {
            if (value.Length < 5 || value.Contains(' ')) return false;
            try { return new MailAddress(value).Address == value && value.Split('@')[^1].Contains('.'); }
            catch (FormatException) { return false; }
        }
    }
}
