using Microsoft.Extensions.Logging.Abstractions;
using PowerBuddy.Api.Analytics;
using PowerBuddy.Api.Auth;
using PowerBuddy.Api.Common;
using Xunit;

namespace PowerBuddy.Api.Tests;

// Pure logic over a stub repository, so these run without PostgreSQL.
public class AnalyticsServiceTests
{
    private sealed class StubRepository(List<MeasuredSet> sets, SessionData? session = null) : IAnalyticsRepository
    {
        public Task<List<MeasuredSet>> ListMeasuredSetsAsync(Guid athleteId, CancellationToken ct) => Task.FromResult(sets);
        public Task<SessionData?> LoadSessionAsync(Guid sessionId, CancellationToken ct) => Task.FromResult(session);
    }

    private static readonly Guid Athlete = Guid.NewGuid();
    private static readonly Caller AthleteCaller = new(Athlete, false);

    private static MeasuredSet Set(string exercise, DateOnly date, int reps, decimal kg, int setNumber = 1, string program = "BUILD") =>
        new(Guid.NewGuid(), date, exercise, setNumber, reps, kg, null, null, program);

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
    public async Task Block_volume_groups_by_training_sheet()
    {
        var service = Service(
            Set("Squat", new DateOnly(2026, 12, 1), 5, 100m, program: "RESET"),
            Set("Squat", new DateOnly(2026, 12, 2), 5, 100m, program: "BUILD"),
            Set("Bench", new DateOnly(2026, 12, 3), 10, 50m, program: "RESET"));

        var blocks = await service.BlockVolumeAsync(AthleteCaller, null, default);

        Assert.Collection(blocks,
            b => { Assert.Equal("BUILD", b.ProgramName); Assert.Equal(500m, b.VolumeKg); },
            b => { Assert.Equal("RESET", b.ProgramName); Assert.Equal(2, b.Sets); Assert.Equal(1000m, b.VolumeKg); });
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
    public void Estimate_follows_the_coach_sheet_formula_and_only_for_rpe()
    {
        // n = 5 reps + (10 - RPE 8) = 7. 100 / (1.0278 - 0.0278 x 7) = 120.02, rounded up to 2.5 kg.
        Assert.Equal(122.5m, AnalyticsService.EstimateOneRepMax(100m, 5, 8m, "RPE"));
        Assert.Null(AnalyticsService.EstimateOneRepMax(100m, 5, 8m, "RIR"));
        Assert.Null(AnalyticsService.EstimateOneRepMax(100m, 5, null, "RPE"));
    }

    [Fact]
    public async Task An_athlete_cannot_read_another_athletes_numbers()
    {
        var service = Service();
        var other = new Caller(Guid.NewGuid(), false);

        var ex = await Assert.ThrowsAsync<AppException>(() => service.WeeklyVolumeAsync(other, Athlete, default));

        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Comparison_shows_unlogged_prescribed_sets_and_unprescribed_logged_sets()
    {
        var exerciseId = Guid.NewGuid();
        var session = new SessionData(
            Athlete,
            Performed: [
                new PerformedRow(exerciseId, "Squat", 1, 5, 100m, 8m, "RPE", true),
                new PerformedRow(null, "Bonus", 1, 12, 20m, null, null, true),
            ],
            Prescribed: [
                new PrescribedRow(exerciseId, "Squat", 1, 5, 5, 100m, 8m, "RPE"),
                new PrescribedRow(exerciseId, "Squat", 2, 5, 5, 100m, 8m, "RPE"),
            ]);
        var service = new AnalyticsService(new StubRepository([], session), NullLogger<AnalyticsService>.Instance);

        var rows = await service.SessionComparisonAsync(AthleteCaller, Guid.NewGuid(), default);

        Assert.Collection(rows,
            r => { Assert.Equal("Squat", r.ExerciseName); Assert.NotNull(r.Performed); Assert.True(r.Performed!.Completed); },
            r => { Assert.Equal(2, r.SetNumber); Assert.NotNull(r.Prescribed); Assert.Null(r.Performed); },
            r => { Assert.Equal("Bonus", r.ExerciseName); Assert.Null(r.Prescribed); Assert.NotNull(r.Performed); });
    }
}
