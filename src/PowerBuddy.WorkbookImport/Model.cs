namespace PowerBuddy.WorkbookImport;

public enum IssueSeverity { Info, Warning, Error }

public sealed record ImportIssue(IssueSeverity Severity, string? SheetName, string? CellReference, string Message);

// One prescribed set. Athlete-entered columns (Weight used, Actual RPE) are never read here.
public sealed record PrescribedSet(
    int SetNumber,
    int? RepsMin,
    int? RepsMax,
    decimal? TargetWeightKg,
    decimal? TargetEffort,
    string? EffortScale,
    string? RawIntensity,
    string CellReference);

public sealed record PrescribedExercise(
    string Name,
    int SortOrder,
    string? Tempo,
    string? Rest,
    string SourceReference,
    IReadOnlyList<PrescribedSet> Sets);

public sealed record TrainingDay(
    int DayNumber,
    string DayName,
    string SourceReference,
    IReadOnlyList<PrescribedExercise> Exercises);

public sealed record TrainingWeek(int WeekNumber, IReadOnlyList<TrainingDay> Days);

// Each worksheet is one training block, so each ParsedProgram becomes one program version.
public sealed record ParsedProgram(
    string SheetName,
    IReadOnlyList<TrainingWeek> Weeks,
    IReadOnlyList<ImportIssue> Issues)
{
    public bool HasErrors => Issues.Any(i => i.Severity == IssueSeverity.Error);
}

public sealed record WorkbookParseResult(
    IReadOnlyList<ParsedProgram> Programs,
    IReadOnlyList<ImportIssue> WorkbookIssues)
{
    public bool HasErrors =>
        WorkbookIssues.Any(i => i.Severity == IssueSeverity.Error) || Programs.Any(p => p.HasErrors);
}
