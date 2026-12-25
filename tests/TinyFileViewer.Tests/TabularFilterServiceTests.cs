using System.IO;
using System.Text;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Infrastructure.Parsing;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Tests;

public sealed class TabularFilterServiceTests
{
    private static readonly string[] Headers = ["Id", "Name", "Role", "Email"];
    private static readonly string[][] Rows =
    [
        ["1", "Alice", "Admin", "alice@example.com"],
        ["2", "Bob", "User", "bob@corp.org"],
        ["3", "Charlie", "Admin", "charlie@example.com"],
        ["4", "Dana", "Guest", "dana@test.net"]
    ];

    [Fact]
    public void Evaluate_AllModeOrEmptyQuery_ReturnsUnfiltered()
    {
        var allMode = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "Admin", SearchFilterMode.All, TabularFilterTarget.Rows);
        Assert.Null(allMode.VisibleRowIndices);
        Assert.Null(allMode.VisibleColumnIndices);
        Assert.Equal(4, allMode.VisibleRowCount);
        Assert.Equal(4, allMode.VisibleColumnCount);

        var emptyQuery = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "", SearchFilterMode.IncludeOnly, TabularFilterTarget.Columns);
        Assert.Null(emptyQuery.VisibleRowIndices);
        Assert.Null(emptyQuery.VisibleColumnIndices);
    }

    [Fact]
    public void Evaluate_FilterRows_IncludeOnlyAndExcludeOnly()
    {
        var include = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "admin", SearchFilterMode.IncludeOnly, TabularFilterTarget.Rows);
        Assert.Equal([0, 2], include.VisibleRowIndices);
        Assert.Null(include.VisibleColumnIndices);
        Assert.Equal(2, include.VisibleRowCount);
        Assert.Equal(4, include.VisibleColumnCount);

        var exclude = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "admin", SearchFilterMode.ExcludeOnly, TabularFilterTarget.Rows);
        Assert.Equal([1, 3], exclude.VisibleRowIndices);
        Assert.Null(exclude.VisibleColumnIndices);
        Assert.Equal(2, exclude.VisibleRowCount);
    }

    [Fact]
    public void Evaluate_FilterColumns_MatchesHeadersAndCells()
    {
        // "example.com" only appears in Email column (index 3)
        var includeCell = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "example.com", SearchFilterMode.IncludeOnly, TabularFilterTarget.Columns);
        Assert.Null(includeCell.VisibleRowIndices);
        Assert.Equal([3], includeCell.VisibleColumnIndices);

        var excludeCell = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "example.com", SearchFilterMode.ExcludeOnly, TabularFilterTarget.Columns);
        Assert.Equal([0, 1, 2], excludeCell.VisibleColumnIndices);

        // "Role" matches header of column index 2
        var includeHeader = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "role", SearchFilterMode.IncludeOnly, TabularFilterTarget.Columns);
        Assert.Equal([2], includeHeader.VisibleColumnIndices);

        // Case-sensitive miss
        var caseMiss = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r], "role", SearchFilterMode.IncludeOnly, TabularFilterTarget.Columns, StringComparison.Ordinal);
        Assert.Empty(caseMiss.VisibleColumnIndices!);
    }

    [Fact]
    public async Task VirtualizingCsvRowList_MapsFilteredRowIndicesAndPreservesRowNumbers()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerFilterTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string path = Path.Combine(tempDir, "sample.csv");
            await File.WriteAllLinesAsync(path,
            [
                "Id,Name,Role",
                "1,Alice,Admin",
                "2,Bob,User",
                "3,Charlie,Admin"
            ], Encoding.UTF8);

            var textSource = await PagedTextFileSource.OpenAsync(path);
            using var csv = new VirtualizedCsvSource(textSource, new Rfc4180CsvParser());

            var filter = TabularFilterService.Evaluate(
                csv.Headers, csv.DataRowCount, csv.ColumnCount, csv.GetRow,
                "Admin", SearchFilterMode.IncludeOnly, TabularFilterTarget.Rows);

            var filteredList = new VirtualizingCsvRowList(csv, filter.VisibleRowIndices);
            Assert.Equal(2, filteredList.Count);
            Assert.Equal(0, filteredList[0].RowIndex);
            Assert.Equal(1, filteredList[0].RowNumber);
            Assert.Equal("Alice", filteredList[0][1]);
            Assert.Equal(2, filteredList[1].RowIndex);
            Assert.Equal(3, filteredList[1].RowNumber);
            Assert.Equal("Charlie", filteredList[1][1]);
            Assert.Equal(1, filteredList.IndexOfRowIndex(2));
            Assert.True(filteredList.IndexOfRowIndex(1) < 0);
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
    public void Evaluate_MultiTerms_Rows_OrAndLogic()
    {
        // OR: Admin or Guest -> rows 0, 2, 3
        var orInclude = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r],
            ["Admin", "Guest"], SearchFilterMode.IncludeOnly, TabularFilterTarget.Rows, SearchMatchLogic.Any);
        Assert.Equal([0, 2, 3], orInclude.VisibleRowIndices!);

        // AND across columns: Alice + Admin -> only row 0
        var andInclude = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r],
            ["Alice", "Admin"], SearchFilterMode.IncludeOnly, TabularFilterTarget.Rows, SearchMatchLogic.All);
        Assert.Equal([0], andInclude.VisibleRowIndices!);

        // AND exclude: hide rows with both Charlie and example.com -> rows 0, 1, 3 remain
        var andExclude = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r],
            ["Charlie", "example.com"], SearchFilterMode.ExcludeOnly, TabularFilterTarget.Rows, SearchMatchLogic.All);
        Assert.Equal([0, 1, 3], andExclude.VisibleRowIndices!);
    }

    [Fact]
    public void Evaluate_MultiTerms_Columns_OrAndLogic()
    {
        // OR: Name header or example.com cell -> cols 1, 3
        var orCols = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r],
            ["Name", "example.com"], SearchFilterMode.IncludeOnly, TabularFilterTarget.Columns, SearchMatchLogic.Any);
        Assert.Equal([1, 3], orCols.VisibleColumnIndices!);

        // AND: both "Email" (header) and "corp.org" (cell) -> only col 3
        var andCols = TabularFilterService.Evaluate(
            Headers, Rows.Length, Headers.Length, r => Rows[r],
            ["Email", "corp.org"], SearchFilterMode.IncludeOnly, TabularFilterTarget.Columns, SearchMatchLogic.All);
        Assert.Equal([3], andCols.VisibleColumnIndices!);
    }
}
