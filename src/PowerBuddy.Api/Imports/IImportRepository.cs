using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

public interface IImportRepository
{
    // The placeholder source for an athlete's hand-uploaded workbooks, created on first use.
    Task<DriveFile> GetOrAddManualSourceAsync(Guid athleteId, DateTimeOffset now, CancellationToken ct);
    void AddSyncRun(SyncRun run);
    Task<SyncRun?> FindSyncRunAsync(Guid id, CancellationToken ct);
    Task<IList<ImportRunResponse>> ListRecentRunsAsync(CancellationToken ct);
    // Drops tracked changes after a failed import, so only the sync run's failure is saved.
    void ClearTracking();
    Task SaveChangesAsync(CancellationToken ct);
}
