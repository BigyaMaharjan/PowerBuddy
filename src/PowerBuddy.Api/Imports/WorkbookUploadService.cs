using Microsoft.AspNetCore.Identity;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

public sealed class WorkbookUploadService(
    IImportRepository imports, ImportService importer, UserManager<AppUser> users, TimeProvider clock,
    ILogger<WorkbookUploadService> log) : IWorkbookUploadService
{
    private const string ServiceName = nameof(WorkbookUploadService);

    public Task<ImportOutcome> UploadAsync(Caller coach, Stream workbook, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            // One athlete and one coach in this release, so the athlete is the single member of the Athlete role.
            var athlete = (await users.GetUsersInRoleAsync(Roles.Athlete)).FirstOrDefault()
                ?? throw AppException.Conflict("No athlete account exists yet.");
            var now = clock.GetUtcNow();
            var source = await imports.GetOrAddManualSourceAsync(now, ct);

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

    public Task<ImportPreview> PreviewAsync(Stream workbook, CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, async () =>
        {
            try
            {
                return await importer.PreviewAsync(workbook, ct);
            }
            catch (InvalidDataException ex)
            {
                throw AppException.BadRequest(ex.Message);
            }
        });

    public Task<IList<ImportRunResponse>> ListRunsAsync(CancellationToken ct) =>
        ServiceCall.RunAsync(log, ServiceName, () => imports.ListRecentRunsAsync(ct));
}
