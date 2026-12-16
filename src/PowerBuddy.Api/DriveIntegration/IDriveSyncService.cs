using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Imports;

namespace PowerBuddy.Api.DriveIntegration;

public interface IDriveSyncService
{
    Task ConnectAsync(Caller coach, string? googleSubjectId, string? refreshToken, CancellationToken ct);
    Task<DriveFileResponse> SelectFileAsync(Caller coach, string googleFileId, CancellationToken ct);
    Task<ImportOutcome> SyncAsync(Caller coach, CancellationToken ct);
    Task<DriveStatusResponse> GetStatusAsync(Caller coach, CancellationToken ct);
    Task<IList<SyncRunResponse>> ListSyncRunsAsync(Caller coach, CancellationToken ct);
}
