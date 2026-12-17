namespace PowerBuddy.Api.Analytics;

// One completed set with a recorded weight and reps. Estimates and missing values never enter analytics (spec 4.5).
public sealed record MeasuredSet(
    Guid SessionId, DateOnly SessionDate, string ExerciseName, int SetNumber, int Reps, decimal WeightKg,
    decimal? Effort, string? EffortScale, string ProgramName);

// Volume is the sum of weight x reps, grouped by the Monday that starts the week.
public sealed record WeeklyVolume(DateOnly WeekStart, int Sets, decimal VolumeKg);

// A block is one training sheet (BUILD, RESET), named by its program.
public sealed record BlockVolume(string ProgramName, int Sets, decimal VolumeKg);

public sealed record PersonalRecord(string ExerciseName, decimal WeightKg, int Reps, DateOnly SessionDate, Guid SessionId);

// An estimate, not a measurement. EstimatedOneRepMaxKg is null unless the set was logged on the RPE scale.
public sealed record OneRepMaxEstimate(
    Guid SessionId, DateOnly SessionDate, string ExerciseName, int SetNumber, decimal WeightKg, int Reps,
    decimal? Effort, string? EffortScale, decimal? EstimatedOneRepMaxKg);

public sealed record SetTarget(int? RepsMin, int? RepsMax, decimal? WeightKg, decimal? Effort, string? EffortScale);

public sealed record SetResult(int? Reps, decimal? WeightKg, decimal? Effort, string? EffortScale, bool Completed);

// One prescribed set next to what was logged for it. Performed is null when the set was not logged.
public sealed record SetComparison(string ExerciseName, int SetNumber, SetTarget? Prescribed, SetResult? Performed);

// Raw rows for one session, as the repository reads them. The service compares them.
public sealed record SessionData(Guid AthleteId, IList<PerformedRow> Performed, IList<PrescribedRow> Prescribed);

public sealed record PerformedRow(
    Guid? PrescribedExerciseId, string ExerciseName, int SetNumber, int? Reps, decimal? WeightKg, decimal? Effort,
    string? EffortScale, bool Completed);

public sealed record PrescribedRow(
    Guid PrescribedExerciseId, string ExerciseName, int SetNumber, int? RepsMin, int? RepsMax, decimal? WeightKg,
    decimal? Effort, string? EffortScale);

// Prescribed versus performed for one exercise in one session. Block is the training sheet, week is the training week in it.
// Only completed sets count as performed. Prescribed sets are the sets the coach wrote for that exercise.
public sealed record ExerciseTrend(
    string Block, int WeekNumber, string ExerciseName, Guid SessionId, DateOnly SessionDate,
    int PrescribedSets, decimal? PrescribedMaxWeightKg, int CompletedSets, decimal? PerformedMaxWeightKg, decimal PerformedVolumeKg);

// Read-side rows for the trend query. Performed is null-safe: an exercise with no logged set has a null SetNumber.
public sealed record TrendPerformed(
    Guid SessionId, DateOnly SessionDate, string Block, int WeekNumber, Guid PrescribedExerciseId, string ExerciseName,
    int? SetNumber, int? Reps, decimal? WeightKg, bool Completed);

public sealed record TrendPrescribed(Guid PrescribedExerciseId, decimal? TargetWeightKg);

public sealed record TrendSource(IList<TrendPerformed> Performed, IList<TrendPrescribed> Prescribed);
