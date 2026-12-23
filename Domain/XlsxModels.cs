namespace TinyFileViewer.Domain;

/// <summary>
/// Parsed worksheet data from an XLSX workbook.
/// </summary>
public sealed record XlsxSheetData(
    string Name,
    IReadOnlyList<string[]> Rows,
    int ColumnCount);

/// <summary>
/// Parsed XLSX workbook containing one or more worksheets.
/// </summary>
public sealed record XlsxWorkbookData(
    string FilePath,
    IReadOnlyList<XlsxSheetData> Sheets);
