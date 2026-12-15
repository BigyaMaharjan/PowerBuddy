using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Programs;

// Read-only. Programs only change through the import pipeline, never through the API.
[ApiController]
[Authorize]
[Route("api")]
public sealed class ProgramsController(AppDbContext db) : ControllerBase
{
    [HttpGet("programs/active")]
    public async Task<IActionResult> Active(CancellationToken ct)
    {
        var isCoach = User.IsInRole(Roles.Coach);
        var userId = User.Id();
        var programs = await db.Programs.AsNoTracking()
            .Where(p => p.ActiveVersionId != null && (isCoach || p.AthleteId == userId))
            .OrderBy(p => p.Name)
            .Select(p => new ProgramResponse(p.Id, p.Name, p.AthleteId, p.ActiveVersionId))
            .ToListAsync(ct);
        return Ok(programs);
    }

    [HttpGet("programs/{programId:guid}/versions")]
    public async Task<IActionResult> Versions(Guid programId, CancellationToken ct)
    {
        var athleteId = await db.Programs.AsNoTracking().Where(p => p.Id == programId).Select(p => (Guid?)p.AthleteId).FirstOrDefaultAsync(ct);
        if (athleteId is null || !User.CanView(athleteId.Value)) return NotFound();

        var versions = await db.ProgramVersions.AsNoTracking()
            .Where(v => v.ProgramId == programId)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new VersionSummaryResponse(v.Id, v.VersionNumber, v.SheetName, v.ImportStatus, v.ImportedAt, v.ActivatedAt))
            .ToListAsync(ct);
        return Ok(versions);
    }

    [HttpGet("program-versions/{versionId:guid}")]
    public async Task<IActionResult> Version(Guid versionId, CancellationToken ct)
    {
        var athleteId = await ProgramAccess.AthleteOfVersionAsync(db, versionId, ct);
        if (athleteId is null || !User.CanView(athleteId.Value)) return NotFound();

        var version = await db.ProgramVersions.AsNoTracking()
            .Where(v => v.Id == versionId)
            .Select(v => new VersionDetailResponse(
                v.Id, v.VersionNumber, v.SheetName, v.ImportStatus, v.ImportedAt, v.ActivatedAt,
                v.Weeks.OrderBy(w => w.SortOrder).Select(w => new WeekResponse(
                    w.Id, w.WeekNumber,
                    w.Days.OrderBy(d => d.SortOrder).Select(d => new DaySummaryResponse(d.Id, d.DayNumber, d.Name, d.ScheduledDate)).ToList())).ToList()))
            .SingleAsync(ct);
        return Ok(version);
    }

    [HttpGet("training-days/{trainingDayId:guid}")]
    public async Task<IActionResult> Day(Guid trainingDayId, CancellationToken ct)
    {
        var context = await ProgramAccess.DayContextAsync(db, trainingDayId, ct);
        if (context is null || !User.CanView(context.AthleteId)) return NotFound();

        var day = await db.TrainingDays.AsNoTracking()
            .Where(d => d.Id == trainingDayId)
            .Select(d => new DayDetailResponse(
                d.Id, d.DayNumber, d.Name, d.ScheduledDate, d.Notes,
                d.Exercises.OrderBy(e => e.SortOrder).Select(e => new ExerciseResponse(
                    e.Id, e.ExerciseName, e.Variation, e.Notes, e.SortOrder, e.Tempo, e.Rest,
                    e.Sets.OrderBy(s => s.SetNumber).Select(s => new PrescribedSetResponse(
                        s.SetNumber, s.TargetRepsMin, s.TargetRepsMax, s.TargetWeightKg, s.TargetEffort, s.EffortScale, s.RawIntensity)).ToList())).ToList()))
            .SingleAsync(ct);
        return Ok(day);
    }
}

public sealed record ProgramResponse(Guid Id, string Name, Guid AthleteId, Guid? ActiveVersionId);

public sealed record VersionSummaryResponse(
    Guid Id, int VersionNumber, string SheetName, ImportStatus Status, DateTimeOffset ImportedAt, DateTimeOffset? ActivatedAt);

public sealed record VersionDetailResponse(
    Guid Id, int VersionNumber, string SheetName, ImportStatus Status, DateTimeOffset ImportedAt, DateTimeOffset? ActivatedAt,
    IList<WeekResponse> Weeks);

public sealed record WeekResponse(Guid Id, int WeekNumber, IList<DaySummaryResponse> Days);

public sealed record DaySummaryResponse(Guid Id, int DayNumber, string Name, DateOnly? ScheduledDate);

public sealed record DayDetailResponse(
    Guid Id, int DayNumber, string Name, DateOnly? ScheduledDate, string? Notes, IList<ExerciseResponse> Exercises);

public sealed record ExerciseResponse(
    Guid Id, string Name, string? Variation, string? Notes, int SortOrder, string? Tempo, string? Rest,
    IList<PrescribedSetResponse> Sets);

public sealed record PrescribedSetResponse(
    int SetNumber, int? TargetRepsMin, int? TargetRepsMax, decimal? TargetWeightKg, decimal? TargetEffort,
    string? EffortScale, string? RawIntensity);
