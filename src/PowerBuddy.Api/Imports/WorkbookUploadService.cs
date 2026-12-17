using Microsoft.Extensions.Caching.Memory;
using Microsoft.AspNetCore.Identity;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

public sealed class WorkbookUploadService(
    IImportRepository imports, ImportService importer, UserManager<AppUser> users, TimeProvider clock, IMemoryCache cache,
    ILogger<WorkbookUploadService> log) : IWorkbookUploadService
{
    private const string ServiceName = nameof(WorkbookUploadService);
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(15);

    // The preview keeps the exact bytes, so confirming activates what was previewed, and each preview works once.
    // shortcut: the preview lives in this instance's memory, so the confirm must reach the same instance; move it to the database when there are several instances (next-steps H.2).
    private sealed record PendingWorkbook(Guid CoachId, byte[] Bytes);

    public Task<ImportOutcome> UploadAsync(Caller coach, Guid athleteId, Stream workbook, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            var athlete = await users.FindByIdAsync(athleteId.ToString());
            if (athlete is null || !await users.IsInRoleAsync(athlete, Roles.Athlete))
                throw AppException.BadRequest("No athlete account with that id.");
            var now = clock.GetUtcNow();
            var source = await imports.GetOrAddManualSourceAsync(athlete.Id, now, ct);

            var sync = new SyncRun
            {
                Id = Guid.NewGuid(), DriveFileId = source.Id, TriggerType = SyncTrigger.Manual,
                Status = SyncStatus.Running, StartedAt = now.UtcDateTime,
            };
            imports.AddSyncRun(sync);
            await imports.SaveChangesAsync(ct);

            try
            {
                var outcome = await importer.ImportAsync(new ImportRequest(sync.Id, source.Id, athlete.Id, coach.Id), workbook, ct);
                sync.Status = Enum.Parse<SyncStatus>(outcome.Status);
                sync.CompletedAt = clock.GetUtcNow().UtcDateTime;
                await imports.SaveChangesAsync(ct);
                return outcome;
            }
            catch (Exception ex)
            {
                // The import activates nothing unless it validates, so the active program is untouched.
                var invalid = ex is InvalidDataException;
                imports.ClearTracking();
                var failed = await imports.FindSyncRunAsync(sync.Id, ct)
                    ?? throw new InvalidOperationException($"Sync run {sync.Id} disappeared during import.", ex);
                failed.Status = SyncStatus.Failed;
                failed.ErrorCode = invalid ? "invalid_workbook" : "internal_error";
                failed.ErrorMessage = ex.Message;
                failed.CompletedAt = clock.GetUtcNow().UtcDateTime;
                await imports.SaveChangesAsync(ct);

                if (invalid) throw AppException.BadRequest(ex.Message);
                throw;
            }
        });

    public Task<ImportOutcome> ConfirmAsync(Caller coach, Guid athleteId, Guid previewToken, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            if (!cache.TryGetValue(previewToken, out PendingWorkbook? pending) || pending is null || pending.CoachId != coach.Id)
                throw AppException.BadRequest("Preview expired or not found. Upload the workbook again.");
            cache.Remove(previewToken);
            return await UploadAsync(coach, athleteId, new MemoryStream(pending.Bytes), ct);
        });

    public Task<ImportPreview> PreviewAsync(Caller coach, Stream workbook, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            try
            {
                using var buffer = new MemoryStream();
                await ImportService.CopyLimitedAsync(workbook, buffer, ImportService.MaxWorkbookBytes, ct);
                var bytes = buffer.ToArray();
                var preview = await importer.PreviewAsync(new MemoryStream(bytes), ct);
                var token = Guid.NewGuid();
                cache.Set(token, new PendingWorkbook(coach.Id, bytes), PreviewLifetime);
                return preview with { PreviewToken = token };
            }
            catch (InvalidDataException ex)
            {
                throw AppException.BadRequest(ex.Message);
            }
        });

    public Task<IList<ImportRunResponse>> ListRunsAsync(CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, () => imports.ListRecentRunsAsync(ct));
}
