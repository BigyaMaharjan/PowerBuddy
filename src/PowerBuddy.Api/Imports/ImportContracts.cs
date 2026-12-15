using PowerBuddy.Api.Persistence;

namespace PowerBuddy.Api.Imports;

public sealed record ImportRunResponse(
    Guid Id, string Status, string ParserVersion, int WorksheetCount, int RecognizedSheetCount,
    DateTimeOffset ImportedAt, IList<ImportWarningResponse> Warnings);

public sealed record ImportWarningResponse(string? SheetName, string? CellReference, ImportIssueSeverity Severity, string Message);
