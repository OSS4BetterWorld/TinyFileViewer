using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Persistence;

namespace TinyFileViewer.Tests;

public class TabularDisplayRangeServiceTests
{
    [Fact]
    public void ApplyRowRange_NoConfig_ReturnsOriginal()
    {
        var cfg = new TabularViewConfig();
        Assert.Null(TabularDisplayRangeService.ApplyRowRange(null, 10, cfg));

        int[] filtered = [1, 4, 8];
        Assert.Same(filtered, TabularDisplayRangeService.ApplyRowRange(filtered, 10, cfg));
    }

    [Fact]
    public void ApplyRowRange_SlicesUnfilteredRows()
    {
        var cfg = new TabularViewConfig { StartRow = 2, EndRow = 4 };
        int[]? result = TabularDisplayRangeService.ApplyRowRange(null, 10, cfg);
        Assert.Equal([1, 2, 3], result);
    }

    [Fact]
    public void ApplyRowRange_IntersectsFilteredRows()
    {
        var cfg = new TabularViewConfig { StartRow = 3, EndRow = 7 };
        int[] filtered = [0, 2, 5, 6, 8];
        int[]? result = TabularDisplayRangeService.ApplyRowRange(filtered, 10, cfg);
        Assert.Equal([2, 5, 6], result);
    }

    [Fact]
    public void ApplyRowRange_OutOfBoundsStart_ReturnsEmpty()
    {
        var cfg = new TabularViewConfig { StartRow = 50, EndRow = 60 };
        int[]? result = TabularDisplayRangeService.ApplyRowRange(null, 10, cfg);
        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public void IsColumnVisible_CombinesRangeHiddenAndFilter()
    {
        var cfg = new TabularViewConfig { StartColumn = 2, EndColumn = 5 };
        var hidden = new HashSet<int> { 2 };
        var filterCols = new HashSet<int> { 1, 2, 3 };

        Assert.False(TabularDisplayRangeService.IsColumnVisible(0, 6, cfg, hidden, filterCols)); // before StartColumn
        Assert.True(TabularDisplayRangeService.IsColumnVisible(1, 6, cfg, hidden, filterCols));  // col 2, visible
        Assert.False(TabularDisplayRangeService.IsColumnVisible(2, 6, cfg, hidden, filterCols)); // col 3, hidden
        Assert.True(TabularDisplayRangeService.IsColumnVisible(3, 6, cfg, hidden, filterCols));  // col 4, visible
        Assert.False(TabularDisplayRangeService.IsColumnVisible(4, 6, cfg, hidden, filterCols)); // col 5, filtered out
        Assert.False(TabularDisplayRangeService.IsColumnVisible(5, 6, cfg, hidden, filterCols)); // after EndColumn
    }

    [Theory]
    [InlineData("", "", "", "", true, null, null, null, null)]
    [InlineData("2", "10", "1", "5", true, 2, 10, 1, 5)]
    [InlineData("10", "2", "", "", false, null, null, null, null)]
    [InlineData("", "", "5", "2", false, null, null, null, null)]
    [InlineData("0", "", "", "", false, null, null, null, null)]
    [InlineData("abc", "", "", "", false, null, null, null, null)]
    public void TryParseOptionalRange_ValidatesInputs(
        string sr, string er, string sc, string ec,
        bool expectedOk,
        int? expSr, int? expEr, int? expSc, int? expEc)
    {
        bool ok = TabularDisplayRangeService.TryParseOptionalRange(
            sr, er, sc, ec,
            out int? startRow, out int? endRow, out int? startCol, out int? endCol, out string? error);

        Assert.Equal(expectedOk, ok);
        if (expectedOk)
        {
            Assert.Null(error);
            Assert.Equal(expSr, startRow);
            Assert.Equal(expEr, endRow);
            Assert.Equal(expSc, startCol);
            Assert.Equal(expEc, endCol);
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }

    [Fact]
    public void FormatConfigSummary_BuildsReadableLabel()
    {
        Assert.Equal(string.Empty, TabularDisplayRangeService.FormatConfigSummary(new TabularViewConfig()));

        var cfg = new TabularViewConfig
        {
            StartRow = 1,
            EndRow = 50,
            StartColumn = 2,
            HiddenColumns = [3, 5]
        };
        Assert.Equal("Rows 1–50 | Cols 2–end | 2 hidden", TabularDisplayRangeService.FormatConfigSummary(cfg));
    }

    [Fact]
    public void JsonAppDataStore_PersistsCsvAndXlsxViewConfigs()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tfv_viewcfg_{Guid.NewGuid():N}");
        string storePath = Path.Combine(tempDir, "appdata.json");

        try
        {
            var store = new JsonAppDataStore(storePath);
            store.Load();

            store.SaveCsvViewConfig(@"C:\data\sample.csv", new TabularViewConfig
            {
                HiddenColumns = [3, 1, 1, -1],
                StartRow = 2,
                EndRow = 25,
                StartColumn = 1,
                EndColumn = 6
            });

            store.SaveXlsxViewConfig(@"C:\data\book.xlsx", "Sheet1", new TabularViewConfig
            {
                HiddenColumns = [0],
                StartRow = 5,
                EndColumn = 4
            });

            // Reload from disk to verify persistence.
            var reloaded = new JsonAppDataStore(storePath);
            reloaded.Load();

            var csvCfg = reloaded.GetCsvViewConfig(@"C:\data\sample.csv");
            Assert.Equal([1, 3], csvCfg.HiddenColumns);
            Assert.Equal(2, csvCfg.StartRow);
            Assert.Equal(25, csvCfg.EndRow);
            Assert.Equal(1, csvCfg.StartColumn);
            Assert.Equal(6, csvCfg.EndColumn);

            var xlsxCfg = reloaded.GetXlsxViewConfig(@"C:\data\book.xlsx", "Sheet1");
            Assert.Equal([0], xlsxCfg.HiddenColumns);
            Assert.Equal(5, xlsxCfg.StartRow);
            Assert.Null(xlsxCfg.EndRow);
            Assert.Null(xlsxCfg.StartColumn);
            Assert.Equal(4, xlsxCfg.EndColumn);

            // Clearing removes entry cleanly.
            reloaded.SaveCsvViewConfig(@"C:\data\sample.csv", new TabularViewConfig());
            Assert.True(TabularDisplayRangeService.IsDefault(reloaded.GetCsvViewConfig(@"C:\data\sample.csv")));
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
