using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Programs;

public sealed record ProgramResponse(Guid Id, string Name, Guid AthleteId, Guid? ActiveVersionId);

public sealed record VersionSummaryResponse(
    Guid Id, int VersionNumber, string SheetName, ImportStatus Status, DateTimeOffset ImportedAt, DateTimeOffset? ActivatedAt);

public sealed record VersionDetailResponse(
    Guid Id, int VersionNumber, string SheetName, ImportStatus Status, DateTimeOffset ImportedAt, DateTimeOffset? ActivatedAt,
    IList<WeekResponse> Weeks);

public sealed record WeekResponse(Guid Id, int WeekNumber, IList<DaySummaryResponse> Days);

public sealed record DaySummaryResponse(Guid Id, int DayNumber, string Name, DateOnly? ScheduledDate);

public sealed record DayDetailResponse(
    Guid Id, int DayNumber, string Name, DateOnly? ScheduledDate, string? Notes, IList<ExerciseResponse> Exercises);

public sealed record ExerciseResponse(
    Guid Id, string Name, string? Variation, string? Notes, int SortOrder, string? Tempo, string? Rest,
    IList<PrescribedSetResponse> Sets);

public sealed record PrescribedSetResponse(
    int SetNumber, int? TargetRepsMin, int? TargetRepsMax, decimal? TargetWeightKg, decimal? TargetEffort,
    string? EffortScale, string? RawIntensity);
