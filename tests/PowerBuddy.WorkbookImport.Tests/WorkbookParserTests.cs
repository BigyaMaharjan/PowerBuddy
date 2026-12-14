using ClosedXML.Excel;
using PowerBuddy.WorkbookImport;
using Xunit;

namespace PowerBuddy.WorkbookImport.Tests;

// Fixtures are generated in code, mirroring the coach's real layout (Movement in column B for RESET, A for BUILD).
public class WorkbookParserTests
{
    private static Stream Build(Action<XLWorkbook> configure)
    {
        var wb = new XLWorkbook();
        configure(wb);
        var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    private static void Header(IXLWorksheet ws, int row, int col)
    {
        string[] labels = ["Movement", "Intensity", "Weight used", "Actual RPE", "Sets", "Reps", "Tempo", "Rest", "% from 1RM", "E1RM"];
        for (var i = 0; i < labels.Length; i++) ws.Cell(row, col + i).Value = labels[i];
    }

    [Fact]
    public void Only_BUILD_and_RESET_sheets_are_parsed()
    {
        using var s = Build(wb =>
        {
            wb.AddWorksheet("BUILD");
            wb.AddWorksheet("RESET");
            wb.AddWorksheet("STR");
        });

        var result = WorkbookParser.Parse(s, new MappingProfile());

        Assert.Equal(["BUILD", "RESET"], result.Programs.Select(p => p.SheetName));
    }

    [Fact]
    public void Intensity_is_the_prescription_and_athlete_columns_are_ignored()
    {
        using var s = Build(wb =>
        {
            var ws = wb.AddWorksheet("BUILD");
            ws.Cell(1, 1).Value = "WEEK 1";
            ws.Cell(6, 1).Value = "SUNDAY";
            Header(ws, 7, 1);
            ws.Cell(8, 1).Value = "Squat";
            ws.Cell(8, 2).Value = 100;   // Intensity: coach's load
            ws.Cell(8, 3).Value = 999;   // Weight used: athlete column, must be ignored
            ws.Cell(8, 4).Value = 7;     // Actual RPE: athlete column, must be ignored
            ws.Cell(8, 5).Value = 2;     // Sets
            ws.Cell(8, 6).Value = 5;     // Reps
        });

        var program = WorkbookParser.Parse(s, new MappingProfile()).Programs.Single();
        var set = program.Weeks.Single().Days.Single().Exercises.Single().Sets;

        Assert.Equal(2, set.Count);
        Assert.All(set, x => Assert.Equal(100m, x.TargetWeightKg));
        Assert.All(set, x => Assert.Null(x.TargetEffort));
        Assert.False(program.HasErrors);
    }

    [Fact]
    public void Shifted_RESET_layout_and_blank_name_carry_forward()
    {
        using var s = Build(wb =>
        {
            var ws = wb.AddWorksheet("RESET");
            ws.Cell(1, 2).Value = "WEEK 0";
            ws.Cell(6, 2).Value = "MONDAY";
            Header(ws, 7, 2);
            ws.Cell(8, 2).Value = "Bench";
            ws.Cell(8, 3).Value = "RPE 6";  // Intensity as target effort
            ws.Cell(8, 6).Value = 3;        // Sets (column F)
            ws.Cell(8, 7).Value = "12-15";  // Reps (column G)
            ws.Cell(9, 3).Value = 40;       // continuation row, name blank
            ws.Cell(9, 6).Value = 1;
            ws.Cell(9, 7).Value = 8;
        });

        var week = WorkbookParser.Parse(s, new MappingProfile()).Programs.Single().Weeks.Single();
        var exercises = week.Days.Single().Exercises;

        Assert.Equal(0, week.WeekNumber);
        Assert.Equal(["Bench"], exercises.Select(e => e.Name));
        var sets = exercises.Single().Sets;
        Assert.Equal(4, sets.Count);
        Assert.Equal((12, 15), (sets[0].RepsMin, sets[0].RepsMax));
        Assert.Equal("RPE", sets[0].EffortScale);
        Assert.Equal(6m, sets[0].TargetEffort);
    }

    [Fact]
    public void Negative_intensity_and_bad_reps_block_activation()
    {
        using var s = Build(wb =>
        {
            var ws = wb.AddWorksheet("BUILD");
            ws.Cell(1, 1).Value = "WEEK 1";
            ws.Cell(6, 1).Value = "SUNDAY";
            Header(ws, 7, 1);
            ws.Cell(8, 1).Value = "Squat";
            ws.Cell(8, 2).Value = -20;
            ws.Cell(8, 5).Value = 1;
            ws.Cell(8, 6).Value = "many";
        });

        var program = WorkbookParser.Parse(s, new MappingProfile()).Programs.Single();

        Assert.True(program.HasErrors);
        Assert.Contains(program.Issues, i => i.Message.Contains("negative"));
        Assert.Contains(program.Issues, i => i.Message.Contains("not a number or range"));
    }

    [Fact]
    public void Reps_range_typed_as_date_is_read_back_as_range_and_blank_reps_header_is_inferred()
    {
        using var s = Build(wb =>
        {
            var ws = wb.AddWorksheet("BUILD");
            ws.Cell(1, 1).Value = "WEEK 1";
            ws.Cell(6, 1).Value = "WEDNESDAY";
            ws.Cell(7, 1).Value = "Movement";
            ws.Cell(7, 2).Value = "Intensity";
            ws.Cell(7, 3).Value = "Weight used";
            ws.Cell(7, 4).Value = "Actual RPE";
            ws.Cell(7, 5).Value = "Sets";
            ws.Cell(7, 7).Value = "Tempo";  // Reps header (col F) left blank by the coach
            ws.Cell(8, 1).Value = "Lat pull down";
            ws.Cell(8, 2).Value = "25kg";
            ws.Cell(8, 5).Value = 4;
            ws.Cell(8, 6).Value = new DateTime(2025, 12, 15); // typed "12-15", converted by Excel
        });

        var program = WorkbookParser.Parse(s, new MappingProfile()).Programs.Single();
        var sets = program.Weeks.Single().Days.Single().Exercises.Single().Sets;

        Assert.False(program.HasErrors);
        Assert.Equal((12, 15), (sets[0].RepsMin, sets[0].RepsMax));
        Assert.Equal(25m, sets[0].TargetWeightKg);
        Assert.Contains(program.Issues, i => i.Message.Contains("Reps header is blank"));
    }

    [Fact]
    public void Missing_training_sheet_is_reported()
    {
        using var s = Build(wb => wb.AddWorksheet("BUILD"));

        var result = WorkbookParser.Parse(s, new MappingProfile());

        Assert.True(result.HasErrors);
        Assert.Contains(result.WorkbookIssues, i => i.SheetName == "RESET");
    }
}
