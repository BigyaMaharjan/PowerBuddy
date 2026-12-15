namespace PowerBuddy.Api.Persistence;

public sealed class PerformedExercise
{
    public Guid Id { get; set; }
    public Guid WorkoutSessionId { get; set; }
    public Guid? PrescribedExerciseId { get; set; }
    public required string ExerciseNameSnapshot { get; set; }
    public int SortOrder { get; set; }
    public PerformedExerciseStatus Status { get; set; }
    public string? Notes { get; set; }
    public string? VideoUrl { get; set; }
    public List<PerformedSet> Sets { get; set; } = [];
}
