using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

// One selected workbook: the coach who connected it and the athlete it feeds.
public sealed record ActiveSource(Guid CoachId, Guid AthleteId);

public interface IDriveRepository
{
    Task<GoogleDriveConnection?> FindConnectionAsync(Guid userId, CancellationToken ct);
    void AddConnection(GoogleDriveConnection connection);
    Task<List<DriveFile>> ListFilesAsync(Guid connectionId, CancellationToken ct);
    Task<List<SyncRun>> ListSyncRunsAsync(Guid driveFileId, CancellationToken ct);
    // Selected workbooks on connections that have not been revoked, for the scheduled reconciliation.
    Task<List<ActiveSource>> ListActiveSourcesAsync(CancellationToken ct);
    void AddFile(DriveFile file);
    Task SaveChangesAsync(CancellationToken ct);
}
