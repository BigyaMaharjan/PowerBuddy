using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

public interface IDriveRepository
{
    Task<GoogleDriveConnection?> FindConnectionAsync(Guid userId, CancellationToken ct);
    void AddConnection(GoogleDriveConnection connection);
    Task<List<DriveFile>> ListFilesAsync(Guid connectionId, CancellationToken ct);
    Task<List<SyncRun>> ListSyncRunsAsync(Guid driveFileId, CancellationToken ct);
    // Connections that have not been revoked, for the scheduled reconciliation.
    Task<List<Guid>> ListActiveUserIdsAsync(CancellationToken ct);
    void AddFile(DriveFile file);
    Task SaveChangesAsync(CancellationToken ct);
}
