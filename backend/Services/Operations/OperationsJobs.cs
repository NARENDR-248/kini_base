using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Data;
using TalentSphereAPI.Enums;
using TalentSphereAPI.Models;
using P = TalentSphereAPI.Services.Access.PlatformPermissionCodes;

namespace TalentSphereAPI.Services.Operations
{
    /// <summary>
    /// Sends queued platform emails with retries (1, 5, 15, 60 minutes; failed after 5 attempts).
    /// Disabled with PlatformOperations:EmailWorkerEnabled=false (tests and isolated test instances).
    /// Logs only ids and exception types, never addresses, bodies or credentials.
    /// </summary>
    public class EmailOutboxProcessor
    {
        public const int MaxAttempts = 5;
        private static readonly int[] BackoffMinutes = { 1, 5, 15, 60 };
        private readonly ApplicationDbContext _db;
        private readonly IEmailService _email;
        private readonly TimeProvider _clock;
        private readonly ILogger<EmailOutboxProcessor>? _log;

        public EmailOutboxProcessor(ApplicationDbContext db, IEmailService email, TimeProvider? clock = null, ILogger<EmailOutboxProcessor>? log = null)
        {
            _db = db;
            _email = email;
            _clock = clock ?? TimeProvider.System;
            _log = log;
        }

        public async Task<int> ProcessAsync(int batch = 20, CancellationToken ct = default)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var due = await _db.PlatformEmailOutbox.Where(m => m.Status == OutboxStatus.Pending && m.NextAttemptAt <= now)
                .OrderBy(m => m.NextAttemptAt).Take(batch).ToListAsync(ct);
            foreach (var m in due)
            {
                m.Attempts++;
                try
                {
                    await _email.SendEmailAsync(m.ToEmail, m.Subject, m.HtmlBody);
                    m.Status = OutboxStatus.Sent;
                    m.SentAt = _clock.GetUtcNow().UtcDateTime;
                    m.LastError = null;
                }
                catch (Exception ex)
                {
                    m.LastError = ex.GetType().Name;
                    if (m.Attempts >= MaxAttempts) m.Status = OutboxStatus.Failed;
                    else m.NextAttemptAt = now.AddMinutes(BackoffMinutes[Math.Min(m.Attempts - 1, BackoffMinutes.Length - 1)]);
                    _log?.LogWarning("Platform email {Id} attempt {Attempt} failed ({Error})", m.Id, m.Attempts, m.LastError);
                }
                await _db.SaveChangesAsync(ct);
            }
            return due.Count;
        }
    }

    /// <summary>Notifies once when a ticket's SLA becomes overdue (assignee, or the escalation role).</summary>
    public class SupportSlaMonitor
    {
        private readonly ApplicationDbContext _db;
        private readonly IPlatformNotifier _notifier;
        private readonly PlatformSettingsService _settings;
        private readonly TimeProvider _clock;

        public SupportSlaMonitor(ApplicationDbContext db, IPlatformNotifier notifier, PlatformSettingsService settings, TimeProvider? clock = null)
        {
            _db = db;
            _notifier = notifier;
            _settings = settings;
            _clock = clock ?? TimeProvider.System;
        }

        public async Task<int> ProcessAsync(CancellationToken ct = default)
        {
            var now = _clock.GetUtcNow().UtcDateTime;
            var support = await _settings.GetSectionAsync<SupportSettings>("support", ct);
            var candidates = await _db.PlatformSupportTickets.AsNoTracking()
                .Where(t => t.SlaPausedAt == null && t.Status != SupportTicketStatus.Resolved && t.Status != SupportTicketStatus.Closed
                            && ((t.FirstResponseAt == null && t.FirstResponseDueAt < now) || (t.ResolvedAt == null && t.ResolutionDueAt < now)))
                .Take(100).ToListAsync(ct);
            var escalation = string.IsNullOrWhiteSpace(support.Escalation.NotifyRoleOnOverdue) ? null
                : await _db.PlatformUserRoles.AsNoTracking().Where(r => r.Role!.Code == support.Escalation.NotifyRoleOnOverdue).Select(r => r.SuperAdminId).ToListAsync(ct);
            foreach (var t in candidates)
            {
                var kind = t.FirstResponseAt == null && t.FirstResponseDueAt < now ? "first-response" : "resolution";
                var due = kind == "first-response" ? t.FirstResponseDueAt : t.ResolutionDueAt;
                var recipients = new List<int>();
                if (t.AssignedToSuperAdminId != null) recipients.Add(t.AssignedToSuperAdminId.Value);
                if (escalation != null) recipients.AddRange(escalation);
                var e = new PlatformEvent(NotificationType.SupportTicketAssigned, $"{t.TicketNumber} is overdue ({kind})",
                    $"{t.Priority} · {t.Subject}", $"/super-admin/support/{t.TicketId}", ReferenceType.SupportTicket, t.TicketId,
                    $"ticket:{t.TicketId}:overdue:{kind}:{due:yyyyMMddHHmm}");
                if (recipients.Count > 0) await _notifier.NotifyStaffAsync(e, P.SupportView, recipients.Distinct(), ct);
                else await _notifier.NotifyStaffAsync(e, P.SupportAssign, null, ct);
            }
            if (candidates.Count > 0) await _db.SaveChangesAsync(ct);
            return candidates.Count;
        }
    }

    /// <summary>Runs the Phase 6 jobs every minute in separate scopes; one failing job doesn't stop the others.</summary>
    public class PlatformOperationsBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly IConfiguration _config;
        private readonly ILogger<PlatformOperationsBackgroundService> _log;

        public PlatformOperationsBackgroundService(IServiceScopeFactory scopes, IConfiguration config, ILogger<PlatformOperationsBackgroundService> log)
        {
            _scopes = scopes;
            _config = config;
            _log = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_config.GetValue("PlatformOperations:JobsEnabled", true)) return;
            var emailEnabled = _config.GetValue("PlatformOperations:EmailWorkerEnabled", true);
            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                await RunAsync<AnnouncementService>("announcements", (s, ct) => s.ProcessDueAsync(ct), stoppingToken);
                await RunAsync<SupportSlaMonitor>("support SLA", (s, ct) => s.ProcessAsync(ct), stoppingToken);
                if (emailEnabled) await RunAsync<EmailOutboxProcessor>("email outbox", (s, ct) => s.ProcessAsync(20, ct), stoppingToken);
                try { await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        private async Task RunAsync<T>(string name, Func<T, CancellationToken, Task<int>> job, CancellationToken ct) where T : notnull
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await job(scope.ServiceProvider.GetRequiredService<T>(), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _log.LogError("Platform operations job '{Job}' failed: {Error}", name, ex.GetType().Name);
            }
        }
    }
}
