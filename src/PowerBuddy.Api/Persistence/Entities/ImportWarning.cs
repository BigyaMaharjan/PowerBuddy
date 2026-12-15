namespace PowerBuddy.Api.Persistence;

public sealed class ImportWarning
{
    public Guid Id { get; set; }
    public Guid WorkbookImportId { get; set; }
    public string? SheetName { get; set; }
    public string? CellReference { get; set; }
    public ImportIssueSeverity Severity { get; set; }
    public required string Message { get; set; }
}
