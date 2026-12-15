namespace PowerBuddy.Api.Persistence;

public sealed class TrainingDay
{
    public Guid Id { get; set; }
    public Guid TrainingWeekId { get; set; }
    public int DayNumber { get; set; }
    public required string Name { get; set; }
    public DateOnly? ScheduledDate { get; set; }
    public string? Notes { get; set; }
    public int SortOrder { get; set; }
    public string? SourceReference { get; set; }
    public List<PrescribedExercise> Exercises { get; set; } = [];
}
