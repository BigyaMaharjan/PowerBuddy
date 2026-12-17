using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;

namespace PowerBuddy.Api.Analytics;

public sealed class AnalyticsService(IAnalyticsRepository analytics, ILogger<AnalyticsService> log) : IAnalyticsService
{
    private const string ServiceName = nameof(AnalyticsService);

    public Task<IList<WeeklyVolume>> WeeklyVolumeAsync(Caller caller, Guid? athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<WeeklyVolume>>(log, ServiceName, async () =>
        {
            var sets = await LoadAsync(caller, athleteId, ct);
            return sets
                .GroupBy(s => WeekStart(s.SessionDate))
                .OrderBy(g => g.Key)
                .Select(g => new WeeklyVolume(g.Key, g.Count(), g.Sum(s => s.WeightKg * s.Reps)))
                .ToList();
        });

    public Task<IList<BlockVolume>> BlockVolumeAsync(Caller caller, Guid? athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<BlockVolume>>(log, ServiceName, async () =>
        {
            var sets = await LoadAsync(caller, athleteId, ct);
            return sets
                .GroupBy(s => s.ProgramName)
                .OrderBy(g => g.Key)
                .Select(g => new BlockVolume(g.Key, g.Count(), g.Sum(s => s.WeightKg * s.Reps)))
                .ToList();
        });

    public Task<IList<MeasuredSet>> ExerciseHistoryAsync(Caller caller, string exercise, Guid? athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<MeasuredSet>>(log, ServiceName, async () =>
        {
            var sets = await LoadAsync(caller, athleteId, ct);
            return sets
                .Where(s => string.Equals(s.ExerciseName, exercise.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.SessionDate).ThenBy(s => s.SetNumber)
                .ToList();
        });

    // The record is the heaviest measured set per exercise. Ties go to more reps, then to the earlier session.
    public Task<IList<PersonalRecord>> PersonalRecordsAsync(Caller caller, Guid? athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<PersonalRecord>>(log, ServiceName, async () =>
        {
            var sets = await LoadAsync(caller, athleteId, ct);
            return sets
                .GroupBy(s => s.ExerciseName.Trim().ToUpperInvariant())
                .Select(g => g.OrderByDescending(s => s.WeightKg).ThenByDescending(s => s.Reps).ThenBy(s => s.SessionDate).First())
                .Select(s => new PersonalRecord(s.ExerciseName, s.WeightKg, s.Reps, s.SessionDate, s.SessionId))
                .OrderBy(r => r.ExerciseName)
                .ToList();
        });

    public Task<IList<OneRepMaxEstimate>> OneRepMaxEstimatesAsync(Caller caller, string exercise, Guid? athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<OneRepMaxEstimate>>(log, ServiceName, async () =>
        {
            var sets = await LoadAsync(caller, athleteId, ct);
            return sets
                .Where(s => string.Equals(s.ExerciseName, exercise.Trim(), StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.SessionDate).ThenBy(s => s.SetNumber)
                .Select(s => new OneRepMaxEstimate(
                    s.SessionId, s.SessionDate, s.ExerciseName, s.SetNumber, s.WeightKg, s.Reps, s.Effort, s.EffortScale,
                    EstimateOneRepMax(s.WeightKg, s.Reps, s.Effort, s.EffortScale)))
                .ToList();
        });

    // Prescribed sets first, in the program's order, each with what was logged for it. Logged sets with no prescription follow.
    public Task<IList<SetComparison>> SessionComparisonAsync(Caller caller, Guid sessionId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<SetComparison>>(log, ServiceName, async () =>
        {
            var data = await analytics.LoadSessionAsync(sessionId, ct) ?? throw AppException.NotFound();
            if (!caller.CanView(data.AthleteId)) throw AppException.NotFound();

            var logged = data.Performed.Where(p => p.PrescribedExerciseId is not null)
                .GroupBy(p => (p.PrescribedExerciseId!.Value, p.SetNumber))
                .ToDictionary(g => g.Key, g => g.First());
            var prescribedKeys = data.Prescribed.Select(p => (p.PrescribedExerciseId, p.SetNumber)).ToHashSet();

            var rows = data.Prescribed.Select(p =>
            {
                var result = logged.TryGetValue((p.PrescribedExerciseId, p.SetNumber), out var a)
                    ? new SetResult(a.Reps, a.WeightKg, a.Effort, a.EffortScale, a.Completed)
                    : null;
                var target = new SetTarget(p.RepsMin, p.RepsMax, p.WeightKg, p.Effort, p.EffortScale);
                return new SetComparison(p.ExerciseName, p.SetNumber, target, result);
            }).ToList();

            rows.AddRange(data.Performed
                .Where(p => p.PrescribedExerciseId is not { } id || !prescribedKeys.Contains((id, p.SetNumber)))
                .Select(p => new SetComparison(p.ExerciseName, p.SetNumber, null,
                    new SetResult(p.Reps, p.WeightKg, p.Effort, p.EffortScale, p.Completed))));
            return rows;
        });

    // The coach's E1RM column (Bigya-SBD.xlsx): weight / (1.0278 - 0.0278 x n), rounded up to 2.5 kg.
    // n is the reps performed plus the reps in reserve, where reps in reserve = 10 - RPE.
    // Decided: reps, not the Sets column the coach's sheet adds (confirmed by the project owner, Dec 2026).
    // Only RPE-scaled sets are estimated, so no value is inferred for other scales.
    public static decimal? EstimateOneRepMax(decimal weightKg, int reps, decimal? effort, string? scale)
    {
        if (scale != "RPE" || effort is null || effort < 1 || effort > 10) return null;
        var n = reps + (10 - effort.Value);
        var denominator = 1.0278m - 0.0278m * n;
        if (denominator <= 0) return null;
        return Math.Ceiling(weightKg / denominator / 2.5m) * 2.5m;
    }

    // Block (training sheet) -> week -> exercise, then by session date. Only completed sets count as performed.
    public Task<IList<ExerciseTrend>> ExerciseTrendsAsync(Caller caller, Guid? athleteId, CancellationToken ct) =>
        ServiceCall.RunAsync<IList<ExerciseTrend>>(log, ServiceName, async () =>
        {
            var target = athleteId ?? caller.Id;
            if (!caller.CanView(target)) throw AppException.NotFound();
            var source = await analytics.LoadTrendSourceAsync(target, ct);

            var prescribedByExercise = source.Prescribed
                .GroupBy(p => p.PrescribedExerciseId)
                .ToDictionary(g => g.Key, g => g.ToList());

            return source.Performed
                .GroupBy(p => (p.SessionId, p.PrescribedExerciseId))
                .Select(g =>
                {
                    var first = g.First();
                    var prescribed = prescribedByExercise.GetValueOrDefault(first.PrescribedExerciseId) ?? [];
                    var completed = g.Where(p => p.SetNumber is not null && p.Completed).ToList();
                    var measured = completed.Where(p => p.WeightKg is not null && p.Reps is not null).ToList();
                    return new ExerciseTrend(
                        first.Block, first.WeekNumber, first.ExerciseName, first.SessionId, first.SessionDate,
                        prescribed.Count, prescribed.Max(p => p.TargetWeightKg),
                        completed.Count, measured.Max(p => p.WeightKg),
                        measured.Sum(p => p.WeightKg!.Value * p.Reps!.Value));
                })
                .OrderBy(t => t.Block, StringComparer.Ordinal)
                .ThenBy(t => t.WeekNumber)
                .ThenBy(t => t.ExerciseName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(t => t.SessionDate)
                .ToList();
        });

    private async Task<List<MeasuredSet>> LoadAsync(Caller caller, Guid? athleteId, CancellationToken ct)
    {
        var target = athleteId ?? caller.Id;
        // Same answer for "not yours" and "does not exist", as in the workout endpoints.
        if (!caller.CanView(target)) throw AppException.NotFound();
        return await analytics.ListMeasuredSetsAsync(target, ct);
    }

    // Weeks start on Monday.
    private static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
