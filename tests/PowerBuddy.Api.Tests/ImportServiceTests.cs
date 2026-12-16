using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PowerBuddy.Api.Imports;
using PowerBuddy.Api.Persistence;
using Xunit;

namespace PowerBuddy.Api.Tests;

// Needs a reachable PostgreSQL (set POWERBUDDY_TEST_DB). Without one, these tests report as skipped.
public class ImportServiceTests
{
    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("POWERBUDDY_TEST_DB")
        ?? "Host=localhost;Port=5432;Database=powerbuddy_test;Username=powerbuddy;Password=powerbuddy_dev";

    private static async Task<AppDbContext> OpenAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .UseSnakeCaseNamingConvention()
            .Options;
        var db = new AppDbContext(options);

        bool reachable;
        try { reachable = await db.Database.CanConnectAsync(); }
        catch (Exception) { reachable = false; }

        if (!reachable)
        {
            await db.DisposeAsync();
            Skip.If(true, "PostgreSQL is not reachable. Start docker compose and set POWERBUDDY_TEST_DB if needed.");
        }

        await db.Database.MigrateAsync();
        return db;
    }

    // Two sheets (BUILD, RESET), each one week, one day, one exercise with two sets.
    private static byte[] Workbook(int buildIntensity)
    {
        using var wb = new XLWorkbook();
        foreach (var name in new[] { "BUILD", "RESET" })
        {
            var ws = wb.AddWorksheet(name);
            ws.Cell(1, 1).Value = "WEEK 1";
            ws.Cell(6, 1).Value = "SUNDAY";
            string[] labels = ["Movement", "Intensity", "Weight used", "Actual RPE", "Sets", "Reps"];
            for (var i = 0; i < labels.Length; i++) ws.Cell(7, i + 1).Value = labels[i];
            ws.Cell(8, 1).Value = "Squat";
            ws.Cell(8, 2).Value = name == "BUILD" ? buildIntensity : 80;
            ws.Cell(8, 5).Value = 2;
            ws.Cell(8, 6).Value = 5;
        }
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static IQueryable<Guid> ProgramIds(AppDbContext db, Guid athleteId) =>
        db.Programs.Where(p => p.AthleteId == athleteId).Select(p => p.Id);

    private static async Task<(ImportRequest Request, ImportService Service, AppDbContext Db)> SetupAsync(Guid? driveFileId = null)
    {
        var db = await OpenAsync();
        var now = DateTimeOffset.UtcNow;
        var connection = new GoogleDriveConnection
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), GoogleSubjectId = "test-subject",
            EncryptedRefreshToken = "test", GrantedScopes = "drive.file", ConnectedAt = now,
        };
        var file = new DriveFile
        {
            Id = driveFileId ?? Guid.NewGuid(), ConnectionId = connection.Id, GoogleFileId = Guid.NewGuid().ToString(),
            FileName = "Bigya-SBD.xlsx", MimeType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            IsActiveSource = true, CreatedAt = now,
        };
        var run = new SyncRun { Id = Guid.NewGuid(), DriveFileId = file.Id, TriggerType = SyncTrigger.Manual, Status = SyncStatus.Running, StartedAt = now };
        db.GoogleDriveConnections.Add(connection);
        db.DriveFiles.Add(file);
        db.SyncRuns.Add(run);
        await db.SaveChangesAsync();

        var request = new ImportRequest(run.Id, file.Id, AthleteId: Guid.NewGuid(), CoachId: Guid.NewGuid());
        return (request, new ImportService(db, new WorkbookImport.MappingProfile(), TimeProvider.System, NullLogger<ImportService>.Instance), db);
    }

    [SkippableFact]
    public async Task First_import_activates_version_one_for_each_sheet()
    {
        var (request, service, db) = await SetupAsync();
        await using var _ = db;

        var outcome = await service.ImportAsync(request, new MemoryStream(Workbook(100)), CancellationToken.None);

        Assert.Equal("Succeeded", outcome.Status);
        Assert.Equal(2, outcome.VersionsActivated);
        var programs = await db.Programs.Where(p => p.AthleteId == request.AthleteId).ToListAsync();
        Assert.Equal(2, programs.Count);
        Assert.All(programs, p => Assert.NotNull(p.ActiveVersionId));
    }

    [SkippableFact]
    public async Task Unchanged_workbook_is_skipped()
    {
        var (request, service, db) = await SetupAsync();
        await using var _ = db;

        await service.ImportAsync(request, new MemoryStream(Workbook(100)), CancellationToken.None);
        var second = await service.ImportAsync(request, new MemoryStream(Workbook(100)), CancellationToken.None);

        Assert.Equal("NoChange", second.Status);
        Assert.Equal(2, await db.ProgramVersions.CountAsync(v => ProgramIds(db, request.AthleteId).Contains(v.ProgramId)));
    }

    [SkippableFact]
    public async Task Changed_workbook_creates_version_two_and_supersedes_version_one()
    {
        var (request, service, db) = await SetupAsync();
        await using var _ = db;

        await service.ImportAsync(request, new MemoryStream(Workbook(100)), CancellationToken.None);
        var second = await service.ImportAsync(request, new MemoryStream(Workbook(110)), CancellationToken.None);

        Assert.Equal("Succeeded", second.Status);
        var build = await db.ProgramVersions
            .Where(v => v.SheetName == "BUILD" && ProgramIds(db, request.AthleteId).Contains(v.ProgramId))
            .OrderBy(v => v.VersionNumber)
            .ToListAsync();
        Assert.Equal([ImportStatus.Superseded, ImportStatus.Active], build.Select(v => v.ImportStatus));
    }

    [SkippableFact]
    public async Task Failed_import_keeps_the_active_version()
    {
        var (request, service, db) = await SetupAsync();
        await using var _ = db;

        await service.ImportAsync(request, new MemoryStream(Workbook(100)), CancellationToken.None);
        var broken = await service.ImportAsync(request, new MemoryStream(Workbook(-1)), CancellationToken.None);

        Assert.Equal("Failed", broken.Status);
        Assert.Equal(2, await db.ProgramVersions.CountAsync(v => ProgramIds(db, request.AthleteId).Contains(v.ProgramId)));
        var build = await db.ProgramVersions
            .SingleAsync(v => v.SheetName == "BUILD" && ProgramIds(db, request.AthleteId).Contains(v.ProgramId) && v.VersionNumber == 1);
        Assert.Equal(ImportStatus.Active, build.ImportStatus);
    }
}
