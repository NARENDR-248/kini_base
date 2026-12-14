using TalentSphereAPI.Data;

namespace TalentSphereAPI.Services.Operations
{
    public interface IPlatformEventPublisher
    {
        Task StaffAsync(PlatformEvent e, string permission, CancellationToken ct = default);
        Task OrganizationAsync(int organizationId, PlatformEvent e, string? emailTo = null, CancellationToken ct = default);
    }

    /// <summary>
    /// For existing flows (organization approval, payments, expiry, usage limits): writes notifications
    /// in a separate scope and database context after the main change is saved, so a notification
    /// problem never rolls back or fails the business operation. Failures are logged by type only.
    /// </summary>
    public class PlatformEventPublisher : IPlatformEventPublisher
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<PlatformEventPublisher> _log;

        public PlatformEventPublisher(IServiceScopeFactory scopes, ILogger<PlatformEventPublisher> log)
        {
            _scopes = scopes;
            _log = log;
        }

        public Task StaffAsync(PlatformEvent e, string permission, CancellationToken ct = default) =>
            RunAsync(e, (n, c) => n.NotifyStaffAsync(e, permission, null, c), ct);

        public Task OrganizationAsync(int organizationId, PlatformEvent e, string? emailTo = null, CancellationToken ct = default) =>
            RunAsync(e, (n, c) => n.NotifyOrganizationAsync(organizationId, e, emailTo, c), ct);

        private async Task RunAsync(PlatformEvent e, Func<IPlatformNotifier, CancellationToken, Task> action, CancellationToken ct)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var notifier = scope.ServiceProvider.GetRequiredService<IPlatformNotifier>();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await action(notifier, ct);
                await db.SaveChangesAsync(ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.LogWarning("Platform notification {Type} ({Key}) was not stored: {Error}", e.Type, e.DedupKey, ex.GetType().Name);
            }
        }
    }
}
