namespace PowerBuddy.Api.Persistence;

// An immutable imported snapshot. Once activated, its children are never edited.
public sealed class ProgramVersion
{
    public Guid Id { get; set; }
    public Guid ProgramId { get; set; }
    public Guid DriveFileId { get; set; }
    public int VersionNumber { get; set; }
    public string? SourceDriveVersion { get; set; }
    public DateTimeOffset? SourceModifiedAt { get; set; }
    public required string ContentHash { get; set; }
    public ImportStatus ImportStatus { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public string? ImportSummaryJson { get; set; }
    public required string SheetName { get; set; }
    public List<TrainingWeek> Weeks { get; set; } = [];
}
