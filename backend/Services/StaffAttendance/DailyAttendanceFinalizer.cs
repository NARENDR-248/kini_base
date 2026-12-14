namespace TalentSphereAPI.Services.StaffAttendance
{
    /// <summary>
    /// HRMS Phase 1, Step 5 (D5): every 5 minutes, stores the daily status of each tracked staff member whose day has
    /// closed (shift end + missed-check-out grace), for institutes that set a processing start date. Off for an institute
    /// until its admin sets that date. Idempotent: days already stored are skipped, so a restart simply catches up
    /// (at most <see cref="AttendanceSummaryService.CatchUpDays"/> days back, never before the start date).
    /// The existing 6:15 PM late-checkout job keeps running unchanged for the existing screens.
    /// </summary>
    public class DailyAttendanceFinalizer : BackgroundService
    {
        public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<DailyAttendanceFinalizer> _log;

        public DailyAttendanceFinalizer(IServiceScopeFactory scopes, ILogger<DailyAttendanceFinalizer> log)
        {
            _scopes = scopes;
            _log = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Let the application finish starting first.
            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); } catch (OperationCanceledException) { return; }
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var svc = scope.ServiceProvider.GetRequiredService<IAttendanceSummaryService>();
                    var r = await svc.FinalizeDueAsync(stoppingToken);
                    if (r.Written > 0)
                        _log.LogInformation("Daily attendance finalizer stored {Written} day(s).", r.Written);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
                catch (Exception ex)
                {
                    _log.LogError(ex, "Daily attendance finalizer failed; it will retry.");
                }
                try { await Task.Delay(Interval, stoppingToken); } catch (OperationCanceledException) { return; }
            }
        }
    }
}
