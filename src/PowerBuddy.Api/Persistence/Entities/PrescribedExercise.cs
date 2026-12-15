namespace PowerBuddy.Api.Persistence;

public sealed class PrescribedExercise
{
    public Guid Id { get; set; }
    public Guid TrainingDayId { get; set; }
    public required string ExerciseName { get; set; }
    public string? Variation { get; set; }
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public string? Tempo { get; set; }
    public string? Rest { get; set; }
    public string? SourceReference { get; set; }
    public List<PrescribedSet> Sets { get; set; } = [];
}
