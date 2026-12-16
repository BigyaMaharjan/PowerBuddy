using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;

namespace PowerBuddy.Api.DriveIntegration;

// Fallback for missed change signals: re-checks every connected coach's workbook on a fixed interval (spec 4.1, phase 5).
public sealed class DriveReconciliationService(
    IServiceScopeFactory scopes, IConfiguration config, ILogger<DriveReconciliationService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(config.GetValue("Drive:ReconcileHours", 6.0)));
        while (await timer.WaitForNextTickAsync(stop))
        {
            List<Guid> userIds;
            await using (var scope = scopes.CreateAsyncScope())
            {
                userIds = await scope.ServiceProvider.GetRequiredService<IDriveRepository>().ListActiveUserIdsAsync(stop);
            }

            // One scope per coach, so one failed sync cannot leave tracked changes behind for the next.
            foreach (var userId in userIds)
            {
                await using var scope = scopes.CreateAsyncScope();
                try
                {
                    await scope.ServiceProvider.GetRequiredService<IDriveSyncService>().SyncAsync(new Caller(userId, true), stop);
                }
                catch (AppException ex)
                {
                    log.LogInformation("Reconciliation skipped user {UserId}: {Reason}", userId, ex.Message);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Reconciliation failed for user {UserId}", userId);
                }
            }
        }
    }
}
