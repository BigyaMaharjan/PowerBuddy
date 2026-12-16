using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Analytics;

public sealed class AnalyticsRepository(AppDbContext db) : IAnalyticsRepository
{
    public Task<List<MeasuredSet>> ListMeasuredSetsAsync(Guid athleteId, CancellationToken ct) =>
        db.PerformedSets.AsNoTracking()
            .Where(s => s.AthleteId == athleteId && s.Completed && s.ActualWeightKg != null && s.ActualReps != null)
            .Join(db.PerformedExercises, s => s.PerformedExerciseId, e => e.Id, (s, e) => new { s, e })
            .Join(db.WorkoutSessions, x => x.e.WorkoutSessionId, w => w.Id, (x, w) => new { x.s, x.e, w })
            .Join(db.ProgramVersions, x => x.w.ProgramVersionId, v => v.Id, (x, v) => new { x.s, x.e, x.w, v })
            .Join(db.Programs, x => x.v.ProgramId, p => p.Id,
                (x, p) => new MeasuredSet(
                    x.w.Id, x.w.SessionDate, x.e.ExerciseNameSnapshot, x.s.SetNumber, x.s.ActualReps!.Value,
                    x.s.ActualWeightKg!.Value, x.s.ActualEffort, x.s.EffortScale, p.Name))
            .ToListAsync(ct);

    public async Task<SessionData?> LoadSessionAsync(Guid sessionId, CancellationToken ct)
    {
        var session = await db.WorkoutSessions.AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => new { s.AthleteId, s.TrainingDayId })
            .FirstOrDefaultAsync(ct);
        if (session is null) return null;

        var performed = await (
            from s in db.PerformedSets.AsNoTracking()
            join e in db.PerformedExercises.AsNoTracking() on s.PerformedExerciseId equals e.Id
            where e.WorkoutSessionId == sessionId
            select new PerformedRow(e.PrescribedExerciseId, e.ExerciseNameSnapshot, s.SetNumber, s.ActualReps,
                s.ActualWeightKg, s.ActualEffort, s.EffortScale, s.Completed)).ToListAsync(ct);

        // The prescription comes from the training day the session started from, so later imports cannot change it.
        var prescribed = await (
            from pe in db.PrescribedExercises.AsNoTracking()
            join ps in db.PrescribedSets.AsNoTracking() on pe.Id equals ps.PrescribedExerciseId
            where pe.TrainingDayId == session.TrainingDayId
            orderby pe.SortOrder, ps.SetNumber
            select new PrescribedRow(pe.Id, pe.ExerciseName, ps.SetNumber, ps.TargetRepsMin, ps.TargetRepsMax,
                ps.TargetWeightKg, ps.TargetEffort, ps.EffortScale)).ToListAsync(ct);

        return new SessionData(session.AthleteId, performed, prescribed);
    }
}
