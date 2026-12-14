using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Services.Billing
{
    // =====================================================================
    // Expiry processing and renewal reminders
    // =====================================================================

    public sealed record ExpiryRunResult(int MovedToGrace, int Expired, int RemindersSent);

    public interface ISubscriptionExpiryProcessor
    {
        Task<ExpiryRunResult> RunAsync(CancellationToken ct = default);
    }

    /// <summary>
    /// Moves subscriptions to Grace period / Expired and sends reminders (30/15/7/3/1 days
    /// before expiry, on expiry, before the grace period ends). Every reminder is recorded
    /// first in SubscriptionNotifications (unique per subscription, kind, period end and
    /// channel), so restarts or overlapping runs never send one twice. Access does not depend
    /// on this job: requests compute the effective status themselves.
    /// </summary>
    public class SubscriptionExpiryProcessor : ISubscriptionExpiryProcessor
    {
        private readonly ApplicationDbContext _db;
        private readonly IEmailService _email;
        private readonly INotificationService? _notifications;
        private readonly IPlatformAuditLogger _audit;
        private readonly ISubscriptionAccessCache? _accessCache;
        private readonly SubscriptionBillingOptions _options;
        private readonly ILogger<SubscriptionExpiryProcessor> _logger;
        private readonly TimeProvider _clock;

        public SubscriptionExpiryProcessor(ApplicationDbContext db, IEmailService email, IPlatformAuditLogger audit,
            IOptions<SubscriptionBillingOptions> options, ILogger<SubscriptionExpiryProcessor> logger,
            INotificationService? notifications = null, ISubscriptionAccessCache? accessCache = null, TimeProvider? clock = null,
            TalentSphereAPI.Services.Operations.IPlatformEventPublisher? events = null)
        {
            _events = events;
            _db = db;
            _email = email;
            _audit = audit;
            _options = options.Value;
            _logger = logger;
            _notifications = notifications;
            _accessCache = accessCache;
            _clock = clock ?? TimeProvider.System;
        }

        private readonly TalentSphereAPI.Services.Operations.IPlatformEventPublisher? _events;

        private Task PublishStaffAsync(Subscription s, TalentSphereAPI.Enums.NotificationType type, string title, string message, string key, CancellationToken ct) =>
            _events?.StaffAsync(new TalentSphereAPI.Services.Operations.PlatformEvent(type, title, message, "/super-admin/subscriptions",
                TalentSphereAPI.Enums.ReferenceType.Subscription, s.SubscriptionId, key), TalentSphereAPI.Services.Access.PlatformPermissionCodes.SubscriptionsView, ct)
            ?? Task.CompletedTask;

        public async Task<ExpiryRunResult> RunAsync(CancellationToken ct = default)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var movedToGrace = 0;
            var expired = 0;
            var reminders = 0;

            // Phase 6: reminder days and channels come from Platform Settings → Notifications when set.
            var notify = await NotificationSettingsAsync(ct);
            _reminderDays = notify.RenewalReminderDays.Count > 0 ? notify.RenewalReminderDays.ToArray() : _options.ReminderDays;
            var channels = new List<string>();
            if (notify.EmailEnabled) channels.Add("Email");
            if (notify.InAppEnabled) channels.Add("InApp");

            var live = await _db.Subscriptions.Include(s => s.Organization).Include(s => s.Plan)
                .Where(s => s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trial || s.Status == SubscriptionStatus.GracePeriod)
                .ToListAsync(ct);

            foreach (var s in live)
            {
                var graceDays = s.Plan?.GraceDays ?? 0;
                var from = s.Status;
                var target = SubscriptionRules.EffectiveStatus(s, graceDays, now);

                if (target != from)
                {
                    if (target == SubscriptionStatus.GracePeriod)
                    {
                        s.Status = SubscriptionStatus.GracePeriod;
                        s.GraceEndsAt = s.ExpiryDate.AddDays(graceDays);
                        movedToGrace++;
                    }
                    else
                    {
                        s.Status = SubscriptionStatus.Expired;
                        s.IsActive = false;
                        expired++;
                    }
                    s.UpdatedAt = now;
                    s.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                    _db.SubscriptionHistories.Add(new SubscriptionHistory
                    {
                        SubscriptionId = s.SubscriptionId, OrganizationId = s.OrganizationId,
                        Action = target == SubscriptionStatus.GracePeriod ? "GraceStarted" : "Expired",
                        FromStatus = from.ToString(), ToStatus = s.Status.ToString(), FromPlanId = s.PlanId, ToPlanId = s.PlanId,
                        PeriodEnd = s.ExpiryDate, ActorType = "System", CreatedAt = now,
                    });
                    _audit.Add(target == SubscriptionStatus.GracePeriod ? "Subscription.GraceStarted" : "Subscription.Expired", null, null,
                        $"{s.Organization!.OrganizationName}: {s.PlanName} ended {s.ExpiryDate:yyyy-MM-dd}", "Organization", s.OrganizationId.ToString(), actorType: "System");
                    try
                    {
                        await _db.SaveChangesAsync(ct);
                        _accessCache?.Invalidate(s.OrganizationId);
                        if (s.Status == SubscriptionStatus.Expired)
                            await PublishStaffAsync(s, TalentSphereAPI.Enums.NotificationType.SubscriptionExpired, $"Subscription expired: {s.Organization!.OrganizationName}",
                                $"{s.PlanName} ended {s.ExpiryDate:yyyy-MM-dd}.", $"sub:{s.SubscriptionId}:expired:{s.ExpiryDate:yyyyMMdd}", ct);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        // Renewed or changed in the meantime: leave it for the next run.
                        DiscardPending();
                        continue;
                    }
                }

                var reminder = ReminderFor(s, now);
                if (reminder is { } r)
                {
                    if (r.Kind == "D7")
                        await PublishStaffAsync(s, TalentSphereAPI.Enums.NotificationType.SubscriptionExpiring, $"Subscription expiring: {s.Organization!.OrganizationName}",
                            $"{s.PlanName} ends {s.ExpiryDate:yyyy-MM-dd}.", $"sub:{s.SubscriptionId}:expiring:{r.PeriodEnd:yyyyMMdd}", ct);
                    foreach (var channel in channels)
                        if (await SendOnceAsync(s, r.Kind, r.PeriodEnd, channel, r.Subject, r.Body, now, ct))
                            reminders++;
                }
            }
            return new ExpiryRunResult(movedToGrace, expired, reminders);
        }

        private int[] _reminderDays = Array.Empty<int>();

        private async Task<TalentSphereAPI.Services.Operations.NotificationSettings> NotificationSettingsAsync(CancellationToken ct)
        {
            var row = await _db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == "notifications", ct);
            if (row == null) return new TalentSphereAPI.Services.Operations.NotificationSettings { RenewalReminderDays = _options.ReminderDays.ToList() };
            try
            {
                return System.Text.Json.JsonSerializer.Deserialize<TalentSphereAPI.Services.Operations.NotificationSettings>(row.ValueJson,
                    TalentSphereAPI.Services.Operations.OperationsJson.Options) ?? new();
            }
            catch (System.Text.Json.JsonException) { return new TalentSphereAPI.Services.Operations.NotificationSettings { RenewalReminderDays = _options.ReminderDays.ToList() }; }
        }

        private (string Kind, DateTime PeriodEnd, string Subject, string Body)? ReminderFor(Subscription s, DateTime now)
        {
            var org = s.Organization!;
            var plan = s.PlanName;
            switch (s.Status)
            {
                case SubscriptionStatus.Active or SubscriptionStatus.Trial when s.ExpiryDate > now:
                {
                    var days = BillingMath.RemainingDays(s.ExpiryDate, now);
                    // Only the nearest threshold: a late first run never sends a burst of old reminders.
                    var threshold = _reminderDays.Where(d => d >= days).OrderBy(d => d).Cast<int?>().FirstOrDefault();
                    if (threshold == null) return null;
                    var what = s.Status == SubscriptionStatus.Trial ? "free trial" : "subscription";
                    return ($"D{threshold}", s.ExpiryDate, $"Your Kini EduHub {what} ends in {days} day{(days == 1 ? "" : "s")}",
                        $"<p>The {what} of <strong>{H(org.OrganizationName)}</strong> ({H(plan)}) ends on <strong>{s.ExpiryDate:dd MMM yyyy}</strong>.</p>" +
                        "<p>Renew from <em>My Subscription</em> to keep full access. Renewing early keeps every remaining day.</p>");
                }
                case SubscriptionStatus.GracePeriod:
                {
                    var graceEnd = s.GraceEndsAt ?? s.ExpiryDate;
                    if (graceEnd - now <= TimeSpan.FromDays(2))
                        return ("GraceEnding", graceEnd, "Your Kini EduHub grace period is ending",
                            $"<p>The grace period for <strong>{H(org.OrganizationName)}</strong> ends on <strong>{graceEnd:dd MMM yyyy}</strong>.</p>" +
                            "<p>After that, staff accounts become read-only until you renew. No data is deleted.</p>");
                    return ("Expired", s.ExpiryDate, "Your Kini EduHub subscription has expired",
                        $"<p>The subscription of <strong>{H(org.OrganizationName)}</strong> ({H(plan)}) expired on {s.ExpiryDate:dd MMM yyyy}.</p>" +
                        $"<p>You have until <strong>{graceEnd:dd MMM yyyy}</strong> to renew before staff accounts become read-only.</p>");
                }
                case SubscriptionStatus.Expired:
                    return ("Expired", s.ExpiryDate, "Your Kini EduHub subscription has expired",
                        $"<p>The subscription of <strong>{H(org.OrganizationName)}</strong> ({H(plan)}) expired on {s.ExpiryDate:dd MMM yyyy}.</p>" +
                        "<p>Staff accounts are read-only until you renew from <em>My Subscription</em>. Students keep learning and no data is deleted.</p>");
                default:
                    return null;
            }
        }

        private async Task<bool> SendOnceAsync(Subscription s, string kind, DateTime periodEnd, string channel, string subject, string body, DateTime now, CancellationToken ct)
        {
            if (await _db.SubscriptionNotifications.AnyAsync(n => n.SubscriptionId == s.SubscriptionId && n.Kind == kind && n.PeriodEnd == periodEnd && n.Channel == channel, ct))
                return false;
            // Record first: the unique index turns a concurrent duplicate into a no-op.
            _db.SubscriptionNotifications.Add(new SubscriptionNotification { SubscriptionId = s.SubscriptionId, Kind = kind, PeriodEnd = periodEnd, Channel = channel, SentAt = now });
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                DiscardPending();
                return false;
            }

            try
            {
                if (channel == "Email")
                    await _email.SendEmailAsync(s.Organization!.Email, subject, body);
                else if (_notifications != null && s.Organization!.Status == OrganizationStatus.Active)
                    await _notifications.CreateOrganizationNotificationAsync(s.OrganizationId, subject,
                        WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(body, "<.*?>", " ")).Trim(),
                        NotificationType.PaymentPending, s.SubscriptionId, ReferenceType.Payment);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Subscription reminder {Kind}/{Channel} for organization {OrganizationId} failed", kind, channel, s.OrganizationId);
            }
            return true;
        }

        /// <summary>Drops only the unsaved changes of a failed save; other loaded subscriptions stay tracked.</summary>
        private void DiscardPending()
        {
            foreach (var entry in _db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
                entry.State = entry.State == EntityState.Added ? EntityState.Detached : EntityState.Unchanged;
        }

        private static string H(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
    }

    public class SubscriptionExpiryBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly SubscriptionBillingOptions _options;
        private readonly ILogger<SubscriptionExpiryBackgroundService> _logger;

        public SubscriptionExpiryBackgroundService(IServiceScopeFactory scopes, IOptions<SubscriptionBillingOptions> options, ILogger<SubscriptionExpiryBackgroundService> logger)
        {
            _scopes = scopes;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var result = await scope.ServiceProvider.GetRequiredService<ISubscriptionExpiryProcessor>().RunAsync(stoppingToken);
                    if (result.MovedToGrace + result.Expired + result.RemindersSent > 0)
                        _logger.LogInformation("Subscription expiry run: {Grace} to grace, {Expired} expired, {Reminders} reminders",
                            result.MovedToGrace, result.Expired, result.RemindersSent);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Subscription expiry run failed");
                }
                await Task.Delay(TimeSpan.FromMinutes(Math.Max(5, _options.ExpiryJobIntervalMinutes)), stoppingToken);
            }
        }
    }

    // =====================================================================
    // Request-time access (decision D3)
    // =====================================================================

    public interface ISubscriptionAccessCache
    {
        Task<EffectiveAccess> GetAsync(int organizationId, CancellationToken ct = default);
        void Invalidate(int organizationId);
    }

    /// <summary>
    /// Effective access per organization, cached 60 seconds. Legacy organizations and
    /// organizations without any subscription keep full access.
    /// </summary>
    public class SubscriptionAccessCache : ISubscriptionAccessCache
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly IMemoryCache _cache;

        public SubscriptionAccessCache(IServiceScopeFactory scopes, IMemoryCache cache)
        {
            _scopes = scopes;
            _cache = cache;
        }

        private static string Key(int id) => $"subscription-access:{id}";

        public async Task<EffectiveAccess> GetAsync(int organizationId, CancellationToken ct = default)
        {
            if (_cache.TryGetValue(Key(organizationId), out EffectiveAccess cached)) return cached;
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.Organizations.AsNoTracking().Where(o => o.OrganizationId == organizationId)
                .Select(o => new
                {
                    o.SubscriptionPolicy,
                    Sub = db.Subscriptions.Where(s => s.OrganizationId == o.OrganizationId).OrderByDescending(s => s.SubscriptionId)
                        .Select(s => new { S = s, Grace = s.Plan != null ? s.Plan.GraceDays : 0 }).FirstOrDefault(),
                }).FirstOrDefaultAsync(ct);

            var access = row == null || row.SubscriptionPolicy == OrganizationSubscriptionPolicy.Legacy || row.Sub == null
                ? EffectiveAccess.Full
                : SubscriptionRules.Access(SubscriptionRules.EffectiveStatus(row.Sub.S, row.Sub.Grace, DateTime.UtcNow));
            _cache.Set(Key(organizationId), access, TimeSpan.FromSeconds(60));
            return access;
        }

        public void Invalidate(int organizationId) => _cache.Remove(Key(organizationId));
    }

    /// <summary>
    /// Decision D3: when an enforced organization's subscription is expired (after grace),
    /// cancelled, suspended or still unpaid, staff can sign in and read everything but can't
    /// change records, except subscription and billing. Students are never restricted.
    /// Nothing is deleted. Returns 402 with code SUBSCRIPTION_INACTIVE.
    /// </summary>
    public class SubscriptionAccessMiddleware
    {
        private static readonly string[] AllowedPrefixes =
        {
            "/api/v1/organization/subscription", "/api/auth", "/api/v1/auth", "/api/v1/public", "/api/notification", "/api/v1/notification",
            // Phase 6: a lapsed institute can still ask for help and read/mark its notices.
            "/api/v1/organization/support-tickets", "/api/v1/notifications", "/api/v1/announcements",
        };

        private readonly RequestDelegate _next;

        public SubscriptionAccessMiddleware(RequestDelegate next) => _next = next;

        public async Task InvokeAsync(HttpContext context, ISubscriptionAccessCache access)
        {
            var user = context.User;
            if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method) || HttpMethods.IsOptions(context.Request.Method)
                || user.Identity?.IsAuthenticated != true || Caller.IsSuperAdmin(user) || user.IsInRole("Student")
                || AllowedPrefixes.Any(p => context.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase))
                || context.Request.Path.Value?.Contains("/logout", StringComparison.OrdinalIgnoreCase) == true
                || Caller.OrganizationId(user) is not int organizationId)
            {
                await _next(context);
                return;
            }

            if (await access.GetAsync(organizationId, context.RequestAborted) == EffectiveAccess.Restricted)
            {
                context.Response.StatusCode = StatusCodes.Status402PaymentRequired;
                await context.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    code = "SUBSCRIPTION_INACTIVE",
                    message = "Your Kini EduHub subscription isn't active, so changes are paused. You can still view everything. Renew from My Subscription to continue."
                });
                return;
            }
            await _next(context);
        }
    }
}
