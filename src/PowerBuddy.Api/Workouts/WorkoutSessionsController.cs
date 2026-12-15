using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Persistence;
using PowerBuddy.Api.Programs;

namespace PowerBuddy.Api.Workouts;

// The athlete records their own attempts. Coaches can only read them, through the review endpoint.
[ApiController]
[Route("api")]
public sealed class WorkoutSessionsController(AppDbContext db, TimeProvider clock) : ControllerBase
{
    [HttpPost("workout-sessions")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> Create(CreateSessionRequest request, CancellationToken ct)
    {
        var me = User.Id();
        var now = clock.GetUtcNow();

        // The app may create the id offline. Repeating the request returns the same session, not a second one.
        if (request.Id is { } id)
        {
            var existing = await db.WorkoutSessions.AsNoTracking().AnyAsync(s => s.Id == id, ct);
            if (existing)
            {
                var owned = await db.WorkoutSessions.AnyAsync(s => s.Id == id && s.AthleteId == me, ct);
                return owned ? Ok(await Detail(id, ct)) : NotFound();
            }
        }

        var context = await ProgramAccess.DayContextAsync(db, request.TrainingDayId, ct);
        if (context is null || context.AthleteId != me) return NotFound();

        var session = new WorkoutSession
        {
            Id = request.Id ?? Guid.NewGuid(), AthleteId = me, TrainingDayId = request.TrainingDayId,
            ProgramVersionId = context.VersionId, SessionDate = request.SessionDate,
            Status = SessionStatus.NotStarted, CreatedAt = now, UpdatedAt = now,
        };
        // Snapshot the exercise list now, so the session keeps its own names even if the program changes later.
        var prescribed = await db.PrescribedExercises.AsNoTracking()
            .Where(e => e.TrainingDayId == request.TrainingDayId)
            .OrderBy(e => e.SortOrder)
            .ToListAsync(ct);
        db.WorkoutSessions.Add(session);
        db.PerformedExercises.AddRange(prescribed.Select(e => new PerformedExercise
        {
            Id = Guid.NewGuid(), WorkoutSessionId = session.Id, PrescribedExerciseId = e.Id,
            ExerciseNameSnapshot = e.ExerciseName, SortOrder = e.SortOrder, Status = PerformedExerciseStatus.Pending,
        }));
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = session.Id }, await Detail(session.Id, ct));
    }

    [HttpGet("workout-sessions")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var me = User.Id();
        var sessions = await db.WorkoutSessions.AsNoTracking()
            .Where(s => s.AthleteId == me)
            .OrderByDescending(s => s.SessionDate)
            .Take(200)
            .Select(SummaryExpr)
            .ToListAsync(ct);
        return Ok(sessions);
    }

    [HttpGet("workout-sessions/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var athleteId = await db.WorkoutSessions.AsNoTracking().Where(s => s.Id == id).Select(s => (Guid?)s.AthleteId).FirstOrDefaultAsync(ct);
        if (athleteId is null || !User.CanView(athleteId.Value)) return NotFound();
        return Ok(await Detail(id, ct));
    }

    [HttpPut("workout-sessions/{id:guid}")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> Update(Guid id, UpdateSessionRequest request, CancellationToken ct)
    {
        var session = await Owned(id, ct);
        if (session is null) return NotFound();

        session.StartedAt = request.StartedAt;
        session.SessionNotes = request.SessionNotes;
        session.UpdatedAt = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Ok(await Detail(id, ct));
    }

    [HttpPost("workout-sessions/{id:guid}/complete")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> Complete(Guid id, CancellationToken ct)
    {
        var session = await Owned(id, ct);
        if (session is null) return NotFound();

        var now = clock.GetUtcNow();
        session.Status = SessionStatus.Completed;
        session.CompletedAt ??= now;
        session.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        return Ok(await Detail(id, ct));
    }

    [HttpPost("performed-sets")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> UpsertSet(CreatePerformedSetRequest request, CancellationToken ct)
    {
        var me = User.Id();
        var now = clock.GetUtcNow();

        // Offline retries reuse the client id, so a repeated upload updates the same row instead of adding one.
        // shortcut: two identical uploads racing each other can hit the unique index and return 500; a retry then succeeds, upgrade to a DB-level upsert if this shows up.
        var existing = await db.PerformedSets.SingleOrDefaultAsync(s => s.AthleteId == me && s.ClientRecordId == request.ClientRecordId, ct);
        if (existing is not null)
        {
            Apply(existing, request, now);
            await db.SaveChangesAsync(ct);
            return Ok(ToSet(existing));
        }

        var exercise = await (from e in db.PerformedExercises
                              join s in db.WorkoutSessions on e.WorkoutSessionId equals s.Id
                              where e.Id == request.PerformedExerciseId && s.AthleteId == me
                              select e).SingleOrDefaultAsync(ct);
        if (exercise is null) return NotFound();

        if (await db.PerformedSets.AnyAsync(s => s.PerformedExerciseId == exercise.Id && s.SetNumber == request.SetNumber, ct))
            return Problem($"Set {request.SetNumber} is already recorded for this exercise.", statusCode: StatusCodes.Status409Conflict);

        var set = new PerformedSet
        {
            Id = Guid.NewGuid(), PerformedExerciseId = exercise.Id, AthleteId = me,
            ClientRecordId = request.ClientRecordId, SetNumber = request.SetNumber, RecordedAt = now, UpdatedAt = now,
        };
        Apply(set, request, now);
        db.PerformedSets.Add(set);
        await db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(GetSet), new { id = set.Id }, ToSet(set));
    }

    [HttpPut("performed-sets/{id:guid}")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> UpdateSet(Guid id, UpdatePerformedSetRequest request, CancellationToken ct)
    {
        var me = User.Id();
        var set = await db.PerformedSets.SingleOrDefaultAsync(s => s.Id == id && s.AthleteId == me, ct);
        if (set is null) return NotFound();

        Apply(set, request, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return Ok(ToSet(set));
    }

    [HttpGet("performed-sets/{id:guid}")]
    [Authorize(Policy = Roles.Athlete)]
    public async Task<IActionResult> GetSet(Guid id, CancellationToken ct)
    {
        var me = User.Id();
        var set = await db.PerformedSets.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && s.AthleteId == me, ct);
        return set is null ? NotFound() : Ok(ToSet(set));
    }

    // Coach review: every athlete's sessions, read-only. Newest first.
    [HttpGet("coach/workout-sessions")]
    [Authorize(Policy = Roles.Coach)]
    public async Task<IActionResult> CoachReview(CancellationToken ct)
    {
        var sessions = await db.WorkoutSessions.AsNoTracking()
            .OrderByDescending(s => s.SessionDate)
            .Take(200)
            .Select(SummaryExpr)
            .ToListAsync(ct);
        return Ok(sessions);
    }

    private Task<WorkoutSession?> Owned(Guid id, CancellationToken ct)
    {
        var me = User.Id();
        return db.WorkoutSessions.SingleOrDefaultAsync(s => s.Id == id && s.AthleteId == me, ct);
    }

    private static void Apply(PerformedSet set, PerformedSetValues v, DateTimeOffset now)
    {
        set.ActualReps = v.ActualReps;
        set.ActualWeightKg = v.ActualWeightKg;
        set.ActualEffort = v.ActualEffort;
        set.EffortScale = v.EffortScale;
        set.Completed = v.Completed;
        set.Notes = v.Notes;
        set.RecordedAt = v.RecordedAt ?? set.RecordedAt;
        set.UpdatedAt = now;
    }

    private async Task<SessionDetailResponse> Detail(Guid id, CancellationToken ct)
    {
        var header = await db.WorkoutSessions.AsNoTracking().Where(s => s.Id == id).Select(SummaryExpr).SingleAsync(ct);
        var exercises = await db.PerformedExercises.AsNoTracking()
            .Where(e => e.WorkoutSessionId == id)
            .OrderBy(e => e.SortOrder)
            .Select(e => new PerformedExerciseResponse(
                e.Id, e.PrescribedExerciseId, e.ExerciseNameSnapshot, e.SortOrder, e.Status, e.Notes, e.VideoUrl,
                e.Sets.OrderBy(s => s.SetNumber).Select(s => new PerformedSetResponse(
                    s.Id, s.ClientRecordId, s.SetNumber, s.ActualReps, s.ActualWeightKg, s.ActualEffort, s.EffortScale,
                    s.Completed, s.Notes, s.RecordedAt, s.UpdatedAt)).ToList()))
            .ToListAsync(ct);
        return new SessionDetailResponse(header, exercises);
    }

    private static PerformedSetResponse ToSet(PerformedSet s) => new(
        s.Id, s.ClientRecordId, s.SetNumber, s.ActualReps, s.ActualWeightKg, s.ActualEffort, s.EffortScale,
        s.Completed, s.Notes, s.RecordedAt, s.UpdatedAt);

    // Translated to SQL, so only the columns listed here are read.
    private static readonly System.Linq.Expressions.Expression<Func<WorkoutSession, SessionSummaryResponse>> SummaryExpr =
        s => new SessionSummaryResponse(
            s.Id, s.AthleteId, s.TrainingDayId, s.ProgramVersionId, s.SessionDate, s.Status,
            s.StartedAt, s.CompletedAt, s.SessionNotes);
}

public interface PerformedSetValues
{
    int? ActualReps { get; }
    decimal? ActualWeightKg { get; }
    decimal? ActualEffort { get; }
    string? EffortScale { get; }
    bool Completed { get; }
    string? Notes { get; }
    DateTimeOffset? RecordedAt { get; }
}

public sealed record CreateSessionRequest(
    Guid TrainingDayId, DateOnly SessionDate, Guid? Id);

public sealed record UpdateSessionRequest(
    DateTimeOffset? StartedAt, [StringLength(4000)] string? SessionNotes);

public sealed record CreatePerformedSetRequest(
    Guid ClientRecordId, Guid PerformedExerciseId, [Range(1, 50)] int SetNumber,
    [Range(0, 1000)] int? ActualReps, [Range(0, 99999.99)] decimal? ActualWeightKg,
    [Range(0, 99.99)] decimal? ActualEffort, [StringLength(20)] string? EffortScale,
    bool Completed, [StringLength(2000)] string? Notes, DateTimeOffset? RecordedAt) : PerformedSetValues;

// Identity fields (client id, exercise, set number) are fixed at creation; only the performed values change.
public sealed record UpdatePerformedSetRequest(
    [Range(0, 1000)] int? ActualReps, [Range(0, 99999.99)] decimal? ActualWeightKg,
    [Range(0, 99.99)] decimal? ActualEffort, [StringLength(20)] string? EffortScale,
    bool Completed, [StringLength(2000)] string? Notes, DateTimeOffset? RecordedAt) : PerformedSetValues;

public sealed record SessionSummaryResponse(
    Guid Id, Guid AthleteId, Guid TrainingDayId, Guid ProgramVersionId, DateOnly SessionDate, SessionStatus Status,
    DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, string? SessionNotes);

public sealed record SessionDetailResponse(SessionSummaryResponse Session, IList<PerformedExerciseResponse> Exercises);

public sealed record PerformedExerciseResponse(
    Guid Id, Guid? PrescribedExerciseId, string ExerciseName, int SortOrder, PerformedExerciseStatus Status,
    string? Notes, string? VideoUrl, IList<PerformedSetResponse> Sets);

public sealed record PerformedSetResponse(
    Guid Id, Guid ClientRecordId, int SetNumber, int? ActualReps, decimal? ActualWeightKg, decimal? ActualEffort,
    string? EffortScale, bool Completed, string? Notes, DateTimeOffset RecordedAt, DateTimeOffset UpdatedAt);
