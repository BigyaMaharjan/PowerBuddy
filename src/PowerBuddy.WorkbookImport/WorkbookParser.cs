using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace PowerBuddy.WorkbookImport;

public static partial class WorkbookParser
{
    private static readonly string[] WeekdayNames =
        ["MONDAY", "TUESDAY", "WEDNESDAY", "THURSDAY", "FRIDAY", "SATURDAY", "SUNDAY"];

    private static readonly string[] RequiredLabels = ["Movement", "Intensity", "Sets", "Reps"];

    private static readonly HashSet<string> KnownLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "Movement", "Intensity", "Weight used", "Actual RPE", "Sets", "Reps", "Tempo", "Rest", "% from 1RM", "E1RM",
    };

    public static WorkbookParseResult Parse(Stream stream, MappingProfile profile)
    {
        using var wb = new XLWorkbook(stream);
        var programs = new List<ParsedProgram>();
        var workbookIssues = new List<ImportIssue>();

        foreach (var name in profile.TrainingSheetNames)
        {
            var ws = wb.Worksheets.FirstOrDefault(w => string.Equals(w.Name.Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (ws is null)
            {
                workbookIssues.Add(new ImportIssue(IssueSeverity.Error, name, null, "Expected training sheet is missing."));
                continue;
            }
            programs.Add(ParseSheet(ws));
        }

        return new WorkbookParseResult(programs, workbookIssues);
    }

    private static ParsedProgram ParseSheet(IXLWorksheet ws)
    {
        var issues = new List<ImportIssue>();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
        var lastCol = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
        var weekLabels = ReadWeekLabels(ws, lastCol);
        var days = new List<(int Week, TrainingDay Day)>();

        for (var r = 1; r <= lastRow; r++)
        {
            for (var c = 1; c <= lastCol; c++)
            {
                if (!Text(ws, r, c).Equals("Movement", StringComparison.OrdinalIgnoreCase)) continue;

                var band = ReadBand(ws, r, c, lastCol, issues);
                var week = WeekFor(weekLabels, c);
                if (week is null)
                {
                    issues.Add(new ImportIssue(IssueSeverity.Warning, ws.Name, Addr(ws, r, c),
                        "No WEEK label found above this block; assigned week 0."));
                }

                var dayName = FindDayTitle(ws, r, c, issues);
                var exercises = ReadExercises(ws, r, band, issues);
                days.Add((week ?? 0, new TrainingDay(0, dayName, Addr(ws, r, c), exercises)));
            }
        }

        var weeks = days
            .GroupBy(d => d.Week)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var ordered = new List<TrainingDay>();
                foreach (var (_, day) in g)
                {
                    if (ordered.Any(d => d.DayName.Equals(day.DayName, StringComparison.OrdinalIgnoreCase)))
                    {
                        issues.Add(new ImportIssue(IssueSeverity.Error, ws.Name, day.SourceReference,
                            $"Duplicate day '{day.DayName}' in week {g.Key}."));
                    }
                    ordered.Add(day with { DayNumber = ordered.Count + 1 });
                }
                return new TrainingWeek(g.Key, ordered);
            })
            .ToList();

        return new ParsedProgram(ws.Name, weeks, issues);
    }

    // Columns a block spans, from Movement rightwards, by header label.
    private static Dictionary<string, int> ReadBand(
        IXLWorksheet ws, int headerRow, int startCol, int lastCol, List<ImportIssue> issues)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = startCol; c <= lastCol; c++)
        {
            var label = Text(ws, headerRow, c);
            if (label.Length == 0 && map.ContainsKey("Sets") && !map.ContainsKey("Reps") && !map.ContainsKey("Tempo"))
            {
                // The coach left the Reps header blank; it sits between Sets and Tempo.
                map["Reps"] = c;
                issues.Add(new ImportIssue(IssueSeverity.Warning, ws.Name, Addr(ws, headerRow, c),
                    "Reps header is blank; the column after Sets is read as Reps."));
                continue;
            }
            if (label.Length == 0 || !KnownLabels.Contains(label)) break;
            map[label] = c;
        }
        return map;
    }

    private static string RepsText(IXLWorksheet ws, int row, Dictionary<string, int> band, List<ImportIssue> issues)
    {
        var col = band.GetValueOrDefault("Reps");
        if (col == 0) return string.Empty;
        var cell = ws.Cell(row, col);
        if (!cell.Value.IsDateTime) return Text(ws, row, col);

        // Excel turned a typed range such as 12-15 into a date (Dec 15); read month and day back as the range.
        var d = cell.GetDateTime();
        issues.Add(new ImportIssue(IssueSeverity.Info, ws.Name, Addr(ws, row, col),
            $"Reps stored as a date; read as {d.Month}-{d.Day}."));
        return $"{d.Month}-{d.Day}";
    }

    private sealed class ExerciseBuilder(string name, int order, string? tempo, string? rest, string source)
    {
        public string Name { get; } = name;
        public int Order { get; } = order;
        public string? Tempo { get; } = tempo;
        public string? Rest { get; } = rest;
        public string Source { get; } = source;
        public List<PrescribedSet> Sets { get; } = [];
    }

    private static List<PrescribedExercise> ReadExercises(
        IXLWorksheet ws, int headerRow, Dictionary<string, int> band, List<ImportIssue> issues)
    {
        var builders = new List<ExerciseBuilder>();
        ExerciseBuilder? current = null;
        var lastRow = ws.LastRowUsed()!.RowNumber();
        var movementCol = band.GetValueOrDefault("Movement");

        var missing = RequiredLabels.Where(l => !band.ContainsKey(l)).ToList();
        if (missing.Count > 0)
        {
            issues.Add(new ImportIssue(IssueSeverity.Error, ws.Name, Addr(ws, headerRow, movementCol),
                "Block header is missing: " + string.Join(", ", missing) + "."));
            return [];
        }

        for (var r = headerRow + 1; r <= lastRow; r++)
        {
            var movement = Text(ws, r, movementCol);
            if (IsWeekday(movement) || movement.Equals("Movement", StringComparison.OrdinalIgnoreCase)) break;

            var intensity = Text(ws, r, band.GetValueOrDefault("Intensity"));
            var setsText = Text(ws, r, band.GetValueOrDefault("Sets"));
            var repsText = RepsText(ws, r, band, issues);
            if (movement.Length > 0)
            {
                current = new ExerciseBuilder(movement, builders.Count + 1,
                    ReadTextColumn(ws, r, band, "Tempo", issues),
                    ReadTextColumn(ws, r, band, "Rest", issues),
                    Addr(ws, r, movementCol));
                builders.Add(current);
            }
            if (intensity.Length == 0 && setsText.Length == 0 && repsText.Length == 0) continue;

            if (current is null)
            {
                issues.Add(new ImportIssue(IssueSeverity.Error, ws.Name, Addr(ws, r, movementCol),
                    "Prescription row has no exercise name."));
                continue;
            }

            // A blank name means another set of the movement above, at a different load.
            var sets = ReadSets(ws, r, band, intensity, setsText, repsText, current.Sets.Count, issues);
            current.Sets.AddRange(sets);
        }

        return builders
            .Where(b => b.Sets.Count > 0)
            .Select((b, i) => new PrescribedExercise(b.Name, i + 1, b.Tempo, b.Rest, b.Source, b.Sets))
            .ToList();
    }

    private static List<PrescribedSet> ReadSets(
        IXLWorksheet ws, int row, Dictionary<string, int> band,
        string intensity, string setsText, string repsText, int existingSetCount, List<ImportIssue> issues)
    {
        var sheet = ws.Name;
        var address = Addr(ws, row, band["Sets"]);
        var sets = new List<PrescribedSet>();

        // Check every field so the coach sees all problems on a row at once.
        var target = ParseIntensity(intensity, sheet, Addr(ws, row, band.GetValueOrDefault("Intensity")), issues);

        int? repsMin = null, repsMax = null;
        var repsMatch = RepsRangeRegex().Match(repsText);
        if (repsMatch.Success)
        {
            repsMin = int.Parse(repsMatch.Groups["min"].Value, CultureInfo.InvariantCulture);
            repsMax = int.Parse(repsMatch.Groups["max"].Value, CultureInfo.InvariantCulture);
        }
        else if (int.TryParse(repsText, NumberStyles.None, CultureInfo.InvariantCulture, out var reps) && reps > 0)
        {
            repsMin = repsMax = reps;
        }
        else
        {
            issues.Add(new ImportIssue(IssueSeverity.Error, sheet, Addr(ws, row, band.GetValueOrDefault("Reps")),
                $"Reps '{repsText}' is not a number or range."));
        }

        if (!int.TryParse(setsText, NumberStyles.None, CultureInfo.InvariantCulture, out var setCount) || setCount <= 0)
        {
            issues.Add(new ImportIssue(IssueSeverity.Error, sheet, address,
                $"Sets '{setsText}' is not a positive whole number."));
            return sets;
        }
        if (repsMin is null) return sets;

        for (var n = 1; n <= setCount; n++)
        {
            sets.Add(new PrescribedSet(existingSetCount + n, repsMin, repsMax, target.WeightKg, target.Effort,
                target.Scale, intensity.Length == 0 ? null : intensity, address));
        }
        return sets;
    }

    private readonly record struct Target(decimal? WeightKg, decimal? Effort, string? Scale);

    private static Target ParseIntensity(string text, string sheet, string address, List<ImportIssue> issues)
    {
        if (text.Length == 0) return new Target(null, null, null);

        if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var kg))
        {
            if (kg < 0) issues.Add(new ImportIssue(IssueSeverity.Error, sheet, address, $"Intensity {kg} is negative."));
            return new Target(kg, null, null);
        }

        var kgSuffix = KgSuffixRegex().Match(text);
        if (kgSuffix.Success)
        {
            return new Target(decimal.Parse(kgSuffix.Groups["v"].Value, CultureInfo.InvariantCulture), null, null);
        }

        var rpe = RpeRegex().Match(text);
        if (rpe.Success)
        {
            return new Target(null, decimal.Parse(rpe.Groups["v"].Value, CultureInfo.InvariantCulture), "RPE");
        }

        if (DurationRegex().IsMatch(text) || WeightRangeRegex().IsMatch(text))
        {
            issues.Add(new ImportIssue(IssueSeverity.Info, sheet, address, $"Intensity '{text}' kept as text."));
            return new Target(null, null, null);
        }

        issues.Add(new ImportIssue(IssueSeverity.Warning, sheet, address, $"Unrecognized intensity '{text}' kept as text."));
        return new Target(null, null, null);
    }

    private static string FindDayTitle(IXLWorksheet ws, int headerRow, int movementCol, List<ImportIssue> issues)
    {
        for (var r = headerRow - 1; r >= Math.Max(1, headerRow - 3); r--)
        {
            var text = Text(ws, r, movementCol);
            if (IsWeekday(text)) return text.ToUpperInvariant();
        }
        issues.Add(new ImportIssue(IssueSeverity.Warning, ws.Name, Addr(ws, headerRow, movementCol),
            "No weekday title above this block."));
        return "Unassigned";
    }

    private static Dictionary<int, int> ReadWeekLabels(IXLWorksheet ws, int lastCol)
    {
        var labels = new Dictionary<int, int>();
        for (var r = 1; r <= 2; r++)
        {
            for (var c = 1; c <= lastCol; c++)
            {
                var m = WeekLabelRegex().Match(Text(ws, r, c));
                if (m.Success) labels[c] = int.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture);
            }
        }
        return labels;
    }

    // Nearest WEEK label at or left of the block's Movement column.
    private static int? WeekFor(Dictionary<int, int> labels, int col)
    {
        var candidates = labels.Keys.Where(k => k <= col).ToList();
        return candidates.Count == 0 ? null : labels[candidates.Max()];
    }

    private static bool IsWeekday(string text) =>
        WeekdayNames.Contains(text.Trim().ToUpperInvariant());

    private static string? Optional(string text) => text.Length == 0 ? null : text;

    // Excel turns text such as 3-2-2001 into a date and keeps no text, so the value is dropped and the coach is told.
    private static string? ReadTextColumn(IXLWorksheet ws, int row, Dictionary<string, int> band, string label, List<ImportIssue> issues)
    {
        var col = band.GetValueOrDefault(label);
        if (col == 0) return null;
        if (ws.Cell(row, col).Value.IsDateTime)
        {
            issues.Add(new ImportIssue(IssueSeverity.Warning, ws.Name, Addr(ws, row, col),
                $"{label} was stored as a date, so its text is lost. Re-enter it as text."));
            return null;
        }
        return Optional(Text(ws, row, col));
    }

    private static string Text(IXLWorksheet ws, int row, int col) =>
        col == 0 ? string.Empty : ws.Cell(row, col).GetString().Trim();

    private static string Addr(IXLWorksheet ws, int row, int col) =>
        col <= 0 ? string.Empty : ws.Cell(row, col).Address.ToString() ?? string.Empty;

    [GeneratedRegex(@"^(?<min>\d+)\s*-\s*(?<max>\d+)$")] private static partial Regex RepsRangeRegex();
    [GeneratedRegex(@"^RPE\s*(?<v>\d+(\.\d+)?)$", RegexOptions.IgnoreCase)] private static partial Regex RpeRegex();
    [GeneratedRegex(@"^(?<v>\d+(\.\d+)?)\s*kg$", RegexOptions.IgnoreCase)] private static partial Regex KgSuffixRegex();
    [GeneratedRegex(@"^\d+(\.\d+)?\s*(sec|secs|min|mins)$", RegexOptions.IgnoreCase)] private static partial Regex DurationRegex();
    [GeneratedRegex(@"^\d+(\.\d+)?\s*-\s*\d+(\.\d+)?$")] private static partial Regex WeightRangeRegex();
    [GeneratedRegex(@"^WEEK\s*(?<n>\d+)$", RegexOptions.IgnoreCase)] private static partial Regex WeekLabelRegex();
}
