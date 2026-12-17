using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Imports;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

public interface IDriveSyncService
{
    Task ConnectAsync(Caller coach, string? googleSubjectId, string? refreshToken, CancellationToken ct);
    Task<DriveFileResponse> SelectFileAsync(Caller coach, Guid athleteId, string googleFileId, CancellationToken ct);
    Task<ImportOutcome> SyncAsync(Caller coach, Guid athleteId, SyncTrigger trigger, CancellationToken ct);
    Task<DriveStatusResponse> GetStatusAsync(Caller coach, Guid athleteId, CancellationToken ct);
    Task<IList<SyncRunResponse>> ListSyncRunsAsync(Caller coach, Guid athleteId, CancellationToken ct);
}
