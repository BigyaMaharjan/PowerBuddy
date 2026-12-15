using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Workouts;

public sealed class WorkoutRepository(AppDbContext db) : IWorkoutRepository
{
    public Task<Guid?> FindSessionAthleteIdAsync(Guid sessionId, CancellationToken ct) =>
        db.WorkoutSessions.AsNoTracking().Where(s => s.Id == sessionId).Select(s => (Guid?)s.AthleteId).FirstOrDefaultAsync(ct);

    public Task<WorkoutSession?> FindOwnedSessionAsync(Guid sessionId, Guid athleteId, CancellationToken ct) =>
        db.WorkoutSessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.AthleteId == athleteId, ct);

    public async Task<SessionDetailResponse?> GetSessionDetailAsync(Guid sessionId, CancellationToken ct)
    {
        var header = await db.WorkoutSessions.AsNoTracking().Where(s => s.Id == sessionId).Select(SummaryExpr).FirstOrDefaultAsync(ct);
        if (header is null) return null;

        var exercises = await db.PerformedExercises.AsNoTracking()
            .Where(e => e.WorkoutSessionId == sessionId)
            .OrderBy(e => e.SortOrder)
            .Select(e => new PerformedExerciseResponse(
                e.Id, e.PrescribedExerciseId, e.ExerciseNameSnapshot, e.SortOrder, e.Status, e.Notes, e.VideoUrl,
                e.Sets.OrderBy(s => s.SetNumber).Select(s => new PerformedSetResponse(
                    s.Id, s.ClientRecordId, s.SetNumber, s.ActualReps, s.ActualWeightKg, s.ActualEffort, s.EffortScale,
                    s.Completed, s.Notes, s.RecordedAt, s.UpdatedAt)).ToList()))
            .ToListAsync(ct);
        return new SessionDetailResponse(header, exercises);
    }

    public async Task<IList<SessionSummaryResponse>> ListSessionsAsync(Guid? athleteId, CancellationToken ct)
    {
        var query = db.WorkoutSessions.AsNoTracking();
        if (athleteId is { } me) query = query.Where(s => s.AthleteId == me);
        return await query.OrderByDescending(s => s.SessionDate).Take(200).Select(SummaryExpr).ToListAsync(ct);
    }

    public async Task<IList<PrescribedExercise>> ListPrescribedExercisesAsync(Guid trainingDayId, CancellationToken ct) =>
        await db.PrescribedExercises.AsNoTracking()
            .Where(e => e.TrainingDayId == trainingDayId)
            .OrderBy(e => e.SortOrder)
            .ToListAsync(ct);

    public void AddSession(WorkoutSession session, IEnumerable<PerformedExercise> exercises)
    {
        db.WorkoutSessions.Add(session);
        db.PerformedExercises.AddRange(exercises);
    }

    public Task<PerformedSet?> FindSetByClientIdAsync(Guid athleteId, Guid clientRecordId, CancellationToken ct) =>
        db.PerformedSets.SingleOrDefaultAsync(s => s.AthleteId == athleteId && s.ClientRecordId == clientRecordId, ct);

    public Task<PerformedExercise?> FindOwnedExerciseAsync(Guid performedExerciseId, Guid athleteId, CancellationToken ct) =>
        (from e in db.PerformedExercises
         join s in db.WorkoutSessions on e.WorkoutSessionId equals s.Id
         where e.Id == performedExerciseId && s.AthleteId == athleteId
         select e).SingleOrDefaultAsync(ct);

    public Task<bool> SetNumberRecordedAsync(Guid performedExerciseId, int setNumber, CancellationToken ct) =>
        db.PerformedSets.AnyAsync(s => s.PerformedExerciseId == performedExerciseId && s.SetNumber == setNumber, ct);

    public void AddSet(PerformedSet set) => db.PerformedSets.Add(set);

    public Task<PerformedSet?> FindOwnedSetAsync(Guid setId, Guid athleteId, CancellationToken ct) =>
        db.PerformedSets.SingleOrDefaultAsync(s => s.Id == setId && s.AthleteId == athleteId, ct);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    // Translated to SQL, so only the columns listed here are read.
    private static readonly Expression<Func<WorkoutSession, SessionSummaryResponse>> SummaryExpr =
        s => new SessionSummaryResponse(
            s.Id, s.AthleteId, s.TrainingDayId, s.ProgramVersionId, s.SessionDate, s.Status,
            s.StartedAt, s.CompletedAt, s.SessionNotes);
}
