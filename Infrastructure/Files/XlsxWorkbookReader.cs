using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Reads Office Open XML (.xlsx) workbooks using built-in ZIP and XML APIs.
/// </summary>
public sealed class XlsxWorkbookReader : IXlsxWorkbookReader
{
    public Task<XlsxWorkbookData> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        }

        return Task.Run(() => ReadWorkbook(filePath, cancellationToken), cancellationToken);
    }

    private static XlsxWorkbookData ReadWorkbook(string filePath, CancellationToken cancellationToken)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);

        var sharedStrings = ReadSharedStrings(archive);
        var sheetEntries = ResolveSheetEntries(archive);

        if (sheetEntries.Count == 0)
        {
            throw new InvalidDataException("No worksheets were found in this XLSX workbook.");
        }

        var sheets = new List<XlsxSheetData>(sheetEntries.Count);
        foreach (var (name, entry) in sheetEntries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sheets.Add(ReadWorksheet(name, entry, sharedStrings));
        }

        return new XlsxWorkbookData(filePath, sheets);
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive archive, string normalizedPath)
    {
        string target = normalizedPath.TrimStart('/').Replace('\\', '/');
        return archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName.TrimStart('/').Replace('\\', '/'), target, StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var result = new List<string>();
        var entry = FindEntry(archive, "xl/sharedStrings.xml");
        if (entry is null) return result;

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        if (doc.Root is null) return result;

        foreach (var si in doc.Root.Elements().Where(e => e.Name.LocalName == "si"))
        {
            string text = string.Concat(si.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value));
            result.Add(text);
        }

        return result;
    }

    private static List<(string Name, ZipArchiveEntry Entry)> ResolveSheetEntries(ZipArchive archive)
    {
        var resolved = new List<(string Name, ZipArchiveEntry Entry)>();
        var workbookEntry = FindEntry(archive, "xl/workbook.xml");
        var relsEntry = FindEntry(archive, "xl/_rels/workbook.xml.rels");

        if (workbookEntry is not null && relsEntry is not null)
        {
            var relMap = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var relStream = relsEntry.Open())
            {
                var relDoc = XDocument.Load(relStream);
                if (relDoc.Root is not null)
                {
                    foreach (var rel in relDoc.Root.Elements().Where(e => e.Name.LocalName == "Relationship"))
                    {
                        string? id = rel.Attribute("Id")?.Value;
                        string? target = rel.Attribute("Target")?.Value;
                        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(target))
                        {
                            relMap[id] = target;
                        }
                    }
                }
            }

            using var wbStream = workbookEntry.Open();
            var wbDoc = XDocument.Load(wbStream);
            var sheetsEl = wbDoc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "sheets");
            if (sheetsEl is not null)
            {
                foreach (var sheetEl in sheetsEl.Elements().Where(e => e.Name.LocalName == "sheet"))
                {
                    string name = sheetEl.Attribute("name")?.Value ?? $"Sheet {resolved.Count + 1}";
                    string? rId = sheetEl.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
                    if (rId is null || !relMap.TryGetValue(rId, out string? target)) continue;

                    string normalizedTarget = target.Replace('\\', '/').TrimStart('/');
                    if (!normalizedTarget.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
                    {
                        normalizedTarget = "xl/" + normalizedTarget;
                    }

                    var entry = FindEntry(archive, normalizedTarget);
                    if (entry is not null)
                    {
                        resolved.Add((name, entry));
                    }
                }
            }
        }

        if (resolved.Count == 0)
        {
            var fallbackEntries = archive.Entries
                .Where(e => e.FullName.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase) &&
                            e.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.FullName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            for (int i = 0; i < fallbackEntries.Count; i++)
            {
                resolved.Add(($"Sheet {i + 1}", fallbackEntries[i]));
            }
        }

        return resolved;
    }

    private static XlsxSheetData ReadWorksheet(string name, ZipArchiveEntry entry, IReadOnlyList<string> sharedStrings)
    {
        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        var sheetData = doc.Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "sheetData");
        if (sheetData is null)
        {
            return new XlsxSheetData(name, [], 0);
        }

        var rawRows = new List<Dictionary<int, string>>();
        int maxColCount = 0;

        foreach (var rowEl in sheetData.Elements().Where(e => e.Name.LocalName == "row"))
        {
            var rowCells = new Dictionary<int, string>();
            int nextColIndex = 0;

            foreach (var cellEl in rowEl.Elements().Where(e => e.Name.LocalName == "c"))
            {
                string? cellRef = cellEl.Attribute("r")?.Value;
                int colIndex = !string.IsNullOrEmpty(cellRef)
                    ? ParseColumnIndex(cellRef)
                    : nextColIndex;
                nextColIndex = colIndex + 1;

                if (colIndex + 1 > maxColCount)
                {
                    maxColCount = colIndex + 1;
                }

                string value = ExtractCellValue(cellEl, sharedStrings);
                if (!string.IsNullOrEmpty(value))
                {
                    rowCells[colIndex] = value;
                }
            }

            rawRows.Add(rowCells);
        }

        if (maxColCount == 0 && rawRows.Count > 0)
        {
            maxColCount = 1;
        }

        var denseRows = new List<string[]>(rawRows.Count);
        foreach (var rowCells in rawRows)
        {
            var row = new string[maxColCount];
            Array.Fill(row, string.Empty);
            foreach (var kvp in rowCells)
            {
                if (kvp.Key >= 0 && kvp.Key < maxColCount)
                {
                    row[kvp.Key] = kvp.Value;
                }
            }
            denseRows.Add(row);
        }

        return new XlsxSheetData(name, denseRows, maxColCount);
    }

    private static string ExtractCellValue(XElement cellEl, IReadOnlyList<string> sharedStrings)
    {
        string? cellType = cellEl.Attribute("t")?.Value;

        if (string.Equals(cellType, "inlineStr", StringComparison.Ordinal))
        {
            var isEl = cellEl.Elements().FirstOrDefault(e => e.Name.LocalName == "is");
            if (isEl is null) return string.Empty;
            return string.Concat(isEl.Descendants().Where(e => e.Name.LocalName == "t").Select(t => t.Value));
        }

        string? rawValue = cellEl.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value;
        if (rawValue is null) return string.Empty;

        if (string.Equals(cellType, "s", StringComparison.Ordinal))
        {
            return int.TryParse(rawValue, out int idx) && idx >= 0 && idx < sharedStrings.Count
                ? sharedStrings[idx]
                : rawValue;
        }

        if (string.Equals(cellType, "b", StringComparison.Ordinal))
        {
            return rawValue == "1" ? "TRUE" : rawValue == "0" ? "FALSE" : rawValue;
        }

        return rawValue;
    }

    public static int ParseColumnIndex(string cellReference)
    {
        int col = 0;
        foreach (char ch in cellReference)
        {
            if (char.IsLetter(ch))
            {
                col = (col * 26) + (char.ToUpperInvariant(ch) - 'A' + 1);
            }
            else
            {
                break;
            }
        }
        return Math.Max(0, col - 1);
    }

    public static string FormatColumnLetters(int zeroBasedIndex)
    {
        int n = zeroBasedIndex + 1;
        string result = string.Empty;
        while (n > 0)
        {
            int rem = (n - 1) % 26;
            result = (char)('A' + rem) + result;
            n = (n - 1) / 26;
        }
        return result;
    }
}
