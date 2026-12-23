using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Reads Word (.docx) Open XML documents using built-in ZIP and XML APIs.
/// </summary>
public sealed class DocxDocumentReader : IDocxDocumentReader
{
    public Task<DocxDocumentData> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        }

        return Task.Run(() => ReadDocument(filePath, cancellationToken), cancellationToken);
    }

    private static DocxDocumentData ReadDocument(string filePath, CancellationToken cancellationToken)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

        var docEntry = archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName.TrimStart('/').Replace('\\', '/'), "word/document.xml", StringComparison.OrdinalIgnoreCase));

        if (docEntry is null)
        {
            throw new InvalidDataException("Missing word/document.xml in DOCX archive.");
        }

        var hyperlinks = ReadHyperlinkRelationships(archive);

        using var docStream = docEntry.Open();
        var xDoc = XDocument.Load(docStream);
        var body = xDoc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "body");
        if (body is null)
        {
            return new DocxDocumentData(filePath, [], 0, 0);
        }

        var blocks = new List<DocxBlock>();
        int paragraphCount = 0;
        int wordCount = 0;

        foreach (var child in body.Elements())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (child.Name.LocalName == "p")
            {
                var p = ParseParagraph(child, hyperlinks);
                blocks.Add(p);
                paragraphCount++;
                wordCount += CountWords(p);
            }
            else if (child.Name.LocalName == "tbl")
            {
                var tbl = ParseTable(child, hyperlinks);
                blocks.Add(tbl);
                foreach (var row in tbl.Rows)
                {
                    foreach (var cell in row)
                    {
                        foreach (var cp in cell)
                        {
                            paragraphCount++;
                            wordCount += CountWords(cp);
                        }
                    }
                }
            }
        }

        return new DocxDocumentData(filePath, blocks, paragraphCount, wordCount);
    }

    private static Dictionary<string, string> ReadHyperlinkRelationships(ZipArchive archive)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        var relsEntry = archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName.TrimStart('/').Replace('\\', '/'), "word/_rels/document.xml.rels", StringComparison.OrdinalIgnoreCase));
        if (relsEntry is null) return map;

        using var stream = relsEntry.Open();
        var doc = XDocument.Load(stream);
        if (doc.Root is null) return map;

        foreach (var rel in doc.Root.Elements().Where(e => e.Name.LocalName == "Relationship"))
        {
            string? id = rel.Attribute("Id")?.Value;
            string? target = rel.Attribute("Target")?.Value;
            if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target))
            {
                map[id] = target;
            }
        }

        return map;
    }

    private static DocxParagraphBlock ParseParagraph(XElement pEl, IReadOnlyDictionary<string, string> hyperlinks)
    {
        var pPr = pEl.Elements().FirstOrDefault(e => e.Name.LocalName == "pPr");
        int headingLevel = 0;
        bool isListItem = false;

        if (pPr is not null)
        {
            string? styleVal = pPr.Elements().FirstOrDefault(e => e.Name.LocalName == "pStyle")
                ?.Attributes().FirstOrDefault(a => a.Name.LocalName == "val")?.Value;

            if (!string.IsNullOrEmpty(styleVal))
            {
                if (styleVal.Equals("Title", StringComparison.OrdinalIgnoreCase))
                {
                    headingLevel = 1;
                }
                else if (styleVal.Equals("Subtitle", StringComparison.OrdinalIgnoreCase))
                {
                    headingLevel = 2;
                }
                else if (styleVal.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) &&
                         int.TryParse(styleVal["Heading".Length..], out int lvl))
                {
                    headingLevel = Math.Clamp(lvl, 1, 6);
                }
            }

            isListItem = pPr.Elements().Any(e => e.Name.LocalName == "numPr");
        }

        var runs = new List<DocxRun>();
        foreach (var child in pEl.Elements())
        {
            if (child.Name.LocalName == "r")
            {
                AddRun(runs, child, hyperlinkUrl: null);
            }
            else if (child.Name.LocalName == "hyperlink")
            {
                string? rId = child.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
                string? url = rId is not null && hyperlinks.TryGetValue(rId, out string? target) ? target : null;
                foreach (var hRun in child.Elements().Where(e => e.Name.LocalName == "r"))
                {
                    AddRun(runs, hRun, url);
                }
            }
        }

        return new DocxParagraphBlock(runs, headingLevel, isListItem);
    }

    private static void AddRun(List<DocxRun> runs, XElement rEl, string? hyperlinkUrl)
    {
        var rPr = rEl.Elements().FirstOrDefault(e => e.Name.LocalName == "rPr");
        bool isBold = false;
        bool isItalic = false;
        bool isUnderline = false;
        bool isStrike = false;
        bool isMono = false;

        if (rPr is not null)
        {
            isBold = HasEnabledToggle(rPr, "b");
            isItalic = HasEnabledToggle(rPr, "i");
            isStrike = HasEnabledToggle(rPr, "strike");
            var uEl = rPr.Elements().FirstOrDefault(e => e.Name.LocalName == "u");
            if (uEl is not null)
            {
                string? uVal = uEl.Attributes().FirstOrDefault(a => a.Name.LocalName == "val")?.Value;
                isUnderline = !string.Equals(uVal, "none", StringComparison.OrdinalIgnoreCase);
            }

            var fontsEl = rPr.Elements().FirstOrDefault(e => e.Name.LocalName == "rFonts");
            string? fontName = fontsEl?.Attributes().FirstOrDefault(a => a.Name.LocalName == "ascii")?.Value;
            if (!string.IsNullOrEmpty(fontName) &&
                (fontName.Contains("Consolas", StringComparison.OrdinalIgnoreCase) ||
                 fontName.Contains("Courier", StringComparison.OrdinalIgnoreCase) ||
                 fontName.Contains("Mono", StringComparison.OrdinalIgnoreCase)))
            {
                isMono = true;
            }
        }

        var sb = new StringBuilder();
        foreach (var node in rEl.Elements())
        {
            switch (node.Name.LocalName)
            {
                case "t":
                    sb.Append(node.Value);
                    break;
                case "tab":
                    sb.Append('\t');
                    break;
                case "br":
                    sb.Append('\n');
                    break;
            }
        }

        if (sb.Length > 0)
        {
            runs.Add(new DocxRun(
                sb.ToString(),
                IsBold: isBold,
                IsItalic: isItalic,
                IsUnderline: isUnderline || hyperlinkUrl is not null,
                IsStrikethrough: isStrike,
                IsMonospace: isMono,
                HyperlinkUrl: hyperlinkUrl));
        }
    }

    private static bool HasEnabledToggle(XElement rPr, string localName)
    {
        var el = rPr.Elements().FirstOrDefault(e => e.Name.LocalName == localName);
        if (el is null) return false;
        string? val = el.Attributes().FirstOrDefault(a => a.Name.LocalName == "val")?.Value;
        return !string.Equals(val, "0", StringComparison.OrdinalIgnoreCase) &&
               !string.Equals(val, "false", StringComparison.OrdinalIgnoreCase);
    }

    private static DocxTableBlock ParseTable(XElement tblEl, IReadOnlyDictionary<string, string> hyperlinks)
    {
        var rows = new List<IReadOnlyList<IReadOnlyList<DocxParagraphBlock>>>();
        foreach (var tr in tblEl.Elements().Where(e => e.Name.LocalName == "tr"))
        {
            var rowCells = new List<IReadOnlyList<DocxParagraphBlock>>();
            foreach (var tc in tr.Elements().Where(e => e.Name.LocalName == "tc"))
            {
                var cellParagraphs = tc.Elements()
                    .Where(e => e.Name.LocalName == "p")
                    .Select(p => ParseParagraph(p, hyperlinks))
                    .ToList();
                rowCells.Add(cellParagraphs);
            }
            rows.Add(rowCells);
        }
        return new DocxTableBlock(rows);
    }

    private static int CountWords(DocxParagraphBlock p)
    {
        int count = 0;
        foreach (var run in p.Runs)
        {
            count += run.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        }
        return count;
    }
}
