using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;
using TalentSphereAPI.Models.PublicAssistant;
using TalentSphereAPI.Services.Assistant;
using TalentSphereAPI.Services.Billing;
using TalentSphereAPI.Services.Interview.Ai;
using TalentSphereAPI.Services.Websites;

namespace TalentSphereAPI.Services.PublicAssistant
{
    public interface IPublicAssistantService
    {
        Task<PublicAssistantConfigDto> ConfigAsync(string? slug, CancellationToken ct = default);
        Task<PublicAssistantSessionDto> SessionAsync(string? slug, string? existingToken, string visitorAddress, CancellationToken ct = default);
        Task<PublicAssistantReplyDto> ChatAsync(string? slug, PublicAssistantChatInput input, string visitorAddress, CancellationToken ct = default);
        Task SubmitLeadAsync(string? slug, PublicAssistantLeadInput input, CancellationToken ct = default);
        Task FeedbackAsync(string? slug, PublicAssistantFeedbackInput input, CancellationToken ct = default);
    }

    /// <summary>
    /// The one engine behind every institute's public AI admission assistant.
    ///
    /// Tenant isolation: the institute is resolved here, on the server, from the website address (slug) or, for the
    /// main site, from PublicSite:OrganizationId. Requests carry no organization id. Sessions, messages, FAQs and
    /// leads are always read and written with that resolved id, so a session token or message id from one
    /// institute is "not found" at another.
    ///
    /// Grounding: the only data the assistant has is what the institute already publishes (InstituteSiteService:
    /// public courses, open batches, opted-in mentors, shown contact details) plus its published FAQs, admission
    /// text and, when allowed, module names. There are no tools and no private data, so nothing private can leak.
    /// Cards are built from that data here; the model only writes the short text above them. When the AI is off,
    /// failing or over budget, the text is a plain summary of the same data.
    /// </summary>
    public class PublicAssistantService : IPublicAssistantService
    {
        internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };

        private readonly ApplicationDbContext _db;
        private readonly InstituteSiteService _sites;
        private readonly IAiChatProvider _provider;
        private readonly IAssistantModelSettings _copilotModel;
        private readonly PublicAssistantThrottle _throttle;
        private readonly PublicAssistantOptions _options;
        private readonly int _mainSiteOrganizationId;
        private readonly ILogger<PublicAssistantService> _logger;
        private readonly Func<DateTime> _clock;

        public PublicAssistantService(ApplicationDbContext db, InstituteSiteService sites, IAiChatProvider provider, IAssistantModelSettings copilotModel,
            PublicAssistantThrottle throttle, IOptions<PublicAssistantOptions> options, IOptions<PublicSiteOptions> publicSite,
            ILogger<PublicAssistantService> logger, Func<DateTime>? clock = null)
        {
            _db = db;
            _sites = sites;
            _provider = provider;
            _copilotModel = copilotModel;
            _throttle = throttle;
            _options = options.Value;
            _mainSiteOrganizationId = publicSite.Value.OrganizationId;
            _logger = logger;
            _clock = clock ?? (() => DateTime.UtcNow);
        }

        private string? Model => string.IsNullOrWhiteSpace(_options.Model) ? _copilotModel.Model : _options.Model;
        private bool AiAvailable => _options.AiEnabled && Model != null && _provider.IsConfigured;
        private TimeSpan Window => TimeSpan.FromSeconds(Math.Max(1, _options.WindowSeconds));

        // ── The institute ───────────────────────────────────────────────────────────────────────────────────

        private sealed record Institute(PublicSiteDto Site, PublicAssistantSettings? Settings, bool MainSite)
        {
            public int OrganizationId => Site.OrganizationId;
            public bool Enabled => Settings?.IsEnabled ?? true;
        }

        private static BillingException NotFound() => new(404, "ASSISTANT_NOT_FOUND", "This assistant is not available.");

        /// <summary>
        /// slug = an institute website address; null = the main site. Anything that is not a live site is
        /// "not found", with the same answer for unknown, unpublished, suspended and expired institutes.
        /// </summary>
        private async Task<Institute> ResolveAsync(string? slug, CancellationToken ct)
        {
            if (!_options.Enabled) throw NotFound();
            var mainSite = slug == null;
            var result = mainSite ? await _sites.GetMainSiteAsync(_mainSiteOrganizationId, ct) : await _sites.GetPublicSiteAsync(slug, ct);
            if (result.Outcome != PublicSiteOutcome.Online || result.Site == null) throw NotFound();
            var organizationId = result.Site.OrganizationId;
            var settings = await _db.PublicAssistantSettings.AsNoTracking().FirstOrDefaultAsync(s => s.OrganizationId == organizationId, ct);
            return new Institute(result.Site, settings, mainSite);
        }

        private async Task<Institute> EnabledAsync(string? slug, CancellationToken ct)
        {
            var institute = await ResolveAsync(slug, ct);
            return institute.Enabled ? institute : throw NotFound();
        }

        public async Task<PublicAssistantConfigDto> ConfigAsync(string? slug, CancellationToken ct = default)
        {
            var institute = await ResolveAsync(slug, ct);
            // Turned off: say only that, so the page shows no launcher. No branding or data is sent.
            if (!institute.Enabled) return new PublicAssistantConfigDto { Enabled = false, Slug = institute.MainSite ? null : institute.Site.Slug };
            return PublicAssistantDefaults.Config(institute.Site, institute.Settings, institute.MainSite, _options.MaxInputChars);
        }

        // ── Sessions ────────────────────────────────────────────────────────────────────────────────────────

        private static string VisitorHash(int organizationId, string visitorAddress) => PublicAssistantText.Sha256($"{organizationId}:{visitorAddress}");

        /// <summary>The session with this token at THIS institute, still within its lifetime; otherwise null.</summary>
        private async Task<PublicAssistantSession?> FindSessionAsync(int organizationId, string? token, CancellationToken ct)
        {
            if (!PublicAssistantText.IsToken(token)) return null;
            var hash = PublicAssistantText.Sha256(token!);
            var cutoff = _clock().AddHours(-Math.Max(1, _options.SessionHours));
            return await _db.PublicAssistantSessions
                .FirstOrDefaultAsync(s => s.OrganizationId == organizationId && s.TokenHash == hash && s.LastActiveAt >= cutoff, ct);
        }

        private async Task<PublicAssistantSession> RequireSessionAsync(int organizationId, string? token, CancellationToken ct) =>
            await FindSessionAsync(organizationId, token, ct)
            ?? throw new BillingException(404, "SESSION_NOT_FOUND", "This chat session has ended. Please start a new one.");

        public async Task<PublicAssistantSessionDto> SessionAsync(string? slug, string? existingToken, string visitorAddress, CancellationToken ct = default)
        {
            var institute = await EnabledAsync(slug, ct);
            var existing = await FindSessionAsync(institute.OrganizationId, existingToken, ct);
            if (existing != null)
            {
                var messages = await _db.PublicAssistantMessages.AsNoTracking()
                    .Where(m => m.SessionId == existing.Id && m.OrganizationId == institute.OrganizationId)
                    .OrderByDescending(m => m.Id).Take(60).ToListAsync(ct);
                messages.Reverse();
                return new PublicAssistantSessionDto { SessionToken = existingToken!, Messages = messages.Select(ToDto).ToList() };
            }

            var now = _clock();
            var visitor = VisitorHash(institute.OrganizationId, visitorAddress);
            if (!_throttle.TryAcquire($"session:{institute.OrganizationId}:{visitor}", _options.SessionsPerVisitorPerWindow, Window, now))
                throw RateLimited();

            var token = PublicAssistantText.NewToken();
            _db.PublicAssistantSessions.Add(new PublicAssistantSession
            {
                OrganizationId = institute.OrganizationId, TokenHash = PublicAssistantText.Sha256(token), VisitorHash = visitor,
                CreatedAt = now, LastActiveAt = now,
            });
            await _db.SaveChangesAsync(ct);
            return new PublicAssistantSessionDto { SessionToken = token };
        }

        private static BillingException RateLimited() =>
            new(429, "RATE_LIMITED", "You're sending messages quickly. Please wait a few minutes and try again.");

        private static PublicAssistantMessageDto ToDto(PublicAssistantMessage m) => new()
        {
            Id = m.Id, Sender = m.Sender, Content = m.Content, Feedback = m.Feedback, CreatedAt = m.CreatedAt,
            Cards = ParseCards(m.CardsJson),
        };

        internal static List<PublicAssistantCard> ParseCards(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new();
            try { return JsonSerializer.Deserialize<List<PublicAssistantCard>>(json, Json) ?? new(); }
            catch (JsonException) { return new(); }
        }

        // ── Limits ──────────────────────────────────────────────────────────────────────────────────────────

        public sealed record DailyLimits(int Requests, int Tokens);

        /// <summary>The institute's daily limits: its plan's (by plan code) where configured, else the general ones.</summary>
        internal static async Task<DailyLimits> LimitsAsync(ApplicationDbContext db, PublicAssistantOptions options, int organizationId, CancellationToken ct)
        {
            var requests = options.DailyRequestsPerOrganization;
            var tokens = options.DailyTokensPerOrganization;
            if (options.PlanLimits.Count > 0)
            {
                var planCode = await db.Subscriptions.AsNoTracking().Where(s => s.OrganizationId == organizationId)
                    .OrderByDescending(s => s.SubscriptionId).Select(s => s.Plan != null ? s.Plan.Code : null).FirstOrDefaultAsync(ct);
                if (planCode != null && options.PlanLimits.TryGetValue(planCode, out var plan))
                {
                    requests = plan.DailyRequests ?? requests;
                    tokens = plan.DailyTokens ?? tokens;
                }
            }
            return new DailyLimits(Math.Max(0, requests), Math.Max(0, tokens));
        }

        public sealed record DailyUsage(int Requests, int Tokens);

        internal static async Task<DailyUsage> UsageTodayAsync(ApplicationDbContext db, int organizationId, DateTime utcNow, CancellationToken ct)
        {
            var from = utcNow.Date;
            var today = db.PublicAssistantMessages.AsNoTracking().Where(m => m.OrganizationId == organizationId && m.CreatedAt >= from);
            var requests = await today.CountAsync(m => m.Sender == "visitor", ct);
            var tokens = await today.Where(m => m.Sender == "assistant").SumAsync(m => (m.PromptTokens ?? 0) + (m.CompletionTokens ?? 0), ct);
            return new DailyUsage(requests, tokens);
        }

        // ── A question and its answer ───────────────────────────────────────────────────────────────────────

        public async Task<PublicAssistantReplyDto> ChatAsync(string? slug, PublicAssistantChatInput input, string visitorAddress, CancellationToken ct = default)
        {
            var institute = await EnabledAsync(slug, ct);
            var organizationId = institute.OrganizationId;
            var session = await RequireSessionAsync(organizationId, input.SessionToken, ct);
            var now = _clock();

            var action = PublicAssistantDefaults.QuickActions.FirstOrDefault(a => a.Id == input.ActionId);
            var text = PublicAssistantText.CleanInput(action?.Label ?? input.Text);
            if (text.Length == 0) throw BillingException.Invalid("text", "Type a question.");
            if (text.Length > _options.MaxInputChars) throw BillingException.Invalid("text", $"Use {_options.MaxInputChars} characters or fewer.");

            if (_options.MaxMessagesPerSession > 0 && session.MessageCount >= _options.MaxMessagesPerSession)
                throw new BillingException(429, "SESSION_LIMIT", "This chat has reached its message limit. Please ask a counselor to call you back.");
            if (!_throttle.TryAcquire($"visitor:{organizationId}:{VisitorHash(organizationId, visitorAddress)}", _options.VisitorMessagesPerWindow, Window, now)
                || !_throttle.TryAcquire($"institute:{organizationId}", _options.InstituteMessagesPerWindow, Window, now))
                throw RateLimited();

            var limits = await LimitsAsync(_db, _options, organizationId, ct);
            var usage = await UsageTodayAsync(_db, organizationId, now, ct);
            if (limits.Requests > 0 && usage.Requests >= limits.Requests)
                throw new BillingException(429, "DAILY_LIMIT_REACHED", "The assistant has answered as many questions as it can today. Please ask a counselor to call you back.");

            var history = await _db.PublicAssistantMessages.AsNoTracking()
                .Where(m => m.SessionId == session.Id && m.OrganizationId == organizationId)
                .OrderByDescending(m => m.Id).Take(Math.Max(0, _options.HistoryMessages))
                .Select(m => new { m.Sender, m.Content }).ToListAsync(ct);
            history.Reverse();

            _db.PublicAssistantMessages.Add(new PublicAssistantMessage
            {
                SessionId = session.Id, OrganizationId = organizationId, Sender = "visitor", Content = text, CreatedAt = now,
            });
            session.MessageCount++;
            session.LastActiveAt = now;
            await _db.SaveChangesAsync(ct);

            var answer = new PublicAssistantMessage { SessionId = session.Id, OrganizationId = organizationId, Sender = "assistant", CreatedAt = _clock() };
            var name = institute.Site.Name;
            string intent;
            List<PublicAssistantCard> cards = new();

            if (action == null && PublicAssistantText.LooksLikeInjection(text))
            {
                intent = Intents.Blocked;
                answer.FailureCode = "BLOCKED";
                answer.Content = $"I can only help with questions about {name}: its courses, fees, batches, mentors and admissions. What would you like to know?";
            }
            else
            {
                intent = action != null ? Intents.ForAction(action.Id) : Intents.Detect(text);
                var faqs = await _db.PublicAssistantFaqs.AsNoTracking()
                    .Where(f => f.OrganizationId == organizationId && f.IsPublished)
                    .OrderBy(f => f.SortOrder).ThenBy(f => f.Id).Take(PublicAssistantDefaults.MaxFaqs).ToListAsync(ct);
                var matched = MatchCourses(institute.Site.Courses, text);
                var syllabus = await SyllabusAsync(institute, intent, matched, ct);
                var built = BuildCards(institute, intent, matched, syllabus);
                cards = built.Cards;
                var fallback = built.Text ?? FaqAnswer(faqs, text) ?? GeneralFallback(name);

                // Asking for a counselor or the contact details needs no AI: the card is the answer.
                var needsAi = intent is not (Intents.Counselor or Intents.Contact);
                if (!needsAi) answer.Content = fallback;
                else if (!AiAvailable) { answer.Content = fallback; answer.FailureCode = "AI_UNAVAILABLE"; }
                else if (limits.Tokens > 0 && usage.Tokens >= limits.Tokens) { answer.Content = fallback; answer.FailureCode = "AI_BUDGET_EXCEEDED"; }
                else
                {
                    var data = KnowledgeJson(institute, faqs, syllabus);
                    var prompt = new StringBuilder();
                    if (history.Count > 0)
                    {
                        prompt.AppendLine("Earlier in this conversation:");
                        foreach (var h in history) prompt.AppendLine($"{(h.Sender == "visitor" ? "Visitor" : "Assistant")}: {PublicAssistantDefaults.Cut(h.Content, 400)}");
                        prompt.AppendLine();
                    }
                    if (cards.Count > 0) prompt.AppendLine($"The website will show these cards under your answer: {string.Join(", ", cards.Select(c => c.Type))}. Introduce them briefly.");
                    if (intent == Intents.Recommend) prompt.AppendLine("If you don't yet know the visitor's background and goal, ask one or two short questions before recommending a course.");
                    prompt.AppendLine($"<{PublicAssistantPrompt.VisitorTag}>{text.Replace("<", "‹").Replace(">", "›")}</{PublicAssistantPrompt.VisitorTag}>");

                    var result = await _provider.CompleteAsync(new AiChatRequest(Model!, PublicAssistantPrompt.System(
                            PublicAssistantDefaults.Config(institute.Site, institute.Settings, institute.MainSite, 0).AssistantName, name, data),
                        prompt.ToString(), "public_assistant_answer", null, _options.MaxAnswerTokens, _options.Temperature,
                        TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 120))) { PlainText = true }, ct);

                    answer.Model = result.Model;
                    answer.PromptTokens = result.PromptTokens;
                    answer.CompletionTokens = result.CompletionTokens;
                    answer.CostUsd = result.CostUsd;
                    var clean = result.Success ? PublicAssistantText.CleanAnswer(result.Content, _options.MaxAnswerChars) : null;
                    if (clean != null) answer.Content = clean;
                    else
                    {
                        answer.Content = fallback;
                        answer.FailureCode = result.Success ? "AI_ANSWER_REJECTED" : "AI_FAILED";
                        _logger.LogWarning("Public assistant AI answer not used for organization {OrganizationId}: {Reason}.", organizationId, result.Success ? "rejected by output rules" : result.Error);
                    }
                }
            }

            answer.Intent = intent;
            answer.CardsJson = cards.Count > 0 ? JsonSerializer.Serialize(cards, Json) : null;
            _db.PublicAssistantMessages.Add(answer);
            await _db.SaveChangesAsync(ct);

            return new PublicAssistantReplyDto
            {
                Message = ToDto(answer),
                QuickReplies = PublicAssistantDefaults.QuickActions.Where(a => Intents.ForAction(a.Id) != intent).Take(3).ToList(),
            };
        }

        // ── Intent ──────────────────────────────────────────────────────────────────────────────────────────

        internal static class Intents
        {
            public const string Courses = "courses", Fees = "fees", Syllabus = "syllabus", Mentors = "mentors", Batches = "batches",
                Counselor = "counselor", Compare = "compare", Recommend = "recommend", Admission = "admission", Contact = "contact",
                General = "general", Blocked = "blocked";

            public static string ForAction(string actionId) => actionId switch
            {
                "explore_courses" => Courses,
                "fees_duration" => Fees,
                "find_course" => Recommend,
                "meet_mentors" => Mentors,
                "upcoming_batches" => Batches,
                "talk_counselor" => Counselor,
                _ => General,
            };

            private const RegexOptions Opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;
            // First match wins, so the more specific requests come first.
            private static readonly (string Intent, Regex Pattern)[] Patterns =
            {
                (Counselor, new(@"counsel+or|call\s?back|call\s+me|talk\s+to\s+(a|an|some|the|your)|speak\s+(to|with)|contact\s+me|human|advisor", Opt)),
                (Compare, new(@"compar|difference\s+between|\bvs\.?\b|versus", Opt)),
                (Syllabus, new(@"syllabus|curriculum|modules?\b|topics?\b|what\s+will\s+i\s+learn|course\s+content", Opt)),
                (Fees, new(@"\bfees?\b|price|cost|how\s+much|duration|how\s+long|\bemi\b|instal+ment", Opt)),
                (Batches, new(@"batch|start\s+date|when\s+.{0,30}start|timing|schedule|seats?\b", Opt)),
                (Mentors, new(@"mentor|trainer|faculty|teacher|instructor|tutor", Opt)),
                (Recommend, new(@"which\s+course|right\s+course|recommend|suggest|best\s+course|beginner|career|confus", Opt)),
                (Admission, new(@"admission|apply|enrol|eligib|how\s+(do|can)\s+i\s+join|register", Opt)),
                (Contact, new(@"contact|phone|e-?mail|address|location|where\s+are\s+you|whatsapp", Opt)),
                (Courses, new(@"course|program|training|what\s+do\s+you\s+(offer|teach)", Opt)),
            };

            public static string Detect(string text)
            {
                foreach (var (intent, pattern) in Patterns)
                    if (pattern.IsMatch(text)) return intent;
                return General;
            }
        }

        private static readonly HashSet<string> TitleNoise = new(StringComparer.OrdinalIgnoreCase)
        {
            "course", "courses", "program", "programme", "training", "certification", "certificate", "the", "and", "with", "for", "full", "in", "of", "to", "advanced", "basic",
        };

        private static IEnumerable<string> Words(string s) =>
            Regex.Split(s.ToLowerInvariant(), @"[^a-z0-9+#.]+").Select(w => w.Trim('.')).Where(w => w.Length >= 2 && !TitleNoise.Contains(w));

        /// <summary>Courses the visitor named: the whole title, or a word that belongs to only one course's title.</summary>
        internal static List<PublicSiteCourseDto> MatchCourses(List<PublicSiteCourseDto> courses, string text)
        {
            var lower = text.ToLowerInvariant();
            var asked = Words(text).ToHashSet();
            var titleWords = courses.ToDictionary(c => c.Id, c => Words(c.Title).ToHashSet());
            var owners = titleWords.SelectMany(kv => kv.Value.Select(w => (Word: w, kv.Key))).GroupBy(x => x.Word).ToDictionary(g => g.Key, g => g.Select(x => x.Key).Distinct().Count());
            return courses.Where(c => lower.Contains(c.Title.ToLowerInvariant()) || titleWords[c.Id].Any(w => owners[w] == 1 && asked.Contains(w))).Take(3).ToList();
        }

        // ── Cards: built from the institute's public data only ──────────────────────────────────────────────

        private async Task<Dictionary<int, List<CardModule>>> SyllabusAsync(Institute institute, string intent, List<PublicSiteCourseDto> matched, CancellationToken ct)
        {
            var result = new Dictionary<int, List<CardModule>>();
            if (!(institute.Settings?.ShowSyllabus ?? true)) return result;
            // Only for the courses in question, and only this institute's public ones (the ids come from its own site data).
            List<int> ids = intent switch
            {
                Intents.Syllabus => (matched.Count > 0 ? matched.Take(1) : institute.Site.Courses.Count == 1 ? institute.Site.Courses : Enumerable.Empty<PublicSiteCourseDto>()).Select(c => c.Id).ToList(),
                Intents.Compare => CompareSet(institute, matched).Select(c => c.Id).ToList(),
                _ => matched.Select(c => c.Id).ToList(),
            };
            if (ids.Count == 0) return result;
            var organizationId = institute.OrganizationId;
            var modules = await _db.CourseModules.AsNoTracking()
                .Where(m => ids.Contains(m.CourseId) && !m.IsArchived && m.Course.OrganizationId == organizationId)
                .OrderBy(m => m.ModuleNumber)
                .Select(m => new { m.CourseId, m.ModuleName, Topics = m.Topics.Where(t => !t.IsArchived).OrderBy(t => t.TopicNumber).Select(t => t.TopicName).Take(8).ToList() })
                .ToListAsync(ct);
            foreach (var group in modules.GroupBy(m => m.CourseId))
                result[group.Key] = group.Take(20).Select(m => new CardModule { Name = m.ModuleName, Topics = m.Topics }).ToList();
            return result;
        }

        private static List<PublicSiteCourseDto> CompareSet(Institute institute, List<PublicSiteCourseDto> matched) =>
            matched.Count >= 2 ? matched : institute.Site.Courses.Count is >= 2 and <= 3 ? institute.Site.Courses : new();

        private static CardCourse Course(Institute institute, PublicSiteCourseDto c, Dictionary<int, List<CardModule>> syllabus) => new()
        {
            Id = c.Id, Title = c.Title, Level = Blank(c.Level), Duration = Blank(c.Duration), Fee = c.Fee,
            Description = Blank(PublicAssistantDefaults.Cut(c.Description, 180)), PosterUrl = c.PosterUrl,
            NextBatchStart = institute.Site.Batches.Where(b => b.CourseId == c.Id).Select(b => (DateTime?)b.Start).Min(),
            ModuleCount = syllabus.TryGetValue(c.Id, out var modules) ? modules.Count : null,
        };

        private static string? Blank(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        private static PublicAssistantCard CounselorCard(Institute institute) => (institute.Settings?.LeadCaptureEnabled ?? true)
            ? new PublicAssistantCard { Type = "counselor", Title = "Talk to a counselor" }
            : ContactCard(institute);

        private static PublicAssistantCard ContactCard(Institute institute) => new()
        {
            Type = "contact", Title = $"Contact {institute.Site.Name}",
            Contact = new CardContact
            {
                Phone = institute.Site.Phone, Email = institute.Site.Email, Address = institute.Site.Address, WhatsApp = institute.Site.Contact?.WhatsApp,
            },
        };

        private sealed record Built(List<PublicAssistantCard> Cards, string? Text);

        /// <summary>The cards for an intent and the plain text used when the AI does not write the answer.</summary>
        private static Built BuildCards(Institute institute, string intent, List<PublicSiteCourseDto> matched, Dictionary<int, List<CardModule>> syllabus)
        {
            var site = institute.Site;
            var name = site.Name;
            var cards = new List<PublicAssistantCard>();
            List<CardCourse> CourseCards(IEnumerable<PublicSiteCourseDto> list) => list.Select(c => Course(institute, c, syllabus)).ToList();
            const int MaxCourses = 6;

            if (intent is Intents.Courses or Intents.Fees or Intents.Syllabus or Intents.Compare or Intents.Recommend or Intents.Admission && site.Courses.Count == 0)
            {
                cards.Add(CounselorCard(institute));
                return new(cards, $"{name} hasn't published its courses here yet. A counselor can tell you what's available.");
            }

            switch (intent)
            {
                case Intents.Courses:
                case Intents.Recommend:
                {
                    var list = matched.Count > 0 ? matched : site.Courses.Take(MaxCourses).ToList();
                    cards.Add(new PublicAssistantCard
                    {
                        Type = "courses", Title = "Courses", Courses = CourseCards(list),
                        Note = matched.Count == 0 && site.Courses.Count > MaxCourses ? $"Showing {MaxCourses} of {site.Courses.Count} courses." : null,
                    });
                    return new(cards, intent == Intents.Recommend
                        ? $"Here are the courses at {name}. Tell me your background and what you want to achieve, or ask a counselor to help you choose."
                        : $"{name} offers {site.Courses.Count} course{(site.Courses.Count == 1 ? "" : "s")}. Here {(list.Count == 1 ? "it is" : "they are")}:");
                }
                case Intents.Fees:
                {
                    var list = matched.Count > 0 ? matched : site.Courses.Take(8).ToList();
                    cards.Add(new PublicAssistantCard
                    {
                        Type = "fees", Title = "Fees & duration", Courses = CourseCards(list),
                        Note = matched.Count == 0 && site.Courses.Count > 8 ? $"Showing 8 of {site.Courses.Count} courses." : null,
                    });
                    return new(cards, "Here are the fees and durations published by the institute:");
                }
                case Intents.Compare:
                {
                    var list = CompareSet(institute, matched);
                    if (list.Count >= 2)
                    {
                        cards.Add(new PublicAssistantCard { Type = "comparison", Title = "Course comparison", Courses = CourseCards(list) });
                        return new(cards, "Here is how these courses compare:");
                    }
                    cards.Add(new PublicAssistantCard { Type = "courses", Title = "Courses", Courses = CourseCards(site.Courses.Take(MaxCourses)) });
                    return new(cards, "Tell me which two or three courses you'd like to compare:");
                }
                case Intents.Syllabus:
                {
                    var course = matched.FirstOrDefault() ?? (site.Courses.Count == 1 ? site.Courses[0] : null);
                    if (course == null)
                    {
                        cards.Add(new PublicAssistantCard { Type = "courses", Title = "Courses", Courses = CourseCards(site.Courses.Take(MaxCourses)) });
                        return new(cards, "Which course's syllabus would you like to see?");
                    }
                    if (syllabus.TryGetValue(course.Id, out var modules) && modules.Count > 0)
                    {
                        cards.Add(new PublicAssistantCard { Type = "syllabus", Title = $"{course.Title}: syllabus", CourseId = course.Id, Modules = modules, Courses = CourseCards(new[] { course }) });
                        return new(cards, $"{course.Title} has {modules.Count} module{(modules.Count == 1 ? "" : "s")}:");
                    }
                    cards.Add(new PublicAssistantCard { Type = "courses", Title = course.Title, Courses = CourseCards(new[] { course }) });
                    cards.Add(CounselorCard(institute));
                    return new(cards, $"The detailed syllabus for {course.Title} isn't published here. A counselor can share it with you.");
                }
                case Intents.Mentors:
                    if (site.Mentors.Count == 0)
                    {
                        cards.Add(CounselorCard(institute));
                        return new(cards, $"{name} hasn't published its mentors here yet. A counselor can tell you who teaches each course.");
                    }
                    cards.Add(new PublicAssistantCard
                    {
                        Type = "mentors", Title = "Mentors",
                        Mentors = site.Mentors.Take(6).Select(m => new CardMentor { Name = m.Name, Title = Blank(m.Title), Bio = Blank(PublicAssistantDefaults.Cut(m.Bio, 220)) }).ToList(),
                    });
                    return new(cards, $"Meet the mentors at {name}:");
                case Intents.Batches:
                {
                    var ids = matched.Select(c => c.Id).ToHashSet();
                    var list = site.Batches.Where(b => ids.Count == 0 || ids.Contains(b.CourseId)).Take(6).ToList();
                    if (list.Count == 0)
                    {
                        cards.Add(CounselorCard(institute));
                        return new(cards, "There are no open batches published right now. A counselor can tell you when the next one starts.");
                    }
                    cards.Add(new PublicAssistantCard
                    {
                        Type = "batches", Title = "Upcoming batches",
                        Batches = list.Select(b => new CardBatch { Id = b.Id, CourseId = b.CourseId, Course = b.Course, Name = b.Name, Start = b.Start, Mode = b.Mode, SeatsLeft = b.SeatsLeft }).ToList(),
                    });
                    return new(cards, "These batches are open for admission:");
                }
                case Intents.Counselor:
                    cards.Add(CounselorCard(institute));
                    return new(cards, (institute.Settings?.LeadCaptureEnabled ?? true)
                        ? "Sure. Share your details below and a counselor will call you back."
                        : $"You can reach {name} directly:");
                case Intents.Contact:
                    cards.Add(ContactCard(institute));
                    return new(cards, $"Here is how to reach {name}:");
                case Intents.Admission:
                {
                    var list = matched.Count > 0 ? matched : site.Courses.Take(MaxCourses).ToList();
                    cards.Add(new PublicAssistantCard { Type = "courses", Title = "Apply for a course", Courses = CourseCards(list) });
                    var info = Blank(institute.Settings?.AdmissionInfo);
                    return new(cards, info != null
                        ? PublicAssistantDefaults.Cut(info, 900)
                        : "Choose a course and press Apply to start your application online. A counselor can help with eligibility and documents.");
                }
                default:
                    return new(cards, null);
            }
        }

        /// <summary>Without the AI: the published FAQ that shares the most words with the question (at least two).</summary>
        private static string? FaqAnswer(List<PublicAssistantFaq> faqs, string text)
        {
            var asked = Words(text).Where(w => w.Length >= 3).ToHashSet();
            if (asked.Count == 0) return null;
            var best = faqs.Select(f => (Faq: f, Score: Words(f.Question).Where(w => w.Length >= 3).Distinct().Count(asked.Contains)))
                .Where(x => x.Score >= 2).OrderByDescending(x => x.Score).FirstOrDefault();
            return best.Faq?.Answer;
        }

        private static string GeneralFallback(string institute) =>
            $"I can help with courses, fees, batches, mentors and admissions at {institute}. Pick a topic below, or ask a counselor to call you back.";

        /// <summary>Everything the model may use, as compact JSON. All of it is already public on the institute's pages.</summary>
        private static string KnowledgeJson(Institute institute, List<PublicAssistantFaq> faqs, Dictionary<int, List<CardModule>> syllabus)
        {
            var site = institute.Site;
            var data = new
            {
                institute = new { name = site.Name, about = Blank(PublicAssistantDefaults.Cut(site.About ?? site.Description, 600)), city = site.City },
                contact = new { phone = site.Phone, email = site.Email, address = site.Address },
                admission = Blank(PublicAssistantDefaults.Cut(institute.Settings?.AdmissionInfo, 2000)),
                howToApply = "Visitors apply online with the Apply button on a course card. They pay the fee to the institute and the institute confirms the admission.",
                courses = site.Courses.Take(40).Select(c => new
                {
                    title = c.Title, level = Blank(c.Level), duration = Blank(c.Duration), feeInr = c.Fee,
                    description = Blank(PublicAssistantDefaults.Cut(c.Description, 300)),
                    modules = syllabus.TryGetValue(c.Id, out var m) ? m.Select(x => new { x.Name, topics = x.Topics }) : null,
                }),
                openBatches = site.Batches.Select(b => new { course = b.Course, name = b.Name, starts = b.Start.ToString("d MMM yyyy"), mode = b.Mode, seatsLeft = b.SeatsLeft }),
                mentors = site.Mentors.Select(m => new { name = m.Name, title = Blank(m.Title), bio = Blank(PublicAssistantDefaults.Cut(m.Bio, 200)) }),
                faqs = faqs.Take(30).Select(f => new { q = f.Question, a = PublicAssistantDefaults.Cut(f.Answer, 500) }),
            };
            var json = JsonSerializer.Serialize(data, Json);
            return json.Length > 14000 ? json[..14000] : json;
        }

        // ── Counselor callback (a lead in the institute's existing enquiry list) ────────────────────────────

        public async Task SubmitLeadAsync(string? slug, PublicAssistantLeadInput input, CancellationToken ct = default)
        {
            var institute = await EnabledAsync(slug, ct);
            if (!(institute.Settings?.LeadCaptureEnabled ?? true))
                throw new BillingException(404, "FORM_CLOSED", "This institute isn't taking callback requests here. Please use its contact details.");
            var organizationId = institute.OrganizationId;
            var session = await RequireSessionAsync(organizationId, input.SessionToken, ct);

            if (!string.IsNullOrEmpty(input.Website)) return;   // spam trap filled in: accept quietly, store nothing
            if (_options.MaxLeadsPerSession > 0 && session.LeadCount >= _options.MaxLeadsPerSession)
                throw new BillingException(429, "LEAD_LIMIT", "We already have your request. A counselor will contact you soon.");

            var errors = new Dictionary<string, string>();
            var name = WebsiteContact.Clean(input.Name, WebsiteContact.NameMax + 1);
            var email = WebsiteContact.Clean(input.Email, WebsiteContact.EmailMax + 1);
            var phone = WebsiteContact.Clean(input.Phone, WebsiteContact.PhoneMax + 1);
            var time = WebsiteContact.Clean(input.PreferredTime, 101);

            if (name.Length < 2) errors["name"] = "Enter your name.";
            else if (name.Length > WebsiteContact.NameMax) errors["name"] = $"Use {WebsiteContact.NameMax} characters or fewer.";
            if (email.Length == 0 && phone.Length == 0) errors["contact"] = "Enter an email address or a phone number.";
            if (email.Length > 0 && !WebsiteContact.IsEmail(email)) errors["email"] = "Enter a valid email address.";
            if (phone.Length > 0 && WebsiteContact.Phone(phone) == null) errors["phone"] = "Enter a valid phone number (7–15 digits; a country code like +91 is allowed).";
            if (time.Length > 100) errors["preferredTime"] = "Use 100 characters or fewer.";
            if (!input.Consent) errors["consent"] = "Please agree to be contacted.";
            // The course must be one of THIS institute's public courses (the list comes from its own site data).
            var course = input.CourseId == null ? null : institute.Site.Courses.FirstOrDefault(c => c.Id == input.CourseId);
            if (input.CourseId != null && course == null) errors["courseId"] = "Choose a course from the list.";
            if (errors.Count > 0) throw new BillingException(400, "VALIDATION_ERROR", "Please check the highlighted fields.", errors);

            var now = _clock();
            var message = new StringBuilder("Callback requested through the AI assistant.");
            if (course != null) message.Append($"\nCourse: {course.Title}");
            if (time.Length > 0) message.Append($"\nPreferred time: {time}");
            message.Append("\nAgreed to be contacted: yes");
            var enquiry = new GetInTouch
            {
                Name = name, Email = email, MobileNumber = phone,
                Subject = PublicAssistantDefaults.Cut(course != null ? $"Counselor callback: {course.Title}" : "Counselor callback", WebsiteContact.SubjectMax - 1),
                Message = message.ToString(), CreatedDate = now, OrganizationId = organizationId, Source = EnquirySources.AiAssistant,
            };
            _db.GetInTouches.Add(enquiry);
            await _db.SaveChangesAsync(ct);
            session.EnquiryId = enquiry.Id;
            session.LeadCount++;
            session.LastActiveAt = now;
            await _db.SaveChangesAsync(ct);
        }

        // ── Feedback ────────────────────────────────────────────────────────────────────────────────────────

        public async Task FeedbackAsync(string? slug, PublicAssistantFeedbackInput input, CancellationToken ct = default)
        {
            if (input.Value is < -1 or > 1) throw BillingException.Invalid("value", "Feedback must be -1, 0 or 1.");
            var institute = await EnabledAsync(slug, ct);
            var session = await RequireSessionAsync(institute.OrganizationId, input.SessionToken, ct);
            var message = await _db.PublicAssistantMessages.FirstOrDefaultAsync(m =>
                    m.Id == input.MessageId && m.SessionId == session.Id && m.OrganizationId == institute.OrganizationId && m.Sender == "assistant", ct)
                ?? throw BillingException.NotFound("Message");
            message.Feedback = input.Value;
            await _db.SaveChangesAsync(ct);
        }
    }
}
