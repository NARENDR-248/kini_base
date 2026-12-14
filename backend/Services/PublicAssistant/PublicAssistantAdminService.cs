using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.PublicAssistant;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Services.PublicAssistant
{
    public sealed class PublicAssistantSettingsInput
    {
        public bool IsEnabled { get; set; } = true;
        public string? AssistantName { get; set; }
        public string? Subtitle { get; set; }
        public string? WelcomeMessage { get; set; }
        public string? Placeholder { get; set; }
        public string? PrimaryColor { get; set; }
        public string? AccentColor { get; set; }
        public List<string>? SuggestedQuestions { get; set; }
        public string? AdmissionInfo { get; set; }
        public bool LeadCaptureEnabled { get; set; } = true;
        public bool ShowSyllabus { get; set; } = true;
    }

    public sealed class PublicAssistantUsageDto
    {
        public int RequestsToday { get; set; }
        /// <summary>0 = no limit.</summary>
        public int DailyRequestLimit { get; set; }
        public int TokensToday { get; set; }
        public int DailyTokenLimit { get; set; }
    }

    public sealed class PublicAssistantSettingsDto
    {
        /// <summary>What the institute saved (empty = "use the default").</summary>
        public PublicAssistantSettingsInput Saved { get; set; } = new();
        /// <summary>What visitors see right now, defaults filled in.</summary>
        public PublicAssistantConfigDto Effective { get; set; } = new();
        /// <summary>What visitors would see with every field left empty (for the form's placeholders and live preview).</summary>
        public PublicAssistantConfigDto Defaults { get; set; } = new();
        /// <summary>Whether visitors can reach the assistant on the institute's website, and if not, why.</summary>
        public bool Live { get; set; }
        public string? NotLiveReason { get; set; }
        public string? WebsiteSlug { get; set; }
        public PublicAssistantUsageDto Usage { get; set; } = new();
        public DateTime? UpdatedAt { get; set; }
    }

    public sealed class PublicAssistantFaqInput
    {
        public string? Question { get; set; }
        public string? Answer { get; set; }
        public bool IsPublished { get; set; } = true;
        public int SortOrder { get; set; }
    }

    public sealed class PublicAssistantFaqDto
    {
        public int Id { get; set; }
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public bool IsPublished { get; set; }
        public int SortOrder { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public sealed class PublicAssistantConversationDto
    {
        public int Id { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime LastActiveAt { get; set; }
        public int Questions { get; set; }
        public string? FirstQuestion { get; set; }
        public bool HasLead { get; set; }
        public List<PublicAssistantConversationMessageDto>? Messages { get; set; }
    }

    public sealed class PublicAssistantConversationMessageDto
    {
        public int Id { get; set; }
        public string Sender { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public string? Intent { get; set; }
        public List<string> CardTypes { get; set; } = new();
        public int Feedback { get; set; }
        public string? FailureCode { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public sealed class PublicAssistantLeadDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string Subject { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public sealed class PublicAssistantPage<T>
    {
        public List<T> Items { get; set; } = new();
        public int Total { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }

    public sealed class PublicAssistantCountDto
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public sealed class PublicAssistantDayDto
    {
        public string Date { get; set; } = string.Empty;
        public int Conversations { get; set; }
        public int Questions { get; set; }
        public int Leads { get; set; }
    }

    public sealed class PublicAssistantAnalyticsDto
    {
        public string Range { get; set; } = "30d";
        public int Conversations { get; set; }
        public int Questions { get; set; }
        public int Leads { get; set; }
        /// <summary>Leads per 100 conversations; null when there were no conversations.</summary>
        public decimal? LeadRate { get; set; }
        public int HelpfulVotes { get; set; }
        public int NotHelpfulVotes { get; set; }
        /// <summary>Answers written from data only because the AI was unavailable, failed or over budget.</summary>
        public int AnswersWithoutAi { get; set; }
        public int BlockedQuestions { get; set; }
        public long Tokens { get; set; }
        public decimal? CostUsd { get; set; }
        public List<PublicAssistantCountDto> Topics { get; set; } = new();
        public List<PublicAssistantDayDto> Days { get; set; } = new();
        public PublicAssistantUsageDto Usage { get; set; } = new();
    }

    /// <summary>
    /// The institute's own view of its public assistant: settings, FAQs, conversations, leads and analytics.
    /// Every method takes the institute id resolved from the signed-in token by the controller and filters on it;
    /// an id of another institute's FAQ or conversation is "not found".
    /// </summary>
    public class PublicAssistantAdminService
    {
        private readonly ApplicationDbContext _db;
        private readonly InstituteSiteService _sites;
        private readonly PublicAssistantOptions _options;
        private readonly Func<DateTime> _clock;

        public PublicAssistantAdminService(ApplicationDbContext db, InstituteSiteService sites, IOptions<PublicAssistantOptions> options, Func<DateTime>? clock = null)
        {
            _db = db;
            _sites = sites;
            _options = options.Value;
            _clock = clock ?? (() => DateTime.UtcNow);
        }

        // ── Settings ────────────────────────────────────────────────────────────────────────────────────────

        public async Task<PublicAssistantSettingsDto> GetSettingsAsync(int organizationId, CancellationToken ct = default)
        {
            var settings = await _db.PublicAssistantSettings.AsNoTracking().FirstOrDefaultAsync(s => s.OrganizationId == organizationId, ct);
            // The institute's own draft data, exactly as its website preview builds it (only this institute's).
            var site = await _sites.GetDraftPreviewAsync(organizationId, ct);
            var admin = await _sites.GetAdminAsync(organizationId, ct);
            var enabled = settings?.IsEnabled ?? true;
            var now = _clock();
            return new PublicAssistantSettingsDto
            {
                Saved = new PublicAssistantSettingsInput
                {
                    IsEnabled = enabled,
                    AssistantName = settings?.AssistantName,
                    Subtitle = settings?.Subtitle,
                    WelcomeMessage = settings?.WelcomeMessage,
                    Placeholder = settings?.Placeholder,
                    PrimaryColor = settings?.PrimaryColor,
                    AccentColor = settings?.AccentColor,
                    SuggestedQuestions = PublicAssistantDefaults.Questions(settings?.SuggestedQuestionsJson),
                    AdmissionInfo = settings?.AdmissionInfo,
                    LeadCaptureEnabled = settings?.LeadCaptureEnabled ?? true,
                    ShowSyllabus = settings?.ShowSyllabus ?? true,
                },
                Effective = PublicAssistantDefaults.Config(site, settings, mainSite: false, _options.MaxInputChars),
                Defaults = PublicAssistantDefaults.Config(site, null, mainSite: false, _options.MaxInputChars),
                Live = _options.Enabled && enabled && admin.Live,
                NotLiveReason = !_options.Enabled ? "The assistant is turned off for all institutes by Kini EduHub."
                    : !enabled ? "The assistant is turned off."
                    : admin.Live ? null : $"Your website isn't live: {admin.NotLiveReason}",
                WebsiteSlug = admin.Slug,
                Usage = await UsageAsync(organizationId, now, ct),
                UpdatedAt = settings?.UpdatedAt,
            };
        }

        private async Task<PublicAssistantUsageDto> UsageAsync(int organizationId, DateTime now, CancellationToken ct)
        {
            var limits = await PublicAssistantService.LimitsAsync(_db, _options, organizationId, ct);
            var usage = await PublicAssistantService.UsageTodayAsync(_db, organizationId, now, ct);
            return new PublicAssistantUsageDto { RequestsToday = usage.Requests, DailyRequestLimit = limits.Requests, TokensToday = usage.Tokens, DailyTokenLimit = limits.Tokens };
        }

        public async Task<PublicAssistantSettingsDto> SaveSettingsAsync(int organizationId, PublicAssistantSettingsInput input, string actor, CancellationToken ct = default)
        {
            var errors = new Dictionary<string, string>();
            string? Text(string? value, int max, string field)
            {
                var s = WebsiteContact.Clean(value, max + 1);
                if (s.Length > max) errors[field] = $"Use {max} characters or fewer.";
                return s.Length == 0 ? null : s;
            }
            string? Color(string? value, string field)
            {
                var s = (value ?? string.Empty).Trim();
                if (s.Length == 0) return null;
                if (!PublicAssistantDefaults.IsHexColor(s)) { errors[field] = "Use a colour like #1E3A8A."; return null; }
                return s.ToUpperInvariant();
            }

            var name = Text(input.AssistantName, 60, "assistantName");
            var subtitle = Text(input.Subtitle, 80, "subtitle");
            var welcome = Text(input.WelcomeMessage, 400, "welcomeMessage");
            var placeholder = Text(input.Placeholder, 80, "placeholder");
            var admission = Text(input.AdmissionInfo, 3000, "admissionInfo");
            var primary = Color(input.PrimaryColor, "primaryColor");
            var accent = Color(input.AccentColor, "accentColor");
            var questions = (input.SuggestedQuestions ?? new()).Select(q => WebsiteContact.Clean(q, 81).Replace("\n", " ")).Where(q => q.Length > 0).ToList();
            if (questions.Count > PublicAssistantDefaults.MaxSuggestedQuestions) errors["suggestedQuestions"] = $"Add up to {PublicAssistantDefaults.MaxSuggestedQuestions} questions.";
            else if (questions.Any(q => q.Length > 80)) errors["suggestedQuestions"] = "Keep each question to 80 characters or fewer.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var now = _clock();
            var settings = await _db.PublicAssistantSettings.FirstOrDefaultAsync(s => s.OrganizationId == organizationId, ct);
            if (settings == null)
            {
                if (!await _db.Organizations.AnyAsync(o => o.OrganizationId == organizationId, ct)) throw BillingException.NotFound("Organization");
                settings = new PublicAssistantSettings { OrganizationId = organizationId, CreatedAt = now };
                _db.PublicAssistantSettings.Add(settings);
            }
            settings.IsEnabled = input.IsEnabled;
            settings.AssistantName = name;
            settings.Subtitle = subtitle;
            settings.WelcomeMessage = welcome;
            settings.Placeholder = placeholder;
            settings.PrimaryColor = primary;
            settings.AccentColor = accent;
            settings.SuggestedQuestionsJson = questions.Count > 0 ? JsonSerializer.Serialize(questions) : null;
            settings.AdmissionInfo = admission;
            settings.LeadCaptureEnabled = input.LeadCaptureEnabled;
            settings.ShowSyllabus = input.ShowSyllabus;
            settings.UpdatedAt = now;
            settings.UpdatedBy = PublicAssistantDefaults.Cut(actor, 59);
            await _db.SaveChangesAsync(ct);
            return await GetSettingsAsync(organizationId, ct);
        }

        // ── FAQs ────────────────────────────────────────────────────────────────────────────────────────────

        private static PublicAssistantFaqDto ToDto(PublicAssistantFaq f) => new()
        {
            Id = f.Id, Question = f.Question, Answer = f.Answer, IsPublished = f.IsPublished, SortOrder = f.SortOrder, UpdatedAt = f.UpdatedAt,
        };

        public async Task<List<PublicAssistantFaqDto>> FaqsAsync(int organizationId, CancellationToken ct = default) =>
            (await _db.PublicAssistantFaqs.AsNoTracking().Where(f => f.OrganizationId == organizationId)
                .OrderBy(f => f.SortOrder).ThenBy(f => f.Id).ToListAsync(ct)).Select(ToDto).ToList();

        private static (string Question, string Answer) Validate(PublicAssistantFaqInput input)
        {
            var errors = new Dictionary<string, string>();
            var question = WebsiteContact.Clean(input.Question, 201).Replace("\n", " ");
            var answer = WebsiteContact.Clean(input.Answer, 1501);
            if (question.Length < 5) errors["question"] = "Write the question (at least 5 characters).";
            else if (question.Length > 200) errors["question"] = "Use 200 characters or fewer.";
            if (answer.Length < 2) errors["answer"] = "Write the answer.";
            else if (answer.Length > 1500) errors["answer"] = "Use 1500 characters or fewer.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);
            return (question, answer);
        }

        public async Task<PublicAssistantFaqDto> AddFaqAsync(int organizationId, PublicAssistantFaqInput input, CancellationToken ct = default)
        {
            var (question, answer) = Validate(input);
            if (await _db.PublicAssistantFaqs.CountAsync(f => f.OrganizationId == organizationId, ct) >= PublicAssistantDefaults.MaxFaqs)
                throw new BillingException(409, "FAQ_LIMIT", $"You can add up to {PublicAssistantDefaults.MaxFaqs} questions.");
            var now = _clock();
            var faq = new PublicAssistantFaq
            {
                OrganizationId = organizationId, Question = question, Answer = answer, IsPublished = input.IsPublished,
                SortOrder = Math.Clamp(input.SortOrder, 0, 9999), CreatedAt = now, UpdatedAt = now,
            };
            _db.PublicAssistantFaqs.Add(faq);
            await _db.SaveChangesAsync(ct);
            return ToDto(faq);
        }

        private async Task<PublicAssistantFaq> OwnFaqAsync(int organizationId, int id, CancellationToken ct) =>
            await _db.PublicAssistantFaqs.FirstOrDefaultAsync(f => f.Id == id && f.OrganizationId == organizationId, ct)
            ?? throw BillingException.NotFound("Question");

        public async Task<PublicAssistantFaqDto> UpdateFaqAsync(int organizationId, int id, PublicAssistantFaqInput input, CancellationToken ct = default)
        {
            var (question, answer) = Validate(input);
            var faq = await OwnFaqAsync(organizationId, id, ct);
            faq.Question = question;
            faq.Answer = answer;
            faq.IsPublished = input.IsPublished;
            faq.SortOrder = Math.Clamp(input.SortOrder, 0, 9999);
            faq.UpdatedAt = _clock();
            await _db.SaveChangesAsync(ct);
            return ToDto(faq);
        }

        public async Task DeleteFaqAsync(int organizationId, int id, CancellationToken ct = default)
        {
            _db.PublicAssistantFaqs.Remove(await OwnFaqAsync(organizationId, id, ct));
            await _db.SaveChangesAsync(ct);
        }

        // ── Conversations ───────────────────────────────────────────────────────────────────────────────────

        private static (int Page, int Size) Paging(int page, int pageSize) => (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));

        public async Task<PublicAssistantPage<PublicAssistantConversationDto>> ConversationsAsync(int organizationId, int page, int pageSize, CancellationToken ct = default)
        {
            var (p, size) = Paging(page, pageSize);
            var query = _db.PublicAssistantSessions.AsNoTracking().Where(s => s.OrganizationId == organizationId && s.MessageCount > 0);
            var total = await query.CountAsync(ct);
            var sessions = await query.OrderByDescending(s => s.LastActiveAt).Skip((p - 1) * size).Take(size)
                .Select(s => new { s.Id, s.CreatedAt, s.LastActiveAt, s.MessageCount, s.LeadCount }).ToListAsync(ct);
            var ids = sessions.Select(s => s.Id).ToList();
            var firsts = (await _db.PublicAssistantMessages.AsNoTracking()
                    .Where(m => ids.Contains(m.SessionId) && m.OrganizationId == organizationId && m.Sender == "visitor")
                    .OrderBy(m => m.Id).Select(m => new { m.SessionId, m.Content }).ToListAsync(ct))
                .GroupBy(m => m.SessionId).ToDictionary(g => g.Key, g => g.First().Content);
            return new PublicAssistantPage<PublicAssistantConversationDto>
            {
                Total = total, Page = p, PageSize = size,
                Items = sessions.Select(s => new PublicAssistantConversationDto
                {
                    Id = s.Id, StartedAt = s.CreatedAt, LastActiveAt = s.LastActiveAt, Questions = s.MessageCount, HasLead = s.LeadCount > 0,
                    FirstQuestion = firsts.TryGetValue(s.Id, out var q) ? PublicAssistantDefaults.Cut(q, 140) : null,
                }).ToList(),
            };
        }

        public async Task<PublicAssistantConversationDto> ConversationAsync(int organizationId, int id, CancellationToken ct = default)
        {
            var session = await _db.PublicAssistantSessions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id && s.OrganizationId == organizationId, ct)
                ?? throw BillingException.NotFound("Conversation");
            var messages = await _db.PublicAssistantMessages.AsNoTracking()
                .Where(m => m.SessionId == session.Id && m.OrganizationId == organizationId).OrderBy(m => m.Id).ToListAsync(ct);
            return new PublicAssistantConversationDto
            {
                Id = session.Id, StartedAt = session.CreatedAt, LastActiveAt = session.LastActiveAt, Questions = session.MessageCount, HasLead = session.LeadCount > 0,
                FirstQuestion = messages.FirstOrDefault(m => m.Sender == "visitor")?.Content,
                Messages = messages.Select(m => new PublicAssistantConversationMessageDto
                {
                    Id = m.Id, Sender = m.Sender, Content = m.Content, Intent = m.Intent, Feedback = m.Feedback, FailureCode = m.FailureCode, CreatedAt = m.CreatedAt,
                    CardTypes = PublicAssistantService.ParseCards(m.CardsJson).Select(c => c.Type).ToList(),
                }).ToList(),
            };
        }

        // ── Leads (the institute's existing enquiry rows that came from the assistant) ──────────────────────

        private IQueryable<GetInTouch> Leads(int organizationId) =>
            _db.GetInTouches.AsNoTracking().Where(e => e.OrganizationId == organizationId && e.Source == EnquirySources.AiAssistant);

        public async Task<PublicAssistantPage<PublicAssistantLeadDto>> LeadsAsync(int organizationId, int page, int pageSize, CancellationToken ct = default)
        {
            var (p, size) = Paging(page, pageSize);
            var query = Leads(organizationId);
            return new PublicAssistantPage<PublicAssistantLeadDto>
            {
                Total = await query.CountAsync(ct), Page = p, PageSize = size,
                Items = await query.OrderByDescending(e => e.CreatedDate).ThenByDescending(e => e.Id).Skip((p - 1) * size).Take(size)
                    .Select(e => new PublicAssistantLeadDto
                    {
                        Id = e.Id, Name = e.Name, Email = e.Email == "" ? null : e.Email, Phone = e.MobileNumber == "" ? null : e.MobileNumber,
                        Subject = e.Subject, Message = e.Message, Status = e.Status, CreatedAt = e.CreatedDate,
                    }).ToListAsync(ct),
            };
        }

        // ── Analytics ───────────────────────────────────────────────────────────────────────────────────────

        public async Task<PublicAssistantAnalyticsDto> AnalyticsAsync(int organizationId, string? range, CancellationToken ct = default)
        {
            var now = _clock();
            var (key, days) = range switch { "7d" => ("7d", 7), "90d" => ("90d", 90), _ => ("30d", 30) };
            var from = now.Date.AddDays(-(days - 1));

            var sessions = await _db.PublicAssistantSessions.AsNoTracking()
                .Where(s => s.OrganizationId == organizationId && s.MessageCount > 0 && s.CreatedAt >= from)
                .Select(s => s.CreatedAt).ToListAsync(ct);
            var messages = await _db.PublicAssistantMessages.AsNoTracking()
                .Where(m => m.OrganizationId == organizationId && m.CreatedAt >= from)
                .Select(m => new { m.Sender, m.Intent, m.Feedback, m.FailureCode, m.PromptTokens, m.CompletionTokens, m.CostUsd, m.CreatedAt })
                .ToListAsync(ct);
            var leads = await Leads(organizationId).Where(e => e.CreatedDate >= from).Select(e => e.CreatedDate).ToListAsync(ct);

            var answers = messages.Where(m => m.Sender == "assistant").ToList();
            var questions = messages.Where(m => m.Sender == "visitor").ToList();
            var costs = answers.Where(m => m.CostUsd != null).Select(m => m.CostUsd!.Value).ToList();
            return new PublicAssistantAnalyticsDto
            {
                Range = key,
                Conversations = sessions.Count,
                Questions = questions.Count,
                Leads = leads.Count,
                LeadRate = sessions.Count == 0 ? null : Math.Round(leads.Count * 100m / sessions.Count, 1),
                HelpfulVotes = answers.Count(m => m.Feedback > 0),
                NotHelpfulVotes = answers.Count(m => m.Feedback < 0),
                AnswersWithoutAi = answers.Count(m => m.FailureCode is "AI_UNAVAILABLE" or "AI_FAILED" or "AI_BUDGET_EXCEEDED" or "AI_ANSWER_REJECTED"),
                BlockedQuestions = answers.Count(m => m.FailureCode == "BLOCKED"),
                Tokens = answers.Sum(m => (long)((m.PromptTokens ?? 0) + (m.CompletionTokens ?? 0))),
                CostUsd = costs.Count == 0 ? null : costs.Sum(),
                Topics = answers.Where(m => m.Intent != null).GroupBy(m => m.Intent!)
                    .Select(g => new PublicAssistantCountDto { Label = g.Key, Count = g.Count() })
                    .OrderByDescending(t => t.Count).ThenBy(t => t.Label).ToList(),
                Days = Enumerable.Range(0, days).Select(i => from.AddDays(i)).Select(day => new PublicAssistantDayDto
                {
                    Date = day.ToString("yyyy-MM-dd"),
                    Conversations = sessions.Count(s => s.Date == day),
                    Questions = questions.Count(m => m.CreatedAt.Date == day),
                    Leads = leads.Count(l => l.Date == day),
                }).ToList(),
                Usage = await UsageAsync(organizationId, now, ct),
            };
        }
    }
}
