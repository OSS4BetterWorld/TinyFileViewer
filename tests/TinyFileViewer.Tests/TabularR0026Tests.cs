using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Infrastructure.Persistence;

namespace TinyFileViewer.Tests;

public class TabularR0026Tests
{
    [Fact]
    public void FindEmptyColumns_DetectsWhitespaceAndEmptyColumns()
    {
        string[][] rows =
        [
            ["a", "", "  ", "x"],
            ["b", "   ", "", ""],
            ["", "", "\t", "z"]
        ];

        var empty = TabularDisplayRangeService.FindEmptyColumns(rows.Length, 4, r => rows[r]);

        Assert.Equal(new HashSet<int> { 1, 2 }, empty);
    }

    [Fact]
    public void IsColumnVisible_RespectsExcludedAndAutoHideEmptyColumns()
    {
        var cfg = new TabularViewConfig { AutoHideEmptyColumns = true };
        var excluded = new HashSet<int> { 0 };
        var empty = new HashSet<int> { 2 };

        Assert.False(TabularDisplayRangeService.IsColumnVisible(0, 4, cfg, null, null, excluded, empty));
        Assert.True(TabularDisplayRangeService.IsColumnVisible(1, 4, cfg, null, null, excluded, empty));
        Assert.False(TabularDisplayRangeService.IsColumnVisible(2, 4, cfg, null, null, excluded, empty));
        Assert.True(TabularDisplayRangeService.IsColumnVisible(3, 4, cfg, null, null, excluded, empty));

        cfg.AutoHideEmptyColumns = false;
        Assert.True(TabularDisplayRangeService.IsColumnVisible(2, 4, cfg, null, null, excluded, empty));
        Assert.False(TabularDisplayRangeService.IsColumnVisible(0, 4, cfg, null, null, excluded, empty));
    }

    [Fact]
    public void IsSheetVisible_RespectsHiddenAndExcludedSheets()
    {
        var cfg = new TabularViewConfig
        {
            HiddenSheets = ["Draft"],
            ExcludedSheets = ["Internal"]
        };

        Assert.True(TabularDisplayRangeService.IsSheetVisible("Summary", cfg));
        Assert.False(TabularDisplayRangeService.IsSheetVisible("draft", cfg));
        Assert.False(TabularDisplayRangeService.IsSheetVisible("INTERNAL", cfg));
    }

    [Fact]
    public void TabularCellValueFilterService_CountsAndFiltersCorrectly()
    {
        string[][] rows =
        [
            ["Alice", "Admin"],
            ["Bob", "User"],
            ["Carol", "Admin"],
            ["Dan", ""],
            ["Eve", "admin"]
        ];

        var counts = TabularCellValueFilterService.BuildValueCounts(rows.Length, 1, r => rows[r]);
        Assert.Equal(3, counts.Count);
        Assert.Equal("Admin", counts[0].DisplayLabel);
        Assert.Equal(3, counts[0].Count);
        Assert.Equal(TabularCellValueFilterService.BlankLabel, counts[1].DisplayLabel);
        Assert.Equal(1, counts[1].Count);
        Assert.Equal("User", counts[2].DisplayLabel);
        Assert.Equal(1, counts[2].Count);

        int[] matched = TabularCellValueFilterService.FilterRowsByColumnValues(
            rows.Length,
            1,
            r => rows[r],
            new HashSet<string>(["admin"], StringComparer.OrdinalIgnoreCase));
        Assert.Equal([0, 2, 4], matched);
    }

    [Fact]
    public void TabularFileMutationService_DeletesColumnsAndGuardsAllColumns()
    {
        string[] headers = ["Id", "Name", "Role"];
        string[][] rows =
        [
            ["1", "Alice", "Admin"],
            ["2", "Bob", "User"]
        ];

        var output = TabularFileMutationService.BuildRowsWithoutColumns(
            headers,
            rows.Length,
            r => rows[r],
            new HashSet<int> { 1 });

        Assert.Equal(3, output.Count);
        Assert.Equal(["Id", "Role"], output[0]);
        Assert.Equal(["1", "Admin"], output[1]);
        Assert.Equal(["2", "User"], output[2]);

        Assert.Throws<InvalidOperationException>(() =>
            TabularFileMutationService.BuildRowsWithoutColumns(headers, rows.Length, r => rows[r], new HashSet<int> { 0, 1, 2 }));
    }

    [Fact]
    public async Task MultiSheetXlsx_DeleteSheetAndRoundTrip()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tfv_multi_xlsx_{Guid.NewGuid():N}");
        string filePath = Path.Combine(tempDir, "multi.xlsx");

        try
        {
            var sheets = new List<XlsxSheetData>
            {
                new("First", [["A", "B"], ["1", "2"]], 2),
                new("Second", [["X", "Y", "Z"], ["3", "4", "5"]], 3),
                new("Third", [["K"], ["9"]], 1)
            };

            var withoutSecond = TabularFileMutationService.RemoveSheet(sheets, "Second");
            Assert.Equal(2, withoutSecond.Count);
            Assert.Equal("First", withoutSecond[0].Name);
            Assert.Equal("Third", withoutSecond[1].Name);

            XlsxWorkbookWriter.WriteWorkbook(filePath, withoutSecond);

            var reader = new XlsxWorkbookReader();
            var reloaded = await reader.ReadAsync(filePath);
            Assert.Equal(2, reloaded.Sheets.Count);
            Assert.Equal("First", reloaded.Sheets[0].Name);
            Assert.Equal(["1", "2"], reloaded.Sheets[0].Rows[1]);
            Assert.Equal("Third", reloaded.Sheets[1].Name);
            Assert.Equal(["9"], reloaded.Sheets[1].Rows[1]);

            Assert.Throws<InvalidOperationException>(() =>
                TabularFileMutationService.RemoveSheet([reloaded.Sheets[0]], "First"));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void JsonAppDataStore_PersistsColumnHighlightsAndExclusions()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tfv_r0026_{Guid.NewGuid():N}");
        string storePath = Path.Combine(tempDir, "appdata.json");

        try
        {
            var store = new JsonAppDataStore(storePath);
            store.Load();

            store.SaveCsvHighlights(@"C:\data\test.csv", new CsvHighlightData
            {
                HighlightedColumns = [2, 0],
                HighlightedColumnColors = new Dictionary<int, string> { [0] = "#FFE082", [2] = "#90CAF9" }
            });

            store.SaveXlsxViewConfig(@"C:\data\book.xlsx", string.Empty, new TabularViewConfig
            {
                HiddenSheets = ["Draft"],
                ExcludedSheets = ["Raw"],
                AutoHideEmptyColumns = false
            });

            var reloaded = new JsonAppDataStore(storePath);
            reloaded.Load();

            var hl = reloaded.GetCsvHighlights(@"C:\data\test.csv");
            Assert.Equal([0, 2], hl.HighlightedColumns);
            Assert.Equal("#FFE082", hl.HighlightedColumnColors[0]);

            var wbCfg = reloaded.GetXlsxViewConfig(@"C:\data\book.xlsx", string.Empty);
            Assert.Equal(["Draft"], wbCfg.HiddenSheets);
            Assert.Equal(["Raw"], wbCfg.ExcludedSheets);
            Assert.False(wbCfg.AutoHideEmptyColumns);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
