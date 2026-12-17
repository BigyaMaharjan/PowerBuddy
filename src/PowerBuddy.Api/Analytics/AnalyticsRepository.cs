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

    // Two reads: the performed rows (joined up to block and week), then the prescribed sets for those exercises.
    public async Task<TrendSource> LoadTrendSourceAsync(Guid athleteId, CancellationToken ct)
    {
        var performed = await (
            from e in db.PerformedExercises.AsNoTracking()
            join s in db.WorkoutSessions.AsNoTracking() on e.WorkoutSessionId equals s.Id
            join pe in db.PrescribedExercises.AsNoTracking() on e.PrescribedExerciseId equals pe.Id
            join d in db.TrainingDays.AsNoTracking() on pe.TrainingDayId equals d.Id
            join w in db.TrainingWeeks.AsNoTracking() on d.TrainingWeekId equals w.Id
            join v in db.ProgramVersions.AsNoTracking() on w.ProgramVersionId equals v.Id
            where s.AthleteId == athleteId && e.PrescribedExerciseId != null
            join ps0 in db.PerformedSets.AsNoTracking() on e.Id equals ps0.PerformedExerciseId into logged
            from ps in logged.DefaultIfEmpty()
            select new TrendPerformed(
                s.Id, s.SessionDate, v.SheetName, w.WeekNumber, pe.Id, pe.ExerciseName,
                ps == null ? (int?)null : ps.SetNumber,
                ps == null ? null : ps.ActualReps,
                ps == null ? null : ps.ActualWeightKg,
                ps != null && ps.Completed)).ToListAsync(ct);

        var exerciseIds = performed.Select(p => p.PrescribedExerciseId).Distinct().ToList();
        var prescribed = exerciseIds.Count == 0
            ? new List<TrendPrescribed>()
            : await db.PrescribedSets.AsNoTracking()
                .Where(ps => exerciseIds.Contains(ps.PrescribedExerciseId))
                .Select(ps => new TrendPrescribed(ps.PrescribedExerciseId, ps.TargetWeightKg))
                .ToListAsync(ct);

        return new TrendSource(performed, prescribed);
    }
}
