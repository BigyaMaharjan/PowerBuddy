using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Common;
using PowerBuddy.Api.Persistence;
using WB = PowerBuddy.WorkbookImport;

namespace PowerBuddy.Api.Imports;

public sealed record ImportRequest(
    Guid SyncRunId,
    Guid DriveFileId,
    Guid AthleteId,
    Guid CoachId);

public sealed record ImportOutcome(string Status, int VersionsActivated, int Errors, int Warnings);

// Turns a validated workbook into immutable program versions. A failed import never touches the active version.
public sealed class ImportService(AppDbContext db, WB.MappingProfile mapping, TimeProvider clock, ILogger<ImportService> log)
{
    public const long MaxWorkbookBytes = 20 * 1024 * 1024;
    public const string ParserVersion = "1.0";

    // shortcut: per-file in-process lock, only safe with one API instance; upgrade to a PostgreSQL advisory lock before scaling out.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> FileLocks = new();

    public Task<ImportOutcome> ImportAsync(ImportRequest request, Stream source, CancellationToken ct) =>
        ServiceCall.RunAsync(log, nameof(ImportService), () => ImportCoreAsync(request, source, ct));

    // Parses and reports what an import would do. Nothing is written, so the active program is never touched.
    public Task<ImportPreview> PreviewAsync(Stream source, CancellationToken ct) =>
        ServiceCall.RunAsync(log, nameof(ImportService), async () =>
        {
            using var buffer = new MemoryStream();
            await CopyLimitedAsync(source, buffer, MaxWorkbookBytes, ct);
            buffer.Position = 0;
            var parsed = WB.WorkbookParser.Parse(buffer, mapping);
            var hash = ContentHash(parsed);
            var unchanged = await db.DriveFiles.AnyAsync(f => f.Checksum == hash, ct);

            var sheets = parsed.Programs.Select(p => new PreviewSheet(
                p.SheetName,
                p.Weeks.Count,
                p.Weeks.Sum(w => w.Days.Count),
                p.Weeks.Sum(w => w.Days.Sum(d => d.Exercises.Count)),
                p.Weeks.Sum(w => w.Days.Sum(d => d.Exercises.Sum(e => e.Sets.Count))),
                p.HasErrors)).ToList();
            var issues = ToWarnings(parsed)
                .Select(w => new ImportWarningResponse(w.SheetName, w.CellReference, w.Severity, w.Message)).ToList();
            return new ImportPreview(hash, unchanged, !parsed.HasErrors, sheets, issues);
        });

    // Hashes the parsed weeks, not the file bytes. Excel and ClosedXML stamp save times into the file, so the same content
    // can arrive as different bytes; that must not look like a new version.
    private static string ContentHash(WB.WorkbookParseResult parsed) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            parsed.Programs.Select(p => new { p.SheetName, p.Weeks })))).ToLowerInvariant();

    private async Task<ImportOutcome> ImportCoreAsync(ImportRequest request, Stream source, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await CopyLimitedAsync(source, buffer, MaxWorkbookBytes, ct);
        buffer.Position = 0;
        var parsed = WB.WorkbookParser.Parse(buffer, mapping);
        var hash = ContentHash(parsed);

        var gate = FileLocks.GetOrAdd(request.DriveFileId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            return await ImportLockedAsync(request, parsed, hash, ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<ImportOutcome> ImportLockedAsync(ImportRequest request, WB.WorkbookParseResult parsed, string hash, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var file = await db.DriveFiles.SingleAsync(f => f.Id == request.DriveFileId, ct);

        if (file.Checksum == hash)
        {
            db.WorkbookImports.Add(NewRun(request, "NoChange", now, 0, 0, []));
            file.LastSyncedAt = now;
            await db.SaveChangesAsync(ct);
            return new ImportOutcome("NoChange", 0, 0, 0);
        }

        var warnings = ToWarnings(parsed);
        var errorCount = warnings.Count(w => w.Severity == ImportIssueSeverity.Error);
        var warningCount = warnings.Count(w => w.Severity == ImportIssueSeverity.Warning);

        if (parsed.HasErrors)
        {
            // Checksum is left unchanged so the next sync retries once the workbook is fixed.
            db.WorkbookImports.Add(NewRun(request, "Failed", now, parsed.Programs.Count, 0, warnings));
            file.LastSyncedAt = now;
            await db.SaveChangesAsync(ct);
            return new ImportOutcome("Failed", 0, errorCount, warningCount);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var activated = 0;
        foreach (var sheet in parsed.Programs)
        {
            var program = await db.Programs.SingleOrDefaultAsync(
                p => p.AthleteId == request.AthleteId && p.Name == sheet.SheetName, ct);
            if (program is null)
            {
                program = new TrainingProgram
                {
                    Id = Guid.NewGuid(), Name = sheet.SheetName, AthleteId = request.AthleteId,
                    CoachId = request.CoachId, CreatedAt = now.UtcDateTime,
                };
                db.Programs.Add(program);
            }

            var nextNumber = await db.ProgramVersions
                .Where(v => v.ProgramId == program.Id)
                .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;

            var version = new ProgramVersion
            {
                Id = Guid.NewGuid(), ProgramId = program.Id, DriveFileId = file.Id,
                VersionNumber = nextNumber + 1, ContentHash = hash, SheetName = sheet.SheetName,
                SourceDriveVersion = file.DriveVersion, SourceModifiedAt = file.DriveModifiedAt,
                ImportStatus = ImportStatus.Validated, ImportedAt = now.UtcDateTime,
                Weeks = BuildWeeks(sheet),
            };
            db.ProgramVersions.Add(version);

            // Activate only after validation passed. The previous version is kept, not rewritten.
            if (program.ActiveVersionId is { } previousId)
            {
                var previous = await db.ProgramVersions.SingleAsync(v => v.Id == previousId, ct);
                previous.ImportStatus = ImportStatus.Superseded;
            }
            version.ImportStatus = ImportStatus.Active;
            version.ActivatedAt = now.UtcDateTime;
            program.ActiveVersionId = version.Id;

            db.AuditEvents.Add(new AuditEvent
            {
                Id = Guid.NewGuid(), OccurredAt = now, ActorUserId = null, EventType = "ProgramVersionActivated",
                DetailsJson = JsonSerializer.Serialize(new { sheet = sheet.SheetName, version.VersionNumber, contentHash = hash }),
            });
            activated++;
        }

        file.Checksum = hash;
        file.LastSyncedAt = now.UtcDateTime;
        db.WorkbookImports.Add(NewRun(request, "Succeeded", now, parsed.Programs.Count, parsed.Programs.Count, warnings));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new ImportOutcome("Succeeded", activated, errorCount, warningCount);
    }

    private static List<TrainingWeek> BuildWeeks(WB.ParsedProgram sheet) =>
        sheet.Weeks.Select((w, wi) => new TrainingWeek
        {
            Id = Guid.NewGuid(), WeekNumber = w.WeekNumber, SortOrder = wi + 1,
            Days = w.Days.Select(d => new TrainingDay
            {
                Id = Guid.NewGuid(), DayNumber = d.DayNumber, Name = d.DayName, SourceReference = d.SourceReference,
                Exercises = d.Exercises.Select(e => new PrescribedExercise
                {
                    Id = Guid.NewGuid(), ExerciseName = e.Name, SortOrder = e.SortOrder, Tempo = e.Tempo,
                    Rest = e.Rest, SourceReference = e.SourceReference,
                    Sets = e.Sets.Select(s => new PrescribedSet
                    {
                        Id = Guid.NewGuid(), SetNumber = s.SetNumber, TargetRepsMin = s.RepsMin,
                        TargetRepsMax = s.RepsMax, TargetWeightKg = s.TargetWeightKg, TargetEffort = s.TargetEffort,
                        EffortScale = s.EffortScale, RawIntensity = s.RawIntensity, SourceReference = s.CellReference,
                    }).ToList(),
                }).ToList(),
            }).ToList(),
        }).ToList();

    private static List<ImportWarning> ToWarnings(WB.WorkbookParseResult result)
    {
        var list = result.WorkbookIssues.Select(i => Map(i)).ToList();
        list.AddRange(result.Programs.SelectMany(p => p.Issues).Select(Map));
        return list;
    }

    private static ImportWarning Map(WB.ImportIssue i) => new()
    {
        Id = Guid.NewGuid(),
        SheetName = i.SheetName,
        CellReference = i.CellReference,
        Severity = Enum.Parse<ImportIssueSeverity>(i.Severity.ToString()),
        Message = i.Message,
    };

    private WorkbookImportRun NewRun(
        ImportRequest request, string status, DateTimeOffset now, int worksheets, int recognized, List<ImportWarning> warnings) =>
        new()
        {
            Id = Guid.NewGuid(), SyncRunId = request.SyncRunId, ParserVersion = ParserVersion, Status = status,
            WorksheetCount = worksheets, RecognizedSheetCount = recognized, ImportedAt = now.UtcDateTime,
            Warnings = warnings,
        };

    internal static async Task CopyLimitedAsync(Stream source, Stream destination, long limit, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > limit) throw new InvalidDataException($"Workbook exceeds the {limit} byte limit.");
            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
        }
    }
}
