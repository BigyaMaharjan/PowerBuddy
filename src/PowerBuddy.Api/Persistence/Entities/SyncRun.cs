namespace PowerBuddy.Api.Persistence;

public sealed class SyncRun
{
    public Guid Id { get; set; }
    public Guid DriveFileId { get; set; }
    public SyncTrigger TriggerType { get; set; }
    public SyncStatus Status { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? DetectedDriveVersion { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public int RetryCount { get; set; }
}
