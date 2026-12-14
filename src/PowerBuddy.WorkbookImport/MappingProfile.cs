namespace PowerBuddy.WorkbookImport;

// Only these sheets are training blocks. Older sheets (Week N, STR, BUILD 2/3, ...) are ignored by design.
public sealed class MappingProfile
{
    public IReadOnlyList<string> TrainingSheetNames { get; init; } = ["BUILD", "RESET"];
}
