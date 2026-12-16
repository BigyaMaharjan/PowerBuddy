using Microsoft.Extensions.Logging.Abstractions;
using PowerBuddy.Api.Analytics;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using Xunit;

namespace PowerBuddy.Api.Tests;

// Pure logic over a stub repository, so these run without PostgreSQL.
public class AnalyticsServiceTests
{
    private sealed class StubRepository(List<MeasuredSet> sets) : IAnalyticsRepository
    {
        public Task<List<MeasuredSet>> ListMeasuredSetsAsync(Guid athleteId, CancellationToken ct) => Task.FromResult(sets);
    }

    private static readonly Guid Athlete = Guid.NewGuid();
    private static readonly Caller AthleteCaller = new(Athlete, false);

    private static MeasuredSet Set(string exercise, DateOnly date, int reps, decimal kg, int setNumber = 1) =>
        new(Guid.NewGuid(), date, exercise, setNumber, reps, kg, null, null);

    private static AnalyticsService Service(params MeasuredSet[] sets) =>
        new(new StubRepository(sets.ToList()), NullLogger<AnalyticsService>.Instance);

    [Fact]
    public async Task Weekly_volume_sums_weight_times_reps_per_monday_week()
    {
        var service = Service(
            Set("Squat", new DateOnly(2026, 12, 14), 5, 100m),   // week of 14 Dec: 500
            Set("Squat", new DateOnly(2026, 12, 20), 5, 110m),   // same week (Sunday): 550
            Set("Bench", new DateOnly(2026, 12, 21), 3, 80m));   // next week: 240

        var weeks = await service.WeeklyVolumeAsync(AthleteCaller, null, default);

        Assert.Collection(weeks,
            w => { Assert.Equal(new DateOnly(2026, 12, 14), w.WeekStart); Assert.Equal(2, w.Sets); Assert.Equal(1050m, w.VolumeKg); },
            w => { Assert.Equal(new DateOnly(2026, 12, 21), w.WeekStart); Assert.Equal(1, w.Sets); Assert.Equal(240m, w.VolumeKg); });
    }

    [Fact]
    public async Task Personal_record_is_heaviest_then_most_reps_then_earliest()
    {
        var service = Service(
            Set("Squat", new DateOnly(2026, 12, 1), 5, 140m),
            Set("squat", new DateOnly(2026, 12, 8), 3, 140m),   // same weight, fewer reps: loses
            Set("Squat", new DateOnly(2026, 12, 15), 1, 150m)); // heaviest: wins

        var records = await service.PersonalRecordsAsync(AthleteCaller, null, default);

        var pr = Assert.Single(records);
        Assert.Equal(150m, pr.WeightKg);
        Assert.Equal(new DateOnly(2026, 12, 15), pr.SessionDate);
    }

    [Fact]
    public async Task Exercise_history_matches_name_case_insensitively_in_date_order()
    {
        var service = Service(
            Set("Deadlift", new DateOnly(2026, 12, 9), 5, 180m),
            Set("Squat", new DateOnly(2026, 12, 8), 5, 120m),
            Set("DEADLIFT", new DateOnly(2026, 12, 2), 5, 170m));

        var history = await service.ExerciseHistoryAsync(AthleteCaller, " deadlift ", null, default);

        Assert.Equal(new[] { 170m, 180m }, history.Select(s => s.WeightKg));
    }

    [Fact]
    public async Task An_athlete_cannot_read_another_athletes_numbers()
    {
        var service = Service();
        var other = new Caller(Guid.NewGuid(), false);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.WeeklyVolumeAsync(other, Athlete, default));

        Assert.Equal(404, ex.StatusCode);
    }
}
