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

    private async Task<List<MeasuredSet>> LoadAsync(Caller caller, Guid? athleteId, CancellationToken ct)
    {
        var target = athleteId ?? caller.Id;
        // Same answer for "not yours" and "does not exist", as in the workout endpoints.
        if (!caller.CanView(target)) throw AppException.NotFound();
        return await analytics.ListMeasuredSetsAsync(target, ct);
    }

    // Weeks start on Monday.
    internal static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}
