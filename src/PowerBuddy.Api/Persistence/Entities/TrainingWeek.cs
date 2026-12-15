namespace PowerBuddy.Api.Persistence;

public sealed class TrainingWeek
{
    public Guid Id { get; set; }
    public Guid ProgramVersionId { get; set; }
    public int WeekNumber { get; set; }
    public int SortOrder { get; set; }
    public List<TrainingDay> Days { get; set; } = [];
}
