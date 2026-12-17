using Hangfire;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

// Hangfire recurring job: picks up the coach's workbook edits by re-checking every selected workbook (spec 4.1).
// An unchanged file costs one Drive metadata call: the sync compares revision ids before downloading anything.
// No retries: the next scheduled run is the retry. No overlap: a slow run makes the next one wait.
[AutomaticRetry(Attempts = 0)]
[DisableConcurrentExecution(timeoutInSeconds: 10 * 60)]
public sealed class DriveSyncJob(IServiceScopeFactory scopes, ILogger<DriveSyncJob> log)
{
    public const string Id = "drive-sync";

    public async Task RunAsync(CancellationToken stop)
    {
        List<ActiveSource> sources;
        await using (var scope = scopes.CreateAsyncScope())
        {
            sources = await scope.ServiceProvider.GetRequiredService<IDriveRepository>().ListActiveSourcesAsync(stop);
        }

        // One scope per workbook, so one failed sync cannot leave tracked changes behind for the next.
        foreach (var source in sources)
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IDriveSyncService>()
                    .SyncAsync(new Caller(source.CoachId, true), source.AthleteId, SyncTrigger.Scheduled, stop);
            }
            catch (AppException ex)
            {
                log.LogInformation("Scheduled sync skipped athlete {AthleteId}: {Reason}", source.AthleteId, ex.Message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Scheduled sync failed for athlete {AthleteId}", source.AthleteId);
            }
        }
    }
}
