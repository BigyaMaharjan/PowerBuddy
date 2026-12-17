using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

public sealed record ImportRunResponse(
    Guid Id, string Status, string ParserVersion, int WorksheetCount, int RecognizedSheetCount,
    DateTimeOffset ImportedAt, IList<ImportWarningResponse> Warnings);

// What an import would do, before anything is activated. CanActivate is false when any error blocks the import.
public sealed record ImportPreview(
    string ContentHash, bool Unchanged, bool CanActivate, IList<PreviewSheet> Sheets, IList<ImportWarningResponse> Issues,
    Guid? PreviewToken = null);

public sealed record PreviewSheet(string SheetName, int Weeks, int Days, int Exercises, int Sets, bool HasErrors);

public sealed record ImportWarningResponse(string? SheetName, string? CellReference, ImportIssueSeverity Severity, string Message);
