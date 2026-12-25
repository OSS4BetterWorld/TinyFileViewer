using System.IO;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Tests;

public class TabularExportServiceTests
{
    private static readonly string[] Headers = ["Id", "Name", "Role", "City"];
    private static readonly string[][] Data =
    [
        ["1", "Alice", "Admin", "Hanoi"],
        ["2", "Bob", "User", "Saigon"],
        ["3", "Carol, Jr.", "Editor", "Danang"]
    ];

    [Fact]
    public void BuildExport_SelectedCells_SparseWithHeaders_PreservesEmptySlots()
    {
        var selection = new TabularExportSelection(
            TabularExportScope.SelectedCells,
            SelectedRowIndices: [0, 2],
            SelectedColumnIndices: [1, 3],
            AllVisibleRowIndices: [0, 1, 2],
            AllVisibleColumnIndices: [0, 1, 2, 3],
            SelectedCells: new HashSet<(int, int)> { (0, 1), (2, 3) });

        var result = TabularExportService.BuildExport(Headers, r => Data[r], selection, includeHeaders: true);

        Assert.Equal(2, result.DataRowCount);
        Assert.Equal(2, result.ColumnCount);
        Assert.Equal(3, result.Rows.Count);
        Assert.Equal(["Name", "City"], result.Rows[0]);
        Assert.Equal(["Alice", ""], result.Rows[1]);
        Assert.Equal(["", "Danang"], result.Rows[2]);
    }

    [Fact]
    public void BuildExport_SelectedRows_RespectsVisibleColumns()
    {
        var selection = new TabularExportSelection(
            TabularExportScope.SelectedRows,
            SelectedRowIndices: [2, 0],
            SelectedColumnIndices: [1],
            AllVisibleRowIndices: [0, 1, 2],
            AllVisibleColumnIndices: [0, 2]);

        var result = TabularExportService.BuildExport(Headers, r => Data[r], selection, includeHeaders: true);

        Assert.Equal(2, result.DataRowCount);
        Assert.Equal(2, result.ColumnCount);
        Assert.Equal(["Id", "Role"], result.Rows[0]);
        Assert.Equal(["1", "Admin"], result.Rows[1]);
        Assert.Equal(["3", "Editor"], result.Rows[2]);
    }

    [Fact]
    public void BuildExport_SelectedColumns_RespectsVisibleRowsAndNoHeaders()
    {
        var selection = new TabularExportSelection(
            TabularExportScope.SelectedColumns,
            SelectedRowIndices: [1],
            SelectedColumnIndices: [3, 1],
            AllVisibleRowIndices: [0, 2],
            AllVisibleColumnIndices: [0, 1, 2, 3]);

        var result = TabularExportService.BuildExport(Headers, r => Data[r], selection, includeHeaders: false);

        Assert.Equal(2, result.DataRowCount);
        Assert.Equal(2, result.ColumnCount);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(["Alice", "Hanoi"], result.Rows[0]);
        Assert.Equal(["Carol, Jr.", "Danang"], result.Rows[1]);
    }

    [Fact]
    public void BuildExport_EmptySelection_ReturnsEmptyResult()
    {
        var selection = new TabularExportSelection(
            TabularExportScope.SelectedCells,
            SelectedRowIndices: [],
            SelectedColumnIndices: [],
            AllVisibleRowIndices: [0, 1, 2],
            AllVisibleColumnIndices: [0, 1, 2, 3]);

        var result = TabularExportService.BuildExport(Headers, r => Data[r], selection, includeHeaders: true);

        Assert.Empty(result.Rows);
        Assert.Equal(0, result.DataRowCount);
        Assert.Equal(0, result.ColumnCount);
    }

    [Fact]
    public void FormatDelimited_QuotesSpecialFields()
    {
        IReadOnlyList<IReadOnlyList<string>> rows =
        [
            ["Name", "Note"],
            ["Carol, Jr.", "He said \"hi\""]
        ];

        string csv = TabularExportService.FormatDelimited(rows, ',');
        Assert.Equal($"Name,Note{Environment.NewLine}\"Carol, Jr.\",\"He said \"\"hi\"\"\"", csv);

        string tsv = TabularExportService.FormatDelimited(rows, '\t');
        Assert.Equal($"Name\tNote{Environment.NewLine}Carol, Jr.\t\"He said \"\"hi\"\"\"", tsv);
    }

    [Theory]
    [InlineData("out.xlsx", TabularExportFormat.Csv, TabularExportFormat.Xlsx)]
    [InlineData("out.TSV", TabularExportFormat.Csv, TabularExportFormat.Tsv)]
    [InlineData("out.txt", TabularExportFormat.Xlsx, TabularExportFormat.Tsv)]
    [InlineData("out.csv", TabularExportFormat.Xlsx, TabularExportFormat.Csv)]
    [InlineData("out.dat", TabularExportFormat.Tsv, TabularExportFormat.Tsv)]
    public void ResolveFormatFromPath_DetectsByExtension(
        string path,
        TabularExportFormat fallback,
        TabularExportFormat expected)
    {
        Assert.Equal(expected, TabularExportService.ResolveFormatFromPath(path, fallback));
    }

    [Fact]
    public void SanitizeSheetName_RemovesInvalidCharsAndTruncates()
    {
        Assert.Equal("Sheet1", XlsxWorkbookWriter.SanitizeSheetName("   "));
        Assert.Equal("A_B_C_D", XlsxWorkbookWriter.SanitizeSheetName("A/B\\C?D"));
        string longName = new('X', 50);
        Assert.Equal(31, XlsxWorkbookWriter.SanitizeSheetName(longName).Length);
    }

    [Fact]
    public async Task XlsxWorkbookWriter_RoundTripsWithReader()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"tfv_xlsx_export_{Guid.NewGuid():N}");
        string filePath = Path.Combine(tempDir, "export.xlsx");

        try
        {
            IReadOnlyList<IReadOnlyList<string>> rows =
            [
                ["Id", "Note"],
                ["1", "  padded & <special>  "],
                ["2", "clean\u0007text"]
            ];

            XlsxWorkbookWriter.WriteSingleSheet(filePath, "Export/Data", rows);

            var reader = new XlsxWorkbookReader();
            var workbook = await reader.ReadAsync(filePath);

            Assert.Single(workbook.Sheets);
            var sheet = workbook.Sheets[0];
            Assert.Equal("Export_Data", sheet.Name);
            Assert.Equal(3, sheet.Rows.Count);
            Assert.Equal(["Id", "Note"], sheet.Rows[0]);
            Assert.Equal(["1", "  padded & <special>  "], sheet.Rows[1]);
            Assert.Equal(["2", "cleantext"], sheet.Rows[2]);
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
