using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Writes minimal valid Office Open XML (.xlsx) single- or multi-sheet workbooks using built-in ZIP and XML APIs.
/// Uses inline strings (t="inlineStr") so no sharedStrings table is needed and XlsxWorkbookReader round-trips cleanly.
/// </summary>
public static class XlsxWorkbookWriter
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly XNamespace ContentTypesNs = "http://schemas.openxmlformats.org/package/2006/content-types";
    private static readonly XNamespace XmlNs = XNamespace.Xml;

    public static void WriteSingleSheet(
        string filePath,
        string? sheetName,
        IReadOnlyList<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var normalizedRows = new List<string[]>(rows.Count);
        int maxCols = 0;
        foreach (var r in rows)
        {
            string[] copy = r is string[] arr ? arr : [.. r];
            if (copy.Length > maxCols) maxCols = copy.Length;
            normalizedRows.Add(copy);
        }

        WriteWorkbook(filePath, [new XlsxSheetData(SanitizeSheetName(sheetName), normalizedRows, maxCols)]);
    }

    public static void WriteWorkbook(
        string filePath,
        IReadOnlyList<XlsxSheetData> sheets)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        }

        ArgumentNullException.ThrowIfNull(sheets);
        if (sheets.Count == 0)
        {
            throw new InvalidOperationException("Cannot write an XLSX workbook with zero sheets.");
        }

        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var safeNames = new string[sheets.Count];
        for (int i = 0; i < sheets.Count; i++)
        {
            string baseName = SanitizeSheetName(sheets[i].Name);
            string candidate = baseName;
            int suffix = 2;
            while (!usedNames.Add(candidate))
            {
                string tag = $"_{suffix++}";
                int maxLen = Math.Max(1, 31 - tag.Length);
                candidate = (baseName.Length > maxLen ? baseName[..maxLen] : baseName) + tag;
            }
            safeNames[i] = candidate;
        }

        using var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: false);

        WriteXmlEntry(archive, "[Content_Types].xml", BuildContentTypes(sheets.Count));
        WriteXmlEntry(archive, "_rels/.rels", BuildPackageRels());
        WriteXmlEntry(archive, "xl/workbook.xml", BuildWorkbook(safeNames));
        WriteXmlEntry(archive, "xl/_rels/workbook.xml.rels", BuildWorkbookRels(sheets.Count));

        for (int i = 0; i < sheets.Count; i++)
        {
            WriteXmlEntry(archive, $"xl/worksheets/sheet{i + 1}.xml", BuildWorksheet(sheets[i].Rows));
        }
    }

    public static string SanitizeSheetName(string? sheetName)
    {
        if (string.IsNullOrWhiteSpace(sheetName))
        {
            return "Sheet1";
        }

        var invalid = new HashSet<char>(['\\', '/', '?', '*', '[', ']', ':']);
        var sb = new StringBuilder(Math.Min(sheetName.Length, 31));
        foreach (char ch in sheetName)
        {
            if (invalid.Contains(ch) || char.IsControl(ch))
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(ch);
            }

            if (sb.Length == 31)
            {
                break;
            }
        }

        string cleaned = sb.ToString().Trim('\'', ' ');
        return string.IsNullOrEmpty(cleaned) ? "Sheet1" : cleaned;
    }

    private static XDocument BuildContentTypes(int sheetCount)
    {
        var typesEl = new XElement(ContentTypesNs + "Types",
            new XElement(ContentTypesNs + "Default",
                new XAttribute("Extension", "rels"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
            new XElement(ContentTypesNs + "Default",
                new XAttribute("Extension", "xml"),
                new XAttribute("ContentType", "application/xml")),
            new XElement(ContentTypesNs + "Override",
                new XAttribute("PartName", "/xl/workbook.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")));

        for (int i = 1; i <= sheetCount; i++)
        {
            typesEl.Add(new XElement(ContentTypesNs + "Override",
                new XAttribute("PartName", $"/xl/worksheets/sheet{i}.xml"),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
        }

        return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), typesEl);
    }

    private static XDocument BuildPackageRels() =>
        new(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(PackageRelNs + "Relationships",
                new XElement(PackageRelNs + "Relationship",
                    new XAttribute("Id", "rId1"),
                    new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"),
                    new XAttribute("Target", "xl/workbook.xml"))));

    private static XDocument BuildWorkbook(IReadOnlyList<string> safeSheetNames)
    {
        var sheetsEl = new XElement(MainNs + "sheets");
        for (int i = 0; i < safeSheetNames.Count; i++)
        {
            int sheetNum = i + 1;
            sheetsEl.Add(new XElement(MainNs + "sheet",
                new XAttribute("name", safeSheetNames[i]),
                new XAttribute("sheetId", sheetNum.ToString()),
                new XAttribute(RelNs + "id", $"rId{sheetNum}")));
        }

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "workbook",
                new XAttribute(XNamespace.Xmlns + "r", RelNs.NamespaceName),
                sheetsEl));
    }

    private static XDocument BuildWorkbookRels(int sheetCount)
    {
        var relsEl = new XElement(PackageRelNs + "Relationships");
        for (int i = 1; i <= sheetCount; i++)
        {
            relsEl.Add(new XElement(PackageRelNs + "Relationship",
                new XAttribute("Id", $"rId{i}"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                new XAttribute("Target", $"worksheets/sheet{i}.xml")));
        }

        return new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), relsEl);
    }

    private static XDocument BuildWorksheet(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var sheetData = new XElement(MainNs + "sheetData");

        for (int r = 0; r < rows.Count; r++)
        {
            int oneBasedRow = r + 1;
            var rowEl = new XElement(MainNs + "row", new XAttribute("r", oneBasedRow));
            IReadOnlyList<string> row = rows[r];

            for (int c = 0; c < row.Count; c++)
            {
                string sanitized = StripInvalidXmlChars(row[c]);
                string cellRef = $"{XlsxWorkbookReader.FormatColumnLetters(c)}{oneBasedRow}";
                var tEl = new XElement(MainNs + "t", sanitized);
                if (sanitized.Length > 0 && (char.IsWhiteSpace(sanitized[0]) || char.IsWhiteSpace(sanitized[^1])))
                {
                    tEl.SetAttributeValue(XmlNs + "space", "preserve");
                }

                rowEl.Add(
                    new XElement(MainNs + "c",
                        new XAttribute("r", cellRef),
                        new XAttribute("t", "inlineStr"),
                        new XElement(MainNs + "is", tEl)));
            }

            sheetData.Add(rowEl);
        }

        return new XDocument(
            new XDeclaration("1.0", "UTF-8", "yes"),
            new XElement(MainNs + "worksheet", sheetData));
    }

    private static void WriteXmlEntry(ZipArchive archive, string entryPath, XDocument document)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var entryStream = entry.Open();
        using var writer = new StreamWriter(entryStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        document.Save(writer, SaveOptions.DisableFormatting);
    }

    private static string StripInvalidXmlChars(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        StringBuilder? sb = null;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            bool isValid = ch == 0x9 || ch == 0xA || ch == 0xD ||
                           (ch >= 0x20 && ch <= 0xD7FF) ||
                           (ch >= 0xE000 && ch <= 0xFFFD);
            if (!isValid)
            {
                sb ??= new StringBuilder(text, 0, i, text.Length);
                continue;
            }

            sb?.Append(ch);
        }

        return sb is null ? text : sb.ToString();
    }
}
