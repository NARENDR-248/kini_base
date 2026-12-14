using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Access;

namespace TalentSphereAPI.Services.Websites
{
    /// <summary>Rules for an institute's website address (/institute/{slug}).</summary>
    public static class SlugRules
    {
        // 3-30 characters: lowercase letters, digits and single hyphens, not at either end.
        private static readonly Regex Pattern = new("^[a-z0-9](?:[a-z0-9]|-(?=[a-z0-9])){2,29}$", RegexOptions.Compiled);

        /// <summary>Addresses that would look like Kini EduHub's own pages or could mislead visitors.</summary>
        public static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
        {
            "admin", "administrator", "api", "app", "assets", "auth", "billing", "blog", "dashboard", "docs", "help",
            "institute", "institutes", "kini", "kini-eduhub", "kinieduhub", "login", "logout", "mail", "official",
            "platform", "pricing", "register", "root", "security", "settings", "signin", "signup", "static", "status",
            "student", "students", "super-admin", "superadmin", "support", "system", "test", "www",
        };

        public static string Normalize(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant();

        /// <summary>NULL when valid, otherwise the message to show.</summary>
        public static string? Problem(string slug)
        {
            if (!Pattern.IsMatch(slug)) return "Use 3 to 30 lowercase letters, numbers or single hyphens (not at the start or end).";
            if (Reserved.Contains(slug)) return "This address is reserved. Please choose another.";
            return null;
        }

        public const string TakenMessage = "This address is already used by another institute.";

        /// <summary>Used as another institute's current address, or one of its old addresses (which still redirect).</summary>
        public static async Task<bool> IsTakenAsync(TalentSphereAPI.Data.ApplicationDbContext db, string slug, int? exceptOrganizationId, CancellationToken ct)
        {
            var except = exceptOrganizationId ?? 0;
            return await db.Organizations.AnyAsync(o => o.Slug == slug && o.OrganizationId != except, ct)
                || await db.OrganizationSlugRedirects.AnyAsync(r => r.OldSlug == slug && r.OrganizationId != except, ct);
        }

        /// <summary>A free address close to the one asked for ("abc-academy-2"…), or NULL if none of the first few is free.</summary>
        public static async Task<string?> SuggestAsync(TalentSphereAPI.Data.ApplicationDbContext db, string slug, CancellationToken ct)
        {
            var stem = slug.Length > 27 ? slug[..27].TrimEnd('-') : slug;
            for (var n = 2; n <= 9; n++)
            {
                var candidate = $"{stem}-{n}";
                if (Problem(candidate) == null && !await IsTakenAsync(db, candidate, null, ct)) return candidate;
            }
            return null;
        }
    }

    public class WebsiteAddressCheckDto
    {
        public string Address { get; set; } = string.Empty;
        public bool Available { get; set; }
        public string? Message { get; set; }
        public string? Suggestion { get; set; }
    }

    /// <summary>A visitor's message from an institute website's Contact Us form.</summary>
    public class PublicSiteEnquiryInput
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Subject { get; set; }
        public string? Message { get; set; }
        /// <summary>Spam trap: hidden from people, so only bots fill it in.</summary>
        public string? Website { get; set; }
    }

    public class PublicSiteGetInTouchDto
    {
        public string Heading { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Message { get; set; }
        public string ButtonText { get; set; } = string.Empty;
        /// <summary>"contact", "phone", "whatsapp" or "email"; falls back to "contact" when that detail isn't shown.</summary>
        public string ButtonAction { get; set; } = "contact";
        /// <summary>tel:, mailto: or https://wa.me/ link for those actions; null for "contact" (the page scrolls).</summary>
        public string? ButtonLink { get; set; }
    }

    public class PublicSiteContactFormDto
    {
        public bool Phone { get; set; }
        public bool Subject { get; set; }
        public string SubmitText { get; set; } = string.Empty;
    }

    public class PublicSiteContactDto
    {
        public string Heading { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? Person { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? WhatsApp { get; set; }
        public string? MapsUrl { get; set; }
        /// <summary>Null when the contact form is turned off.</summary>
        public PublicSiteContactFormDto? Form { get; set; }
    }

    public class PublicSiteCourseDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? Level { get; set; }
        public string? Duration { get; set; }
        public decimal Fee { get; set; }
        public string? PosterUrl { get; set; }
    }

    public class PublicSiteBatchDto
    {
        public int Id { get; set; }
        public int CourseId { get; set; }
        public string Course { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public DateTime Start { get; set; }
        public string Mode { get; set; } = string.Empty;
        public int SeatsLeft { get; set; }
    }

    public class PublicSiteTestimonialDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Detail { get; set; }
        public string Quote { get; set; } = string.Empty;
    }

    public class PublicSiteMentorDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Bio { get; set; }
    }

    public class PublicSiteDto
    {
        public string Slug { get; set; } = string.Empty;
        public string Template { get; set; } = string.Empty;
        public int OrganizationId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? LogoUrl { get; set; }
        public string? City { get; set; }
        public string? Address { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        // Phase 6C: what the institute wrote (published content, or the draft in a preview).
        public string? Tagline { get; set; }
        public string? About { get; set; }
        public string? BannerUrl { get; set; }
        public bool ShowHowToJoin { get; set; } = true;
        public string? SeoTitle { get; set; }
        public string? SeoDescription { get; set; }
        public List<PublicSiteCourseDto> Courses { get; set; } = new();
        public List<PublicSiteBatchDto> Batches { get; set; } = new();
        public List<PublicSiteTestimonialDto> Testimonials { get; set; } = new();
        public List<PublicSiteMentorDto> Mentors { get; set; } = new();
        /// <summary>Null when the institute hasn't turned the section on (or hasn't published it).</summary>
        public PublicSiteGetInTouchDto? GetInTouch { get; set; }
        public PublicSiteContactDto? Contact { get; set; }
        /// <summary>Branding &amp; Theme: the published theme (the draft in a preview). NULL = the template's own look.</summary>
        public WebsiteTheme? Theme { get; set; }
    }

    public enum PublicSiteOutcome { NotFound, Redirect, Unavailable, Online }

    public sealed record PublicSiteResult(PublicSiteOutcome Outcome, PublicSiteDto? Site = null, string? RedirectTo = null, string? Name = null);

    public class OrganizationWebsiteAdminDto
    {
        public int OrganizationId { get; set; }
        public string? Slug { get; set; }
        public string? TemplateCode { get; set; }
        public string? EffectiveTemplate { get; set; }
        public string? Status { get; set; }
        public DateTime? PublishedAt { get; set; }
        /// <summary>Whether visitors can see the site right now, and if not, why.</summary>
        public bool Live { get; set; }
        public string? NotLiveReason { get; set; }
        public List<string> PreviousSlugs { get; set; } = new();
    }

    /// <summary>
    /// Phase 6B.4: an institute's public website. A site is shown only when the institute is Active, its
    /// website was published, it has an address, and its subscription isn't past its grace period. Courses
    /// and batches are always filtered by that institute's id on the server, so one institute's site can
    /// never show another's data.
    /// </summary>
    public class InstituteSiteService
    {
        private readonly ApplicationDbContext _db;
        private readonly IPlatformAuditLogger? _audit;
        private readonly TimeProvider _clock;

        public InstituteSiteService(ApplicationDbContext db, IPlatformAuditLogger? audit = null, TimeProvider? clock = null)
        {
            _db = db;
            _audit = audit;
            _clock = clock ?? TimeProvider.System;
        }

        private DateTime Now => _clock.GetUtcNow().UtcDateTime;

        // ---------------- Public site ----------------

        public async Task<PublicSiteResult> GetPublicSiteAsync(string? rawSlug, CancellationToken ct = default)
        {
            var slug = SlugRules.Normalize(rawSlug);
            if (SlugRules.Problem(slug) != null && !await _db.OrganizationSlugRedirects.AnyAsync(r => r.OldSlug == slug, ct))
                return new(PublicSiteOutcome.NotFound);

            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Slug == slug, ct);
            if (org == null)
            {
                var current = await _db.OrganizationSlugRedirects.AsNoTracking().Where(r => r.OldSlug == slug)
                    .Select(r => r.Organization!.Slug).FirstOrDefaultAsync(ct);
                return string.IsNullOrEmpty(current) ? new(PublicSiteOutcome.NotFound) : new(PublicSiteOutcome.Redirect, RedirectTo: current);
            }

            if (org.Status != OrganizationStatus.Active) return new(PublicSiteOutcome.NotFound);
            var website = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == org.OrganizationId, ct);
            if (website == null || website.Status != WebsiteStatus.Published) return new(PublicSiteOutcome.NotFound);

            var subscription = await LatestSubscriptionAsync(org.OrganizationId, ct);
            if (!SubscriptionAllowsSite(org, subscription))
                return new(PublicSiteOutcome.Unavailable, Name: org.OrganizationName);   // no content; nothing is deleted

            var content = WebsiteContent.Parse(website.PublishedJson);
            var site = await BuildAsync(org, website.TemplateCode, content, ct);
            site.Theme = VisibleTheme(website.ThemePublishedJson);   // never the draft
            return new(PublicSiteOutcome.Online, site);
        }

        /// <summary>
        /// The public data of the institute served at the main site ("/", PublicSite:OrganizationId), in the same
        /// shape as an institute website and built by the same code: published public courses, open batches,
        /// opted-in mentors and the contact details the institute shows. The main site is not an institute
        /// website, so there is no publish or address check; the institute must be Active. The caller passes
        /// the id from server configuration, never from a request.
        /// </summary>
        public async Task<PublicSiteResult> GetMainSiteAsync(int organizationId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct);
            if (org == null || org.Status != OrganizationStatus.Active) return new(PublicSiteOutcome.NotFound);
            var website = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == organizationId, ct);
            var published = website?.Status == WebsiteStatus.Published ? website : null;
            var site = await BuildAsync(org, published?.TemplateCode ?? WebsiteTemplateCatalog.Default.Id, WebsiteContent.Parse(published?.PublishedJson), ct);
            site.Theme = VisibleTheme(published?.ThemePublishedJson);
            return new(PublicSiteOutcome.Online, site);
        }

        /// <summary>
        /// A visitor's Contact Us message. The institute is taken from the website address on the server
        /// (never from the browser), and only a live site whose published Contact Us form is on accepts it.
        /// Stored in get_in_touches with that institute's id, so only that institute (and Super Admin) sees it.
        /// </summary>
        public async Task SubmitEnquiryAsync(string? rawSlug, PublicSiteEnquiryInput input, CancellationToken ct = default)
        {
            var slug = SlugRules.Normalize(rawSlug);
            var org = SlugRules.Problem(slug) == null ? await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Slug == slug, ct) : null;
            if (org == null || org.Status != OrganizationStatus.Active) throw BillingException.NotFound("Website");
            var website = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == org.OrganizationId, ct);
            if (website == null || website.Status != WebsiteStatus.Published) throw BillingException.NotFound("Website");
            if (!SubscriptionAllowsSite(org, await LatestSubscriptionAsync(org.OrganizationId, ct))) throw BillingException.NotFound("Website");
            var content = WebsiteContent.Parse(website.PublishedJson);
            if (!content.ContactEnabled || !content.ContactFormEnabled)
                throw new BillingException(404, "FORM_CLOSED", "This website isn't taking messages right now.");

            if (!string.IsNullOrEmpty(input.Website)) return;   // spam trap filled in: accept quietly, store nothing

            var errors = new Dictionary<string, string>();
            var name = WebsiteContact.Clean(input.Name, WebsiteContact.NameMax + 1);
            var email = WebsiteContact.Clean(input.Email, WebsiteContact.EmailMax + 1);
            var phone = content.ContactFormPhone ? WebsiteContact.Clean(input.Phone, WebsiteContact.PhoneMax + 1) : string.Empty;
            var subject = content.ContactFormSubject ? WebsiteContact.Clean(input.Subject, WebsiteContact.SubjectMax + 1) : string.Empty;
            var message = WebsiteContact.Clean(input.Message, WebsiteContact.MessageMax + 1);

            if (name.Length < 2) errors["name"] = "Enter your name.";
            else if (name.Length > WebsiteContact.NameMax) errors["name"] = $"Use {WebsiteContact.NameMax} characters or fewer.";
            if (!WebsiteContact.IsEmail(email)) errors["email"] = "Enter a valid email address.";
            if (phone.Length > 0 && WebsiteContact.Phone(phone) == null) errors["phone"] = "Enter a valid phone number (7–15 digits; a country code like +91 is allowed).";
            if (subject.Length > WebsiteContact.SubjectMax) errors["subject"] = $"Use {WebsiteContact.SubjectMax} characters or fewer.";
            if (message.Length < WebsiteContact.MessageMin) errors["message"] = $"Write at least {WebsiteContact.MessageMin} characters.";
            else if (message.Length > WebsiteContact.MessageMax) errors["message"] = $"Use {WebsiteContact.MessageMax} characters or fewer.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            _db.GetInTouches.Add(new GetInTouch
            {
                Name = name,
                Email = email,
                MobileNumber = phone,
                Subject = subject.Length > 0 ? subject : "Website enquiry",
                Message = message,
                CreatedDate = Now,
                OrganizationId = org.OrganizationId,
                Source = EnquirySources.InstituteSite,
            });
            await _db.SaveChangesAsync(ct);
        }

        /// <summary>
        /// Phase 6C: the institute's own draft, rendered exactly like the live site, for its admin's preview.
        /// No status or subscription check (the admin sees their draft); data is still only this institute's.
        /// </summary>
        public async Task<PublicSiteDto> GetDraftPreviewAsync(int organizationId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            var website = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == organizationId, ct);
            var content = WebsiteContent.Parse(website?.DraftJson ?? website?.PublishedJson);
            var template = content.Template ?? website?.TemplateCode ?? WebsiteTemplateCatalog.Default.Id;
            var preview = await BuildAsync(org, template, content, ct);
            preview.Theme = VisibleTheme(website?.ThemeDraftJson ?? website?.ThemePublishedJson);
            return preview;
        }

        /// <summary>A stored theme as the site uses it; the "default" theme (template look) is sent as NULL.</summary>
        private static WebsiteTheme? VisibleTheme(string? json)
        {
            var theme = WebsiteTheme.Parse(json);
            return theme == null || theme.IsDefault || theme.Colors.Count == 0 ? null : theme;
        }

        /// <summary>
        /// Website-only contact details replace the profile's (site-wide, so the footer matches); the
        /// sections themselves appear only when turned on. Nothing here is shared across institutes.
        /// </summary>
        private static void ApplyContactSections(PublicSiteDto site, WebsiteContent c)
        {
            static string? V(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            if (V(c.ContactPhone) is { } phone) site.Phone = phone;
            if (V(c.ContactEmail) is { } email) site.Email = email;
            var ownAddress = new[] { c.ContactAddress, c.ContactCity, c.ContactState, c.ContactCountry }.Select(V).Where(p => p != null).ToList();
            if (ownAddress.Count > 0) site.Address = string.Join(", ", ownAddress);
            if (V(c.ContactCity) is { } city) site.City = city;

            if (c.ContactEnabled)
            {
                site.Contact = new PublicSiteContactDto
                {
                    Heading = V(c.ContactHeading) ?? WebsiteContact.DefaultContactHeading,
                    Description = V(c.ContactDescription) ?? WebsiteContact.DefaultContactDescription,
                    Person = V(c.ContactPerson),
                    Phone = site.Phone,
                    Email = site.Email,
                    Address = site.Address,
                    WhatsApp = V(c.ContactWhatsApp),
                    MapsUrl = V(c.ContactMapsUrl),
                    Form = c.ContactFormEnabled
                        ? new PublicSiteContactFormDto { Phone = c.ContactFormPhone, Subject = c.ContactFormSubject, SubmitText = V(c.ContactFormSubmitText) ?? WebsiteContact.DefaultSubmitText }
                        : null,
                };
            }

            if (c.GetInTouchEnabled)
            {
                var action = c.GetInTouchButtonAction ?? "contact";
                var link = action switch
                {
                    "phone" when site.Phone != null => "tel:" + new string(site.Phone.Where(ch => char.IsDigit(ch) || ch == '+').ToArray()),
                    "email" when site.Email != null => "mailto:" + site.Email,
                    "whatsapp" when V(c.ContactWhatsApp) is { } wa => "https://wa.me/" + wa,
                    _ => null,
                };
                site.GetInTouch = new PublicSiteGetInTouchDto
                {
                    Heading = V(c.GetInTouchHeading) ?? WebsiteContact.DefaultGetInTouchHeading,
                    Description = V(c.GetInTouchDescription) ?? WebsiteContact.DefaultGetInTouchDescription,
                    Message = V(c.GetInTouchMessage),
                    ButtonText = V(c.GetInTouchButtonText) ?? WebsiteContact.DefaultGetInTouchButton,
                    ButtonAction = link != null ? action : "contact",
                    ButtonLink = link,
                };
            }
        }

        private async Task<PublicSiteDto> BuildAsync(Organization org, string templateCode, WebsiteContent content, CancellationToken ct)
        {
            var site = new PublicSiteDto
            {
                Slug = org.Slug ?? string.Empty,
                Template = await EffectiveTemplateAsync(org.OrganizationId, templateCode, ct),
                OrganizationId = org.OrganizationId,
                Name = org.OrganizationName,
                Description = org.Description,
                LogoUrl = org.LogoUrl,
                City = org.City,
                Address = string.Join(", ", new[] { org.Address, org.City, org.State, org.PinCode }.Where(p => !string.IsNullOrWhiteSpace(p))),
                Phone = org.Phone,
                Email = org.Email,
            };
            if (string.IsNullOrEmpty(site.Address)) site.Address = null;
            site.Tagline = content.Tagline;
            site.About = content.About;
            site.BannerUrl = content.BannerUrl;
            site.ShowHowToJoin = content.ShowHowToJoin;
            site.SeoTitle = content.SeoTitle;
            site.SeoDescription = content.SeoDescription;
            if (!content.ShowPhone) site.Phone = null;
            if (!content.ShowEmail) site.Email = null;
            if (!content.ShowAddress) site.Address = null;
            ApplyContactSections(site, content);

            var orgId = org.OrganizationId;
            site.Courses = await _db.Courses.AsNoTracking()
                .Where(c => c.OrganizationId == orgId && c.Status && c.IsPublic && !c.IsArchived)
                .OrderBy(c => c.CourseName)
                .Select(c => new PublicSiteCourseDto
                {
                    Id = c.CourseId, Title = c.CourseName, Description = c.Description, Level = c.Level,
                    Duration = c.Duration, Fee = c.Price, PosterUrl = c.PosterUrl,
                })
                .ToListAsync(ct);

            site.Testimonials = await _db.OrganizationTestimonials.AsNoTracking()
                .Where(t => t.OrganizationId == orgId && t.IsPublished)
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id).Take(12)
                .Select(t => new PublicSiteTestimonialDto { Name = t.AuthorName, Detail = t.AuthorDetail, Quote = t.Quote })
                .ToListAsync(ct);
            site.Mentors = await _db.Mentors.AsNoTracking()
                .Where(m => m.OrganizationId == orgId && m.Status && m.ShowOnWebsite)
                .OrderBy(m => m.FirstName).ThenBy(m => m.LastName).Take(12)
                .Select(m => new PublicSiteMentorDto { Name = (m.FirstName + " " + m.LastName).Trim(), Title = m.PublicTitle, Bio = m.PublicBio })
                .ToListAsync(ct);

            if (!content.ShowBatches) return site;
            var courseIds = site.Courses.Select(c => c.Id).ToList();
            var today = Now.Date;
            var batches = await _db.Batches.AsNoTracking()
                .Where(b => b.OrganizationId == orgId && courseIds.Contains(b.CourseId)
                            && (b.Status == BatchStatus.Upcoming || b.Status == BatchStatus.Active)
                            && b.EnrolledStudents < b.Capacity && b.EndDate >= today)
                .OrderBy(b => b.StartDate).Take(12)
                .Select(b => new { b.BatchId, b.CourseId, b.BatchName, b.StartDate, b.BatchType, b.Capacity, b.EnrolledStudents })
                .ToListAsync(ct);
            var titles = site.Courses.ToDictionary(c => c.Id, c => c.Title);
            site.Batches = batches.Select(b => new PublicSiteBatchDto
            {
                Id = b.BatchId, CourseId = b.CourseId, Course = titles[b.CourseId], Name = b.BatchName, Start = b.StartDate,
                Mode = b.BatchType.ToString(), SeatsLeft = Math.Max(0, b.Capacity - b.EnrolledStudents),
            }).ToList();
            return site;
        }

        private Task<Subscription?> LatestSubscriptionAsync(int organizationId, CancellationToken ct) =>
            _db.Subscriptions.AsNoTracking().Include(s => s.Plan)
                .Where(s => s.OrganizationId == organizationId)
                .OrderByDescending(s => s.SubscriptionId)
                .FirstOrDefaultAsync(ct);

        /// <summary>Same rule as staff access: Legacy institutes and those without a subscription stay online.</summary>
        private bool SubscriptionAllowsSite(Organization org, Subscription? subscription)
        {
            if (org.SubscriptionPolicy == OrganizationSubscriptionPolicy.Legacy || subscription == null) return true;
            var effective = SubscriptionRules.EffectiveStatus(subscription, subscription.Plan?.GraceDays ?? 0, Now);
            return SubscriptionRules.Access(effective) != EffectiveAccess.Restricted;
        }

        /// <summary>
        /// The template the site renders with: the chosen one while the institute is entitled to it, otherwise
        /// the first design it is entitled to. The chosen one is kept, so regaining the design restores it.
        /// Entitlement is decided by the same evaluator the Website editor uses (EntitlementService: Legacy
        /// institutes, Super Admin overrides and features kept at renewal included), so a design the editor
        /// offers and saves is never silently swapped for another one on the preview or the live site.
        /// </summary>
        private async Task<string> EffectiveTemplateAsync(int organizationId, string? chosen, CancellationToken ct)
        {
            var chosenTemplate = WebsiteTemplateCatalog.Find(chosen) ?? WebsiteTemplateCatalog.Default;
            var entitlements = await EntitlementService.EvaluateAsync(_db, organizationId, Now, ct);
            if (entitlements.IsEnabled(chosenTemplate.FeatureCode)) return chosenTemplate.Id;
            return WebsiteTemplateCatalog.All.FirstOrDefault(t => entitlements.IsEnabled(t.FeatureCode))?.Id ?? WebsiteTemplateCatalog.Default.Id;
        }

        // ---------------- Super Admin ----------------

        public async Task<OrganizationWebsiteAdminDto> GetAdminAsync(int organizationId, CancellationToken ct = default)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            var website = await _db.OrganizationWebsites.AsNoTracking().FirstOrDefaultAsync(w => w.OrganizationId == organizationId, ct);
            var subscription = await LatestSubscriptionAsync(organizationId, ct);

            string? reason = null;
            if (website == null) reason = "No website has been set up for this institute.";
            else if (string.IsNullOrEmpty(org.Slug)) reason = "No website address yet.";
            else if (org.Status != OrganizationStatus.Active) reason = $"The institute is {org.Status}.";
            else if (website.Status == WebsiteStatus.Draft) reason = "Not published by the institute yet.";
            else if (website.Status == WebsiteStatus.Offline) reason = "Taken offline by Kini EduHub.";
            else if (!SubscriptionAllowsSite(org, subscription)) reason = "The subscription has ended (past its grace period); visitors see a renewal message.";

            return new OrganizationWebsiteAdminDto
            {
                OrganizationId = organizationId,
                Slug = org.Slug,
                TemplateCode = website?.TemplateCode,
                EffectiveTemplate = website == null ? null : await EffectiveTemplateAsync(organizationId, website.TemplateCode, ct),
                Status = website?.Status.ToString(),
                PublishedAt = website?.PublishedAt,
                Live = reason == null,
                NotLiveReason = reason,
                PreviousSlugs = await _db.OrganizationSlugRedirects.AsNoTracking().Where(r => r.OrganizationId == organizationId)
                    .OrderByDescending(r => r.CreatedAt).Select(r => r.OldSlug).ToListAsync(ct),
            };
        }

        /// <summary>Sets or changes the website address. The old address keeps working as a redirect.</summary>
        public async Task<WebsiteAddressCheckDto> CheckAddressAsync(string? raw, CancellationToken ct = default)
        {
            var slug = SlugRules.Normalize(raw);
            var result = new WebsiteAddressCheckDto { Address = slug, Message = SlugRules.Problem(slug) };
            if (result.Message != null) return result;
            if (await SlugRules.IsTakenAsync(_db, slug, null, ct))
            {
                result.Message = SlugRules.TakenMessage;
                result.Suggestion = await SlugRules.SuggestAsync(_db, slug, ct);
                return result;
            }
            result.Available = true;
            return result;
        }

        public async Task<OrganizationWebsiteAdminDto> SetSlugAsync(int organizationId, string? rawSlug, int superAdminId, CancellationToken ct = default)
        {
            var slug = SlugRules.Normalize(rawSlug);
            var problem = SlugRules.Problem(slug);
            if (problem != null) throw BillingException.Invalid("slug", problem);

            var org = await _db.Organizations.FirstOrDefaultAsync(o => o.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Organization");
            if (org.Slug == slug) return await GetAdminAsync(organizationId, ct);

            if (await SlugRules.IsTakenAsync(_db, slug, organizationId, ct))
                throw new BillingException(409, "SLUG_TAKEN", SlugRules.TakenMessage, new() { ["slug"] = SlugRules.TakenMessage });

            // Going back to one of its own old addresses: that address is no longer a redirect.
            var ownRedirect = await _db.OrganizationSlugRedirects.FirstOrDefaultAsync(r => r.OldSlug == slug && r.OrganizationId == organizationId, ct);
            if (ownRedirect != null) _db.OrganizationSlugRedirects.Remove(ownRedirect);
            if (!string.IsNullOrEmpty(org.Slug))
                _db.OrganizationSlugRedirects.Add(new OrganizationSlugRedirect { OldSlug = org.Slug, OrganizationId = organizationId, CreatedAt = Now });

            var previous = org.Slug;
            org.Slug = slug;
            _audit?.Add("Organization.WebsiteAddressChanged", superAdminId, null,
                $"{org.OrganizationName}: {(previous ?? "(none)")} -> {slug}", "Organization", organizationId.ToString());
            await _db.SaveChangesAsync(ct);
            return await GetAdminAsync(organizationId, ct);
        }

        /// <summary>Super Admin takes a published site offline (6D), or restores a site it took offline.</summary>
        public async Task<OrganizationWebsiteAdminDto> SetOfflineAsync(int organizationId, bool offline, string? reason, int superAdminId, CancellationToken ct = default)
        {
            var website = await _db.OrganizationWebsites.Include(w => w.Organization).FirstOrDefaultAsync(w => w.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Website");
            if (offline)
            {
                if (string.IsNullOrWhiteSpace(reason)) throw BillingException.Invalid("reason", "Give a reason for taking the website offline.");
                if (website.Status != WebsiteStatus.Published) throw new BillingException(409, "NOT_PUBLISHED", "Only a published website can be taken offline.");
                website.Status = WebsiteStatus.Offline;
            }
            else
            {
                if (website.Status != WebsiteStatus.Offline) throw new BillingException(409, "NOT_OFFLINE", "This website isn't offline.");
                // Back to how the institute left it: published if it had been published, otherwise a draft.
                website.Status = website.PublishedAt != null ? WebsiteStatus.Published : WebsiteStatus.Draft;
            }
            website.UpdatedAt = Now;
            website.ConcurrencyStamp = Guid.NewGuid().ToString("N");
            _audit?.Add(offline ? "Organization.WebsiteTakenOffline" : "Organization.WebsiteRestored", superAdminId, null,
                $"{website.Organization?.OrganizationName}{(offline ? ": " + reason!.Trim() : string.Empty)}", "Organization", organizationId.ToString());
            await _db.SaveChangesAsync(ct);
            return await GetAdminAsync(organizationId, ct);
        }
    }
}
