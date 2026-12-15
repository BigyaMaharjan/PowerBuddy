namespace PowerBuddy.Api.Persistence;

public sealed class WorkoutSession
{
    public Guid Id { get; set; }
    public Guid AthleteId { get; set; }
    public Guid TrainingDayId { get; set; }
    // Pins the prescription the athlete actually saw; later imports never rewrite it.
    public Guid ProgramVersionId { get; set; }
    public DateOnly SessionDate { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public SessionStatus Status { get; set; }
    public string? SessionNotes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
