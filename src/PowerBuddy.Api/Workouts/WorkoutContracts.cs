using System.ComponentModel.DataAnnotations;
using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Workouts;

public interface PerformedSetValues
{
    int? ActualReps { get; }
    decimal? ActualWeightKg { get; }
    decimal? ActualEffort { get; }
    string? EffortScale { get; }
    bool Completed { get; }
    string? Notes { get; }
    DateTimeOffset? RecordedAt { get; }
}

public sealed record CreateSessionRequest(Guid TrainingDayId, DateOnly SessionDate, Guid? Id);

public sealed record UpdateSessionRequest(DateTimeOffset? StartedAt, [StringLength(4000)] string? SessionNotes);

public sealed record CreatePerformedSetRequest(
    Guid ClientRecordId, Guid PerformedExerciseId, [Range(1, 50)] int SetNumber,
    [Range(0, 1000)] int? ActualReps, [Range(0, 99999.99)] decimal? ActualWeightKg,
    [Range(0, 99.99)] decimal? ActualEffort, [StringLength(20)] string? EffortScale,
    bool Completed, [StringLength(2000)] string? Notes, DateTimeOffset? RecordedAt) : PerformedSetValues;

// Identity fields (client id, exercise, set number) are fixed at creation; only the performed values change.
public sealed record UpdatePerformedSetRequest(
    [Range(0, 1000)] int? ActualReps, [Range(0, 99999.99)] decimal? ActualWeightKg,
    [Range(0, 99.99)] decimal? ActualEffort, [StringLength(20)] string? EffortScale,
    bool Completed, [StringLength(2000)] string? Notes, DateTimeOffset? RecordedAt) : PerformedSetValues;

public sealed record SessionSummaryResponse(
    Guid Id, Guid AthleteId, Guid TrainingDayId, Guid ProgramVersionId, DateOnly SessionDate, SessionStatus Status,
    DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt, string? SessionNotes);

public sealed record SessionDetailResponse(SessionSummaryResponse Session, IList<PerformedExerciseResponse> Exercises);

public sealed record PerformedExerciseResponse(
    Guid Id, Guid? PrescribedExerciseId, string ExerciseName, int SortOrder, PerformedExerciseStatus Status,
    string? Notes, string? VideoUrl, IList<PerformedSetResponse> Sets);

public sealed record PerformedSetResponse(
    Guid Id, Guid ClientRecordId, int SetNumber, int? ActualReps, decimal? ActualWeightKg, decimal? ActualEffort,
    string? EffortScale, bool Completed, string? Notes, DateTimeOffset RecordedAt, DateTimeOffset UpdatedAt);

// Created = true when the call made a new record, so the controller answers 201 instead of 200.
public sealed record SessionCreateResult(bool Created, SessionDetailResponse Detail);

public sealed record SetUpsertResult(bool Created, PerformedSetResponse Set);
