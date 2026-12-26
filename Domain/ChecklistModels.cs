namespace TinyFileViewer.Domain;

public sealed class ChecklistItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Text { get; set; } = string.Empty;
    public bool DoneStatus { get; set; }
    public string? SourceItemId { get; set; }
}

public enum ChecklistViewMode
{
    List = 0,
    Columns = 1
}

public sealed class Checklist
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Checklist";
    public List<ChecklistItem> Items { get; set; } = [];
    public string? SourceWorkspaceChecklistId { get; set; }
    public ChecklistViewMode ViewMode { get; set; } = ChecklistViewMode.List;
    public int ColumnCount { get; set; } = 2;
    public bool AutoSwitchToColumns { get; set; } = true;
}

public readonly record struct ChecklistProgress(int DoneCount, int TotalCount)
{
    public bool IsComplete => TotalCount > 0 && DoneCount >= TotalCount;
    public double Ratio => TotalCount == 0 ? 0.0 : (double)DoneCount / TotalCount;
    public string Summary => $"{DoneCount}/{TotalCount}";
}
