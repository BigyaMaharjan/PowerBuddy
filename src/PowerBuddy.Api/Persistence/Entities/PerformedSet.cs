namespace PowerBuddy.Api.Persistence;

public sealed class PerformedSet
{
    public Guid Id { get; set; }
    public Guid PerformedExerciseId { get; set; }
    // Scopes the client-generated id to one athlete so offline retries stay idempotent.
    public Guid AthleteId { get; set; }
    public Guid ClientRecordId { get; set; }
    public int SetNumber { get; set; }
    public int? ActualReps { get; set; }
    public decimal? ActualWeightKg { get; set; }
    public decimal? ActualEffort { get; set; }
    public string? EffortScale { get; set; }
    public bool Completed { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
