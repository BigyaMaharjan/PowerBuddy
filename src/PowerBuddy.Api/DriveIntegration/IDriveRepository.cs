using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

public interface IDriveRepository
{
    Task<GoogleDriveConnection?> FindConnectionAsync(Guid userId, CancellationToken ct);
    void AddConnection(GoogleDriveConnection connection);
    Task<List<DriveFile>> ListFilesAsync(Guid connectionId, CancellationToken ct);
    void AddFile(DriveFile file);
    Task SaveChangesAsync(CancellationToken ct);
}
