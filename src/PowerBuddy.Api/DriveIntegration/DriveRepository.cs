using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

public sealed class DriveRepository(AppDbContext db) : IDriveRepository
{
    public Task<GoogleDriveConnection?> FindConnectionAsync(Guid userId, CancellationToken ct) =>
        db.GoogleDriveConnections.Where(c => c.UserId == userId)
            .OrderByDescending(c => c.ConnectedAt)
            .FirstOrDefaultAsync(ct);

    public void AddConnection(GoogleDriveConnection connection) => db.GoogleDriveConnections.Add(connection);

    public Task<List<DriveFile>> ListFilesAsync(Guid connectionId, CancellationToken ct) =>
        db.DriveFiles.Where(f => f.ConnectionId == connectionId).ToListAsync(ct);

    public Task<List<SyncRun>> ListSyncRunsAsync(Guid driveFileId, CancellationToken ct) =>
        db.SyncRuns.AsNoTracking().Where(s => s.DriveFileId == driveFileId)
            .OrderByDescending(s => s.StartedAt)
            .Take(50)
            .ToListAsync(ct);

    public Task<List<ActiveSource>> ListActiveSourcesAsync(CancellationToken ct) =>
        db.DriveFiles.AsNoTracking()
            .Where(f => f.IsActiveSource && f.ConnectionId != null && f.Connection!.RevokedAt == null)
            .Select(f => new ActiveSource(f.Connection!.UserId, f.AthleteId))
            .ToListAsync(ct);

    public void AddFile(DriveFile file) => db.DriveFiles.Add(file);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
