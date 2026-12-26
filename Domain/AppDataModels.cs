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
    public List<HighlightColorPreset> CustomColorPalette { get; set; } = [];
    public List<Checklist> Checklists { get; set; } = [];
}

public sealed class Workspace
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Default Workspace";
    public List<PinnedDocumentGroup> PinnedGroups { get; set; } = [];
    public List<string> SharedGroupIds { get; set; } = [];
    public List<HighlightColorPreset> ColorPalette { get; set; } = [];
    public List<Checklist> Checklists { get; set; } = [];
    public string? DefaultChecklistId { get; set; }
}

public readonly record struct CsvCellCoord(int RowIndex, int ColumnIndex);

public readonly record struct CsvColoredCell(int RowIndex, int ColumnIndex, string ColorHex);

public sealed class CsvHighlightData
{
    public List<int> HighlightedRows { get; set; } = [];
    public List<int> HighlightedColumns { get; set; } = [];
    public List<CsvCellCoord> HighlightedCells { get; set; } = [];
    public Dictionary<int, string> HighlightedRowColors { get; set; } = [];
    public Dictionary<int, string> HighlightedColumnColors { get; set; } = [];
    public List<CsvColoredCell> HighlightedCellColors { get; set; } = [];
}

public sealed class MarkdownHighlightData
{
    public List<int> HighlightedLines { get; set; } = [];
    public List<int> HighlightedBlocks { get; set; } = [];
    public Dictionary<int, string> HighlightedLineColors { get; set; } = [];
    public Dictionary<int, string> HighlightedBlockColors { get; set; } = [];
}

public sealed class TabularViewConfig
{
    public List<int> HiddenColumns { get; set; } = [];
    public List<int> ExcludedColumns { get; set; } = [];
    public List<string> HiddenSheets { get; set; } = [];
    public List<string> ExcludedSheets { get; set; } = [];
    public bool AutoHideEmptyColumns { get; set; } = true;
    public int? StartRow { get; set; }
    public int? EndRow { get; set; }
    public int? StartColumn { get; set; }
    public int? EndColumn { get; set; }
}

public sealed class AppDataState
{
    public List<RecentDocumentEntry> RecentDocuments { get; set; } = [];
    public List<Workspace> Workspaces { get; set; } = [];
    public string? ActiveWorkspaceId { get; set; }
    public List<PinnedDocumentGroup> PinnedGroups { get; set; } = [];
    public List<PinnedDocumentGroup> SharedGroups { get; set; } = [];
    public Dictionary<string, CsvHighlightData> CsvHighlights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Dictionary<string, CsvHighlightData>> XlsxHighlights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, MarkdownHighlightData> MarkdownHighlights { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, TabularViewConfig> CsvViewConfigs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Dictionary<string, TabularViewConfig>> XlsxViewConfigs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, TextAttentionConfig> TextAttentionConfigs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
