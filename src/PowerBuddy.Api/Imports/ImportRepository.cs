using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

public sealed class ImportRepository(AppDbContext db) : IImportRepository
{
    private const string ManualFileId = "manual-upload";

    public async Task<DriveFile> GetOrAddManualSourceAsync(Guid athleteId, DateTimeOffset now, CancellationToken ct) =>
        await db.DriveFiles.SingleOrDefaultAsync(f => f.ConnectionId == null && f.GoogleFileId == ManualFileId && f.AthleteId == athleteId, ct)
        ?? db.DriveFiles.Add(new DriveFile
        {
            Id = Guid.NewGuid(), ConnectionId = null, GoogleFileId = ManualFileId, AthleteId = athleteId,
            FileName = "Manual upload", MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            IsActiveSource = false, CreatedAt = now,
        }).Entity;

    public void AddSyncRun(SyncRun run) => db.SyncRuns.Add(run);

    public Task<SyncRun?> FindSyncRunAsync(Guid id, CancellationToken ct) =>
        db.SyncRuns.SingleOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IList<ImportRunResponse>> ListRecentRunsAsync(CancellationToken ct) =>
        await db.WorkbookImports.AsNoTracking()
            .OrderByDescending(r => r.ImportedAt)
            .Take(50)
            .Select(r => new ImportRunResponse(
                r.Id, r.Status, r.ParserVersion, r.WorksheetCount, r.RecognizedSheetCount, r.ImportedAt,
                r.Warnings.Select(w => new ImportWarningResponse(w.SheetName, w.CellReference, w.Severity, w.Message)).ToList()))
            .ToListAsync(ct);

    public void ClearTracking() => db.ChangeTracker.Clear();

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
