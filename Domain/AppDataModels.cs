namespace TinyFileViewer.Domain;

public sealed record RecentDocumentEntry(
    string FilePath,
    FileKind Kind,
    DateTimeOffset LastOpenedUtc);

public enum PinnedSortMode
{
    Default = 0,
    TypeAsc = 1,
    TypeDesc = 2
}

public sealed class PinnedDocumentGroup
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Pinned Group";
    public bool IsPublic { get; set; }
    public string? SharedFromGroupId { get; set; }
    public PinnedSortMode SortMode { get; set; } = PinnedSortMode.Default;
    public List<string> FilePaths { get; set; } = [];
    public Dictionary<string, string> FileHighlightColors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class Workspace
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Default Workspace";
    public List<PinnedDocumentGroup> PinnedGroups { get; set; } = [];
}

public readonly record struct CsvCellCoord(int RowIndex, int ColumnIndex);

public readonly record struct CsvColoredCell(int RowIndex, int ColumnIndex, string ColorHex);

public sealed class CsvHighlightData
{
    public List<int> HighlightedRows { get; set; } = [];
    public List<CsvCellCoord> HighlightedCells { get; set; } = [];
    public Dictionary<int, string> HighlightedRowColors { get; set; } = [];
    public List<CsvColoredCell> HighlightedCellColors { get; set; } = [];
}

public sealed class MarkdownHighlightData
{
    public List<int> HighlightedLines { get; set; } = [];
    public List<int> HighlightedBlocks { get; set; } = [];
    public Dictionary<int, string> HighlightedLineColors { get; set; } = [];
    public Dictionary<int, string> HighlightedBlockColors { get; set; } = [];
}

public sealed class AppDataState
{
    public List<RecentDocumentEntry> RecentDocuments { get; set; } = [];
    public List<Workspace> Workspaces { get; set; } = [];
    public string? ActiveWorkspaceId { get; set; }
    public List<PinnedDocumentGroup> PinnedGroups { get; set; } = [];
    public Dictionary<string, CsvHighlightData> CsvHighlights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Dictionary<string, CsvHighlightData>> XlsxHighlights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, MarkdownHighlightData> MarkdownHighlights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
