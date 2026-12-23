using System.IO;
using System.IO.Compression;
using System.Text;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Tests;

public class XlsxWorkbookReaderTests : IDisposable
{
    private readonly string _tempDir;

    public XlsxWorkbookReaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewer_XlsxTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, true);
        }
    }

    [Fact]
    public void FileTypeDetector_DetectsXlsxExtension()
    {
        var detector = new FileTypeDetector();
        Assert.Equal(FileKind.Xlsx, detector.Detect(@"C:\data\quarterly_report.xlsx"));
        Assert.Equal(FileKind.Xlsx, detector.Detect(@"C:\data\QUARTERLY.XLSX"));
    }

    [Fact]
    public async Task ReadAsync_ReadsMultiSheetWorkbookWithSharedAndInlineStrings()
    {
        string xlsxPath = Path.Combine(_tempDir, "sample.xlsx");
        CreateSampleXlsx(xlsxPath);

        var reader = new XlsxWorkbookReader();
        var workbook = await reader.ReadAsync(xlsxPath);

        Assert.Equal(2, workbook.Sheets.Count);

        var summary = workbook.Sheets[0];
        Assert.Equal("Summary", summary.Name);
        Assert.Equal(3, summary.ColumnCount);
        Assert.Equal(2, summary.Rows.Count);
        Assert.Equal(["Name", "Score", "Active"], summary.Rows[0]);
        Assert.Equal(["Alice", "98.5", "TRUE"], summary.Rows[1]);

        var sparse = workbook.Sheets[1];
        Assert.Equal("Sparse", sparse.Name);
        Assert.Equal(3, sparse.ColumnCount);
        Assert.Single(sparse.Rows);
        Assert.Equal([string.Empty, string.Empty, "Inline C1"], sparse.Rows[0]);
    }

    [Theory]
    [InlineData("A1", 0)]
    [InlineData("C2", 2)]
    [InlineData("Z10", 25)]
    [InlineData("AA1", 26)]
    public void ParseColumnIndex_ResolvesExcelLetters(string cellRef, int expectedIndex)
    {
        Assert.Equal(expectedIndex, XlsxWorkbookReader.ParseColumnIndex(cellRef));
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(2, "C")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    public void FormatColumnLetters_FormatsZeroBasedIndex(int index, string expected)
    {
        Assert.Equal(expected, XlsxWorkbookReader.FormatColumnLetters(index));
    }

    private static void CreateSampleXlsx(string path)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

        WriteEntry(zip, "xl/workbook.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"
                      xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <sheets>
                <sheet name="Summary" sheetId="1" r:id="rId1"/>
                <sheet name="Sparse" sheetId="2" r:id="rId2"/>
              </sheets>
            </workbook>
            """);

        WriteEntry(zip, "xl/_rels/workbook.xml.rels", """
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
              <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="/xl/worksheets/sheet2.xml"/>
            </Relationships>
            """);

        WriteEntry(zip, "xl/sharedStrings.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" count="4" uniqueCount="4">
              <si><t>Name</t></si>
              <si><t>Score</t></si>
              <si><t>Active</t></si>
              <si><r><t>Ali</t></r><r><t>ce</t></r></si>
            </sst>
            """);

        WriteEntry(zip, "xl/worksheets/sheet1.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="A1" t="s"><v>0</v></c>
                  <c r="B1" t="s"><v>1</v></c>
                  <c r="C1" t="s"><v>2</v></c>
                </row>
                <row r="2">
                  <c r="A2" t="s"><v>3</v></c>
                  <c r="B2"><v>98.5</v></c>
                  <c r="C2" t="b"><v>1</v></c>
                </row>
              </sheetData>
            </worksheet>
            """);

        WriteEntry(zip, "xl/worksheets/sheet2.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
              <sheetData>
                <row r="1">
                  <c r="C1" t="inlineStr"><is><t>Inline C1</t></is></c>
                </row>
              </sheetData>
            </worksheet>
            """);
    }

    private static void WriteEntry(ZipArchive zip, string entryName, string content)
    {
        var entry = zip.CreateEntry(entryName);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, Encoding.UTF8);
        writer.Write(content.Trim());
    }
}
