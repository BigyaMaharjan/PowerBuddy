namespace PowerBuddy.Api.Persistence;

public sealed class TrainingProgram
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public Guid AthleteId { get; set; }
    public Guid CoachId { get; set; }
    public Guid? ActiveVersionId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
