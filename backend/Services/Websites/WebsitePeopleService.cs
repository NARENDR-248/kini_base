using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Tenancy;

namespace TalentSphereAPI.Services.Websites
{
    public class TestimonialInput
    {
        public string? AuthorName { get; set; }
        public string? AuthorDetail { get; set; }
        public string? Quote { get; set; }
        public bool IsPublished { get; set; }
        public int SortOrder { get; set; }
        public string? ConcurrencyStamp { get; set; }
    }

    public class TestimonialDto
    {
        public int Id { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        public string? AuthorDetail { get; set; }
        public string Quote { get; set; } = string.Empty;
        public bool IsPublished { get; set; }
        public int SortOrder { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ConcurrencyStamp { get; set; } = string.Empty;

        public static TestimonialDto From(OrganizationTestimonial t) => new()
        {
            Id = t.Id, AuthorName = t.AuthorName, AuthorDetail = t.AuthorDetail, Quote = t.Quote, IsPublished = t.IsPublished,
            SortOrder = t.SortOrder, UpdatedAt = t.UpdatedAt, ConcurrencyStamp = t.ConcurrencyStamp,
        };
    }

    public class MentorWebsiteProfileInput
    {
        public bool ShowOnWebsite { get; set; }
        public string? PublicTitle { get; set; }
        public string? PublicBio { get; set; }
    }

    public class MentorWebsiteProfileDto
    {
        public int MentorId { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool Active { get; set; }
        public bool ShowOnWebsite { get; set; }
        public string? PublicTitle { get; set; }
        public string? PublicBio { get; set; }
    }

    /// <summary>
    /// Phase 6C.2: the people on an institute's website: testimonials (D5: added by the Institute Admin,
    /// shown only when published) and mentors the institute opts in (name, title and bio only).
    /// Always the signed-in institute's own records; another institute's id is simply "not found".
    /// These are live data like courses: a published testimonial or an opted-in mentor shows on a published
    /// site straight away.
    /// </summary>
    public class WebsitePeopleService
    {
        public const int MaxTestimonials = 30;
        private readonly ApplicationDbContext _db;
        private readonly ITenantContext _tenant;
        private readonly TimeProvider _clock;

        public WebsitePeopleService(ApplicationDbContext db, ITenantContext tenant, TimeProvider? clock = null)
        {
            _db = db;
            _tenant = tenant;
            _clock = clock ?? TimeProvider.System;
        }

        private int OrgId => _tenant.OrganizationId;
        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        private static string? Clean(string? value, int max, string field, bool required, Dictionary<string, string> errors)
        {
            var v = (value ?? string.Empty).Trim();
            if (required && v.Length == 0) { errors[field] = "This is required."; return null; }
            if (v.Length > max) { errors[field] = $"Use {max} characters or fewer."; return null; }
            return v.Length == 0 ? null : v;
        }

        // ---------------- Testimonials ----------------

        public async Task<List<TestimonialDto>> ListTestimonialsAsync(CancellationToken ct = default) =>
            (await _db.OrganizationTestimonials.AsNoTracking().Where(t => t.OrganizationId == OrgId)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct)).Select(TestimonialDto.From).ToList();

        private void Apply(OrganizationTestimonial t, TestimonialInput input)
        {
            var errors = new Dictionary<string, string>();
            var name = Clean(input.AuthorName, 100, "authorName", true, errors);
            var detail = Clean(input.AuthorDetail, 100, "authorDetail", false, errors);
            var quote = Clean(input.Quote, 600, "quote", true, errors);
            if (input.SortOrder is < 0 or > 1000) errors["sortOrder"] = "Use a number from 0 to 1000.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);
            t.AuthorName = name!;
            t.AuthorDetail = detail;
            t.Quote = quote!;
            t.IsPublished = input.IsPublished;
            t.SortOrder = input.SortOrder;
            t.UpdatedAt = Now;
            t.ConcurrencyStamp = Guid.NewGuid().ToString("N");
        }

        public async Task<TestimonialDto> CreateTestimonialAsync(TestimonialInput input, int userId, CancellationToken ct = default)
        {
            if (await _db.OrganizationTestimonials.CountAsync(t => t.OrganizationId == OrgId, ct) >= MaxTestimonials)
                throw new BillingException(409, "LIMIT", $"You can keep up to {MaxTestimonials} testimonials. Delete one to add another.");
            var t = new OrganizationTestimonial { OrganizationId = OrgId, CreatedBy = userId, CreatedAt = Now };
            Apply(t, input);
            _db.OrganizationTestimonials.Add(t);
            await _db.SaveChangesAsync(ct);
            return TestimonialDto.From(t);
        }

        private async Task<OrganizationTestimonial> OwnAsync(int id, CancellationToken ct) =>
            await _db.OrganizationTestimonials.FirstOrDefaultAsync(t => t.Id == id && t.OrganizationId == OrgId, ct)
            ?? throw BillingException.NotFound("Testimonial");

        public async Task<TestimonialDto> UpdateTestimonialAsync(int id, TestimonialInput input, CancellationToken ct = default)
        {
            var t = await OwnAsync(id, ct);
            if (input.ConcurrencyStamp != null && input.ConcurrencyStamp != t.ConcurrencyStamp)
                throw new BillingException(409, "STALE", "Someone else changed this testimonial. Reload and try again.");
            Apply(t, input);
            await _db.SaveChangesAsync(ct);
            return TestimonialDto.From(t);
        }

        public async Task DeleteTestimonialAsync(int id, CancellationToken ct = default)
        {
            _db.OrganizationTestimonials.Remove(await OwnAsync(id, ct));
            await _db.SaveChangesAsync(ct);
        }

        // ---------------- Mentors ----------------

        public async Task<List<MentorWebsiteProfileDto>> ListMentorsAsync(CancellationToken ct = default) =>
            await _db.Mentors.AsNoTracking().Where(m => m.OrganizationId == OrgId)
                .OrderBy(m => m.FirstName).ThenBy(m => m.LastName)
                .Select(m => new MentorWebsiteProfileDto
                {
                    MentorId = m.MentorId, Name = (m.FirstName + " " + m.LastName).Trim(), Active = m.Status,
                    ShowOnWebsite = m.ShowOnWebsite, PublicTitle = m.PublicTitle, PublicBio = m.PublicBio,
                })
                .ToListAsync(ct);

        public async Task<MentorWebsiteProfileDto> UpdateMentorAsync(int mentorId, MentorWebsiteProfileInput input, CancellationToken ct = default)
        {
            var mentor = await _db.Mentors.FirstOrDefaultAsync(m => m.MentorId == mentorId && m.OrganizationId == OrgId, ct)
                ?? throw BillingException.NotFound("Mentor");
            var errors = new Dictionary<string, string>();
            var title = Clean(input.PublicTitle, 100, "publicTitle", input.ShowOnWebsite, errors);
            var bio = Clean(input.PublicBio, 500, "publicBio", false, errors);
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);
            mentor.ShowOnWebsite = input.ShowOnWebsite;
            mentor.PublicTitle = title;
            mentor.PublicBio = bio;
            await _db.SaveChangesAsync(ct);
            return new MentorWebsiteProfileDto
            {
                MentorId = mentor.MentorId, Name = $"{mentor.FirstName} {mentor.LastName}".Trim(), Active = mentor.Status,
                ShowOnWebsite = mentor.ShowOnWebsite, PublicTitle = mentor.PublicTitle, PublicBio = mentor.PublicBio,
            };
        }
    }
}
