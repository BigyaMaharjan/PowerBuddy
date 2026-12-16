namespace PowerBuddy.Api.DriveIntegration;

public sealed record DriveFileInfo(string Name, string MimeType, DateTimeOffset? ModifiedAt, string? HeadRevisionId);

// The file is gone, or it is not shared with the connected Google account.
public sealed class DriveFileMissingException(string message) : Exception(message);

// Google no longer accepts the stored refresh token: access was revoked or expired.
public sealed class DriveAccessRevokedException(string message) : Exception(message);

public interface IDriveGateway
{
    Task<DriveFileInfo> GetFileAsync(string refreshToken, string googleFileId, CancellationToken ct);
    Task DownloadAsync(string refreshToken, string googleFileId, Stream target, CancellationToken ct);
}
