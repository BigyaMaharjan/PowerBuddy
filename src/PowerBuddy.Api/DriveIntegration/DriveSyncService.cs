using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.Imports;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.DriveIntegration;

// Connects the coach's Drive account, selects one workbook per athlete, and imports it through the same ImportService as uploads.
public sealed class DriveSyncService(
    IDriveRepository drive, IImportRepository imports, IDriveGateway gateway, IDataProtectionProvider protection,
    ImportService importer, UserManager<AppUser> users, TimeProvider clock, ILogger<DriveSyncService> log) : IDriveSyncService
{
    private const string ServiceName = nameof(DriveSyncService);

    // Refresh tokens are encrypted at rest with ASP.NET Core Data Protection, so a database leak alone does not expose them.
    private readonly IDataProtector tokens = protection.CreateProtector("GoogleDrive.RefreshToken");

    public Task ConnectAsync(Caller coach, string? googleSubjectId, string? refreshToken, CancellationToken ct) =>
        ServiceCall.ExecuteAsync(log, ServiceName, async () =>
        {
            // Google issues a refresh token only on consent; without one the connection cannot sync later.
            if (string.IsNullOrEmpty(googleSubjectId) || string.IsNullOrEmpty(refreshToken))
                throw AppException.BadRequest("Google did not grant offline access. Try connecting again.");

            var now = clock.GetUtcNow();
            var connection = await drive.FindConnectionAsync(coach.Id, ct);
            if (connection is null)
            {
                connection = new GoogleDriveConnection
                {
                    Id = Guid.NewGuid(), UserId = coach.Id, GoogleSubjectId = googleSubjectId,
                    EncryptedRefreshToken = "", GrantedScopes = DriveAuth.ReadOnlyScope, ConnectedAt = now,
                };
                drive.AddConnection(connection);
            }

            connection.GoogleSubjectId = googleSubjectId;
            connection.EncryptedRefreshToken = tokens.Protect(refreshToken);
            connection.GrantedScopes = DriveAuth.ReadOnlyScope;
            connection.ConnectedAt = now;
            connection.LastValidatedAt = now;
            connection.RevokedAt = null;
            await drive.SaveChangesAsync(ct);
        });

    public Task<DriveFileResponse> SelectFileAsync(Caller coach, Guid athleteId, string googleFileId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var connection = await RequireConnectionAsync(coach, ct);
            await RequireAthleteAsync(athleteId);
            DriveFileInfo info;
            try
            {
                info = await gateway.GetFileAsync(tokens.Unprotect(connection.EncryptedRefreshToken), googleFileId, ct);
            }
            catch (DriveFileMissingException)
            {
                throw AppException.NotFound();
            }
            catch (DriveAccessRevokedException)
            {
                await MarkRevokedAsync(connection, ct);
                throw RevokedError();
            }

            if (info.MimeType != DriveAuth.WorkbookMimeType)
                throw AppException.BadRequest("Only .xlsx workbooks can be selected.");

            // Only this athlete's selection changes. The coach's other athletes keep their workbooks.
            var files = (await drive.ListFilesAsync(connection.Id, ct)).Where(f => f.AthleteId == athleteId).ToList();
            foreach (var other in files) other.IsActiveSource = false;

            var file = files.FirstOrDefault(f => f.GoogleFileId == googleFileId);
            if (file is null)
            {
                file = new DriveFile
                {
                    Id = Guid.NewGuid(), ConnectionId = connection.Id, AthleteId = athleteId, GoogleFileId = googleFileId,
                    FileName = info.Name, MimeType = info.MimeType, CreatedAt = clock.GetUtcNow(),
                };
                drive.AddFile(file);
            }

            file.FileName = info.Name;
            file.MimeType = info.MimeType;
            file.IsActiveSource = true;
            await drive.SaveChangesAsync(ct);
            return new DriveFileResponse(file.GoogleFileId, file.FileName, file.LastSyncedAt);
        });

    public Task<ImportOutcome> SyncAsync(Caller coach, Guid athleteId, SyncTrigger trigger, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var connection = await RequireConnectionAsync(coach, ct);
            var file = await ActiveFileAsync(connection, athleteId, ct)
                ?? throw AppException.Conflict("Select a workbook for this athlete before syncing.");
            await RequireAthleteAsync(athleteId);

            var sync = new SyncRun
            {
                Id = Guid.NewGuid(), DriveFileId = file.Id, TriggerType = trigger,
                Status = SyncStatus.Running, StartedAt = clock.GetUtcNow(),
            };
            imports.AddSyncRun(sync);
            await drive.SaveChangesAsync(ct);

            try
            {
                return await ImportLatestAsync(coach, athleteId, connection, file, sync, ct);
            }
            catch (DriveAccessRevokedException ex)
            {
                connection.RevokedAt = clock.GetUtcNow();
                await drive.SaveChangesAsync(ct);
                await FailAsync(sync, "access_revoked", ex, ct);
                throw RevokedError();
            }
            catch (DriveFileMissingException ex)
            {
                await FailAsync(sync, "file_not_found", ex, ct);
                throw new AppException(StatusCodes.Status404NotFound,
                    "The selected workbook is missing or no longer shared with the connected Google account.");
            }
            catch (Exception ex) when (ex is not AppException)
            {
                // The import activates nothing unless it validates, so the active program is untouched.
                var invalid = ex is InvalidDataException;
                await FailAsync(sync, invalid ? "invalid_workbook" : "internal_error", ex, ct);
                if (invalid) throw AppException.BadRequest(ex.Message);
                throw;
            }
        });

    public Task<DriveStatusResponse> GetStatusAsync(Caller coach, Guid athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var connection = await drive.FindConnectionAsync(coach.Id, ct);
            if (connection is null) return new DriveStatusResponse(false, null, null, null, null);

            var file = await ActiveFileAsync(connection, athleteId, ct);
            var runs = file is null ? new List<SyncRun>() : await drive.ListSyncRunsAsync(file.Id, ct);
            var lastSuccess = runs.FirstOrDefault(r => r.Status is SyncStatus.Succeeded or SyncStatus.NoChange);
            return new DriveStatusResponse(
                connection.RevokedAt is null, connection.RevokedAt, file?.FileName,
                lastSuccess?.CompletedAt, runs.Select(Map).FirstOrDefault());
        });

    public Task<IList<SyncRunResponse>> ListSyncRunsAsync(Caller coach, Guid athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<SyncRunResponse>>(log, ServiceName, async () =>
        {
            var connection = await drive.FindConnectionAsync(coach.Id, ct);
            var file = connection is null ? null : await ActiveFileAsync(connection, athleteId, ct);
            if (file is null) return new List<SyncRunResponse>();
            return (await drive.ListSyncRunsAsync(file.Id, ct)).Select(Map).ToList();
        });

    private async Task<DriveFile?> ActiveFileAsync(GoogleDriveConnection connection, Guid athleteId, CancellationToken ct) =>
        (await drive.ListFilesAsync(connection.Id, ct)).FirstOrDefault(f => f.AthleteId == athleteId && f.IsActiveSource);

    private static SyncRunResponse Map(SyncRun r) =>
        new(r.Id, r.Status, r.TriggerType, r.StartedAt, r.CompletedAt, r.ErrorCode, r.ErrorMessage);

    private async Task<ImportOutcome> ImportLatestAsync(
        Caller coach, Guid athleteId, GoogleDriveConnection connection, DriveFile file, SyncRun sync, CancellationToken ct)
    {
        var token = tokens.Unprotect(connection.EncryptedRefreshToken);
        var info = await gateway.GetFileAsync(token, file.GoogleFileId, ct);
        sync.DetectedDriveVersion = info.HeadRevisionId;

        var now = clock.GetUtcNow();
        if (info.HeadRevisionId is not null && info.HeadRevisionId == file.DriveVersion)
        {
            sync.Status = SyncStatus.NoChange;
            sync.CompletedAt = now;
            file.LastSyncedAt = now;
            await drive.SaveChangesAsync(ct);
            return new ImportOutcome("NoChange", 0, 0, 0);
        }

        using var buffer = new MemoryStream();
        await gateway.DownloadAsync(token, file.GoogleFileId, buffer, ct);
        buffer.Position = 0;

        var outcome = await importer.ImportAsync(new ImportRequest(sync.Id, file.Id, athleteId, coach.Id), buffer, ct);
        sync.Status = Enum.Parse<SyncStatus>(outcome.Status);
        sync.CompletedAt = clock.GetUtcNow();
        // Only a validated import moves the stored revision, so a failed workbook is retried on the next sync.
        if (outcome.Status != "Failed")
        {
            file.DriveVersion = info.HeadRevisionId;
            file.DriveModifiedAt = info.ModifiedAt;
        }
        await drive.SaveChangesAsync(ct);
        return outcome;
    }

    private async Task<GoogleDriveConnection> RequireConnectionAsync(Caller coach, CancellationToken ct)
    {
        var connection = await drive.FindConnectionAsync(coach.Id, ct)
            ?? throw AppException.Conflict("Connect Google Drive first.");
        if (connection.RevokedAt is not null) throw RevokedError();
        return connection;
    }

    private async Task RequireAthleteAsync(Guid athleteId)
    {
        var athlete = await users.FindByIdAsync(athleteId.ToString());
        if (athlete is null || !await users.IsInRoleAsync(athlete, Roles.Athlete))
            throw AppException.BadRequest("No athlete account with that id.");
    }

    private async Task MarkRevokedAsync(GoogleDriveConnection connection, CancellationToken ct)
    {
        connection.RevokedAt = clock.GetUtcNow();
        await drive.SaveChangesAsync(ct);
    }

    // Records the failure on the sync run only. Tracked changes are dropped first, as after any failed import.
    private async Task FailAsync(SyncRun sync, string code, Exception ex, CancellationToken ct)
    {
        imports.ClearTracking();
        var failed = await imports.FindSyncRunAsync(sync.Id, ct)
            ?? throw new InvalidOperationException($"Sync run {sync.Id} disappeared during sync.", ex);
        failed.Status = SyncStatus.Failed;
        failed.ErrorCode = code;
        failed.ErrorMessage = ex.Message;
        failed.CompletedAt = clock.GetUtcNow();
        await imports.SaveChangesAsync(ct);
    }

    private static AppException RevokedError() =>
        AppException.Conflict("Google Drive access was revoked. Connect Google Drive again.");
}
