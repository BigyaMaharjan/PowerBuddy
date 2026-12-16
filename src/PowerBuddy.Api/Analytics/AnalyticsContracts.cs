namespace PowerBuddy.Api.Analytics;

// One completed set with a recorded weight and reps. Estimates and missing values never enter analytics (spec 4.5).
public sealed record MeasuredSet(
    Guid SessionId, DateOnly SessionDate, string ExerciseName, int SetNumber, int Reps, decimal WeightKg,
    decimal? Effort, string? EffortScale);

// Volume is the sum of weight x reps, grouped by the Monday that starts the week.
public sealed record WeeklyVolume(DateOnly WeekStart, int Sets, decimal VolumeKg);

public sealed record PersonalRecord(string ExerciseName, decimal WeightKg, int Reps, DateOnly SessionDate, Guid SessionId);
