using System.IO;
using System.Text;
using TinyFileViewer.Infrastructure.Files;
using TinyFileViewer.Infrastructure.Parsing;
using TinyFileViewer.Presentation.Virtualization;

namespace TinyFileViewer.Tests;

public class CsvViewerTests : IDisposable
{
    private readonly string _tempDir;

    public CsvViewerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerCsvTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void Parser_HandlesQuotesEscapesAndDelimiterDetection()
    {
        var parser = new Rfc4180CsvParser();
        Assert.Equal(';', parser.DetectDelimiter("id;name;note"));
        Assert.Equal('\t', parser.DetectDelimiter("id\tname\tnote"));
        Assert.Equal(',', parser.DetectDelimiter("id,name,\"a;b\""));

        var fields = parser.ParseLine("1,\"Doe, Jane\",\"He said \"\"Hi\"\"\"", ',');
        Assert.Equal(["1", "Doe, Jane", "He said \"Hi\""], fields);

        string formatted = parser.FormatRows([fields], ',');
        Assert.Equal("1,\"Doe, Jane\",\"He said \"\"Hi\"\"\"", formatted);
    }

    [Fact]
    public async Task VirtualizedCsvSource_ReadsHeadersRowsAndFormatsSelection()
    {
        string path = Path.Combine(_tempDir, "data.csv");
        await File.WriteAllLinesAsync(path,
        [
            "Id,Name,Role",
            "1,Alice,Admin",
            "2,\"Bob, Jr.\",User",
            "3,Charlie,Guest"
        ], Encoding.UTF8);

        var parser = new Rfc4180CsvParser();
        var textSource = await PagedTextFileSource.OpenAsync(path);
        using var csv = new VirtualizedCsvSource(textSource, parser);

        Assert.Equal(3, csv.DataRowCount);
        Assert.Equal(["Id", "Name", "Role"], csv.Headers);

        var virtualRows = new VirtualizingCsvRowList(csv);
        Assert.Equal(3, virtualRows.Count);
        Assert.Equal("Bob, Jr.", virtualRows[1][1]);
        Assert.Equal(2, virtualRows[1].RowNumber);

        string selectedCsv = csv.FormatSelection([0, 2], includeHeaders: true);
        string expected = string.Join(Environment.NewLine, "Id,Name,Role", "1,Alice,Admin", "3,Charlie,Guest");
        Assert.Equal(expected, selectedCsv);
    }

    [Fact]
    public async Task VirtualizedCsvSource_PreservesMultilineQuotedCellsAndHeaders()
    {
        string path = Path.Combine(_tempDir, "multiline.csv");
        string content = string.Join("\n",
            "Id,\"Full",
            "Name\",Notes",
            "1,Alice,\"Line 1",
            "",
            "Line 3\"",
            "2,\"Bob \"\"Jr.\"\"\",\"First",
            "Second\"",
            "3,Charlie,Single");
        await File.WriteAllTextAsync(path, content, Encoding.UTF8);

        var parser = new Rfc4180CsvParser();
        var textSource = await PagedTextFileSource.OpenAsync(path);
        using var csv = new VirtualizedCsvSource(textSource, parser);

        Assert.Equal(["Id", "Full\nName", "Notes"], csv.Headers);
        Assert.Equal(3, csv.DataRowCount);

        Assert.Equal(["1", "Alice", "Line 1\n\nLine 3"], csv.GetRow(0));
        Assert.Equal(["2", "Bob \"Jr.\"", "First\nSecond"], csv.GetRow(1));
        Assert.Equal(["3", "Charlie", "Single"], csv.GetRow(2));

        var virtualRows = new VirtualizingCsvRowList(csv);
        Assert.Equal(3, virtualRows.Count);
        Assert.Equal("Line 1\n\nLine 3", virtualRows[0][2]);
        Assert.Equal("First\nSecond", virtualRows[1][2]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
