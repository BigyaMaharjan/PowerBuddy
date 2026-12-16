using Microsoft.EntityFrameworkCore;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Analytics;

public sealed class AnalyticsRepository(AppDbContext db) : IAnalyticsRepository
{
    public Task<List<MeasuredSet>> ListMeasuredSetsAsync(Guid athleteId, CancellationToken ct) =>
        db.PerformedSets.AsNoTracking()
            .Where(s => s.AthleteId == athleteId && s.Completed && s.ActualWeightKg != null && s.ActualReps != null)
            .Join(db.PerformedExercises, s => s.PerformedExerciseId, e => e.Id, (s, e) => new { s, e })
            .Join(db.WorkoutSessions, x => x.e.WorkoutSessionId, w => w.Id,
                (x, w) => new MeasuredSet(
                    w.Id, w.SessionDate, x.e.ExerciseNameSnapshot, x.s.SetNumber, x.s.ActualReps!.Value,
                    x.s.ActualWeightKg!.Value, x.s.ActualEffort, x.s.EffortScale))
            .ToListAsync(ct);
}
