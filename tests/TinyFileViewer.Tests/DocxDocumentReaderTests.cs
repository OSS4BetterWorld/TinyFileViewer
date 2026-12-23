using System.IO;
using System.IO.Compression;
using System.Text;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Tests;

public class DocxDocumentReaderTests : IDisposable
{
    private readonly string _tempDir;

    public DocxDocumentReaderTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewer_DocxTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, true);
        }
    }

    [Theory]
    [InlineData("report.docx", FileKind.Docx)]
    [InlineData("index.html", FileKind.Html)]
    [InlineData("page.HTM", FileKind.Html)]
    [InlineData("manual.pdf", FileKind.Pdf)]
    public void FileTypeDetector_DetectsDocxHtmlAndPdf(string fileName, FileKind expected)
    {
        var detector = new FileTypeDetector();
        Assert.Equal(expected, detector.Detect(Path.Combine(_tempDir, fileName)));
    }

    [Fact]
    public async Task ReadAsync_ParsesHeadingsFormattedRunsHyperlinksListsAndTables()
    {
        string docxPath = Path.Combine(_tempDir, "sample.docx");
        CreateSampleDocx(docxPath);

        var reader = new DocxDocumentReader();
        var doc = await reader.ReadAsync(docxPath);

        Assert.Equal(4, doc.Blocks.Count);

        var heading = Assert.IsType<DocxParagraphBlock>(doc.Blocks[0]);
        Assert.Equal(1, heading.HeadingLevel);
        Assert.Equal("Project Overview", heading.Runs[0].Text);

        var bodyPara = Assert.IsType<DocxParagraphBlock>(doc.Blocks[1]);
        Assert.Equal(0, bodyPara.HeadingLevel);
        Assert.True(bodyPara.Runs[0].IsBold);
        Assert.Equal("Bold", bodyPara.Runs[0].Text);
        Assert.Equal("https://example.com", bodyPara.Runs[1].HyperlinkUrl);

        var listItem = Assert.IsType<DocxParagraphBlock>(doc.Blocks[2]);
        Assert.True(listItem.IsListItem);
        Assert.Equal("First item", listItem.Runs[0].Text);

        var table = Assert.IsType<DocxTableBlock>(doc.Blocks[3]);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("Col A", table.Rows[0][0][0].Runs[0].Text);
        Assert.Equal("Val B", table.Rows[1][1][0].Runs[0].Text);
    }

    private static void CreateSampleDocx(string path)
    {
        using var fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);

        WriteEntry(zip, "word/_rels/document.xml.rels", """
            <?xml version="1.0" encoding="UTF-8"?>
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://example.com" TargetMode="External"/>
            </Relationships>
            """);

        WriteEntry(zip, "word/document.xml", """
            <?xml version="1.0" encoding="UTF-8"?>
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"
                        xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <w:body>
                <w:p>
                  <w:pPr><w:pStyle w:val="Heading1"/></w:pPr>
                  <w:r><w:t>Project Overview</w:t></w:r>
                </w:p>
                <w:p>
                  <w:r><w:rPr><w:b/></w:rPr><w:t>Bold</w:t></w:r>
                  <w:hyperlink r:id="rId1"><w:r><w:t>Link</w:t></w:r></w:hyperlink>
                </w:p>
                <w:p>
                  <w:pPr><w:numPr><w:ilvl w:val="0"/><w:numId w:val="1"/></w:numPr></w:pPr>
                  <w:r><w:t>First item</w:t></w:r>
                </w:p>
                <w:tbl>
                  <w:tr>
                    <w:tc><w:p><w:r><w:t>Col A</w:t></w:r></w:p></w:tc>
                    <w:tc><w:p><w:r><w:t>Col B</w:t></w:r></w:p></w:tc>
                  </w:tr>
                  <w:tr>
                    <w:tc><w:p><w:r><w:t>Val A</w:t></w:r></w:p></w:tc>
                    <w:tc><w:p><w:r><w:t>Val B</w:t></w:r></w:p></w:tc>
                  </w:tr>
                </w:tbl>
              </w:body>
            </w:document>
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
