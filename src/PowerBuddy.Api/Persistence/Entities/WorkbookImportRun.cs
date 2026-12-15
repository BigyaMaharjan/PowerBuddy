namespace PowerBuddy.Api.Persistence;

public sealed class WorkbookImportRun
{
    public Guid Id { get; set; }
    public Guid SyncRunId { get; set; }
    public Guid? ProgramVersionId { get; set; }
    public required string ParserVersion { get; set; }
    public required string Status { get; set; }
    public int WorksheetCount { get; set; }
    public int RecognizedSheetCount { get; set; }
    public DateTimeOffset ImportedAt { get; set; }
    public List<ImportWarning> Warnings { get; set; } = [];
}
