using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;

namespace PowerBuddy.Api.DriveIntegration;

// Fallback for missed change signals: re-checks every selected workbook on a fixed interval (spec 4.1, phase 5).
public sealed class DriveReconciliationService(
    IServiceScopeFactory scopes, IConfiguration config, ILogger<DriveReconciliationService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(config.GetValue("Drive:ReconcileHours", 6.0)));
        while (await timer.WaitForNextTickAsync(stop))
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
                        .SyncAsync(new Caller(source.CoachId, true), source.AthleteId, stop);
                }
                catch (AppException ex)
                {
                    log.LogInformation("Reconciliation skipped athlete {AthleteId}: {Reason}", source.AthleteId, ex.Message);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Reconciliation failed for athlete {AthleteId}", source.AthleteId);
                }
            }
        }
    }
}
