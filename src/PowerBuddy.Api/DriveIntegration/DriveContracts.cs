using System.ComponentModel.DataAnnotations;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

public static class DriveAuth
{
    // The OAuth scheme that connects the coach's Google account. Its callback is a separate path from the Identity sign-in.
    public const string Scheme = "GoogleDrive";
    public const string CallbackPath = "/signin-google-drive";
    public const string ReadOnlyScope = "https://www.googleapis.com/auth/drive.readonly";
    public const string WorkbookMimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
}

public sealed record SelectFileRequest(Guid AthleteId, [property: Required, StringLength(255, MinimumLength = 1)] string GoogleFileId);

public sealed record DriveFileResponse(string GoogleFileId, string FileName, DateTimeOffset? LastSyncedAt);

public sealed record SyncRunResponse(
    Guid Id, SyncStatus Status, SyncTrigger TriggerType, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
    string? ErrorCode, string? ErrorMessage);

public sealed record DriveStatusResponse(
    bool Connected, DateTimeOffset? RevokedAt, string? SelectedFileName, DateTimeOffset? LastSuccessfulSyncAt,
    SyncRunResponse? LastAttempt);
