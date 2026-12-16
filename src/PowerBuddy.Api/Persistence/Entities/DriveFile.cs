namespace PowerBuddy.Api.Persistence;

public sealed class DriveFile
{
    public Guid Id { get; set; }
    public Guid? ConnectionId { get; set; }
    public GoogleDriveConnection? Connection { get; set; }
    public required string GoogleFileId { get; set; }
    public required string FileName { get; set; }
    public required string MimeType { get; set; }
    public DateTimeOffset? DriveModifiedAt { get; set; }
    public string? DriveVersion { get; set; }
    public string? Checksum { get; set; }
    // The athlete whose program this workbook feeds. One coach can keep one active workbook per athlete.
    public Guid AthleteId { get; set; }
    public bool IsActiveSource { get; set; }
    public DateTimeOffset? LastSyncedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
