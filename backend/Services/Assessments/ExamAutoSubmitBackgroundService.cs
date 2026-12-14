namespace TalentSphereAPI.Services.Assessments
{
    /// <summary>
    /// Phase 7J: about once a minute, submits exam attempts whose time ran out (the student closed the tab, lost the
    /// connection, or never came back), grading the answers they saved in time. Assumes one backend instance; with
    /// several, the per-attempt claim (status update guarded by InProgress) still stops double grading.
    /// </summary>
    public class ExamAutoSubmitBackgroundService : BackgroundService
    {
        private static readonly TimeSpan Every = TimeSpan.FromSeconds(60);
        private readonly IServiceScopeFactory _scopes;
        private readonly ILogger<ExamAutoSubmitBackgroundService> _logger;

        public ExamAutoSubmitBackgroundService(IServiceScopeFactory scopes, ILogger<ExamAutoSubmitBackgroundService> logger)
        {
            _scopes = scopes;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var done = await scope.ServiceProvider.GetRequiredService<IExamAttemptService>().SubmitExpiredAsync(stoppingToken);
                    if (done > 0) _logger.LogInformation("Exam timer submitted {Count} expired attempt(s).", done);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Exam auto-submit run failed.");
                }
                try { await Task.Delay(Every, stoppingToken); } catch (OperationCanceledException) { break; }
            }
        }
    }
}
