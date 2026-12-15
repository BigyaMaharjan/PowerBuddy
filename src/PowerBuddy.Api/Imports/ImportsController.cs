using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

[ApiController]
[Route("api/imports")]
[Authorize(Policy = Roles.Coach)]
public sealed class ImportsController(
    AppDbContext db, ImportService imports, UserManager<AppUser> users, TimeProvider clock) : ControllerBase
{
    // Placeholder source for workbooks uploaded by hand rather than fetched from Google Drive.
    private const string ManualFileId = "manual-upload";

    [HttpPost("upload")]
    [RequestSizeLimit(ImportService.MaxWorkbookBytes + 1024 * 1024)]
    public async Task<IActionResult> Upload([Required] IFormFile file, CancellationToken ct)
    {
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Problem("Only .xlsx workbooks are accepted.", statusCode: StatusCodes.Status400BadRequest);

        // One athlete and one coach in this release, so the athlete is the single member of the Athlete role.
        var athlete = (await users.GetUsersInRoleAsync(Roles.Athlete)).FirstOrDefault();
        if (athlete is null)
            return Problem("No athlete account exists yet.", statusCode: StatusCodes.Status409Conflict);
        var coachId = User.Id();
        var now = clock.GetUtcNow();

        var drive = await db.DriveFiles.SingleOrDefaultAsync(f => f.ConnectionId == null && f.GoogleFileId == ManualFileId, ct)
            ?? db.DriveFiles.Add(new DriveFile
            {
                Id = Guid.NewGuid(), ConnectionId = null, GoogleFileId = ManualFileId,
                FileName = "Manual upload", MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                IsActiveSource = false, CreatedAt = now,
            }).Entity;

        var sync = new SyncRun { Id = Guid.NewGuid(), DriveFileId = drive.Id, TriggerType = SyncTrigger.Manual, Status = SyncStatus.Running, StartedAt = now.UtcDateTime };
        db.SyncRuns.Add(sync);
        await db.SaveChangesAsync(ct);

        try
        {
            await using var stream = file.OpenReadStream();
            var outcome = await imports.ImportAsync(new ImportRequest(sync.Id, drive.Id, athlete.Id, coachId), stream, ct);
            sync.Status = Enum.Parse<SyncStatus>(outcome.Status);
            sync.CompletedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            return Ok(outcome);
        }
        catch (InvalidDataException ex)
        {
            // Too large or not a readable workbook. Nothing was activated, so the active program is untouched.
            db.ChangeTracker.Clear();
            var failed = await db.SyncRuns.SingleAsync(s => s.Id == sync.Id, ct);
            failed.Status = SyncStatus.Failed;
            failed.ErrorCode = "invalid_workbook";
            failed.ErrorMessage = ex.Message;
            failed.CompletedAt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var runs = await db.WorkbookImports.AsNoTracking()
            .OrderByDescending(r => r.ImportedAt)
            .Take(50)
            .Select(r => new ImportRunResponse(
                r.Id, r.Status, r.ParserVersion, r.WorksheetCount, r.RecognizedSheetCount, r.ImportedAt,
                r.Warnings.Select(w => new ImportWarningResponse(w.SheetName, w.CellReference, w.Severity, w.Message)).ToList()))
            .ToListAsync(ct);
        return Ok(runs);
    }
}

public sealed record ImportRunResponse(
    Guid Id, string Status, string ParserVersion, int WorksheetCount, int RecognizedSheetCount,
    DateTimeOffset ImportedAt, IList<ImportWarningResponse> Warnings);

public sealed record ImportWarningResponse(string? SheetName, string? CellReference, ImportIssueSeverity Severity, string Message);
