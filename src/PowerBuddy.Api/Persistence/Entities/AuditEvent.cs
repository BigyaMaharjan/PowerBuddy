namespace PowerBuddy.Api.Persistence;

public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }
    public required string EventType { get; set; }
    public string? DetailsJson { get; set; }
}
