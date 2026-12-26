using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure domain service for resolving workspace default checklists, cloning checklists,
/// syncing workspace defaults into pinned groups (preserving per-group DoneStatus),
/// and computing completion progress.
/// </summary>
public static class ChecklistService
{
    public const int DefaultColumnCount = 2;
    public const int MinColumnCount = 2;
    public const int MaxColumnCount = 6;
    public const double ColumnGap = 6.0;
    public const double MinWidthForAutoColumns = 240.0;

    public static int ClampColumnCount(int columnCount)
        => Math.Clamp(columnCount <= 0 ? DefaultColumnCount : columnCount, MinColumnCount, MaxColumnCount);

    /// <summary>
    /// Determines whether to auto-switch from List mode to Columns mode when the
    /// list overflows the view height and every item fits comfortably in a column.
    /// </summary>
    public static bool ShouldAutoSwitchToColumns(
        int itemCount,
        int columnCount,
        double viewportWidth,
        double viewportHeight,
        double estimatedListHeight,
        double maxItemWidth)
    {
        if (itemCount <= 1 ||
            viewportWidth < MinWidthForAutoColumns ||
            viewportHeight <= 0 ||
            estimatedListHeight <= viewportHeight ||
            maxItemWidth <= 0)
        {
            return false;
        }

        int cols = ClampColumnCount(columnCount);
        double availableColumnWidth = (viewportWidth - (cols - 1) * ColumnGap) / cols;
        return availableColumnWidth > 0 && maxItemWidth <= availableColumnWidth;
    }

    public static ChecklistViewMode ResolveEffectiveViewMode(
        Checklist checklist,
        double viewportWidth,
        double viewportHeight,
        double estimatedListHeight,
        double maxItemWidth)
    {
        if (!checklist.AutoSwitchToColumns)
        {
            return checklist.ViewMode;
        }

        return ShouldAutoSwitchToColumns(
            checklist.Items?.Count ?? 0,
            checklist.ColumnCount,
            viewportWidth,
            viewportHeight,
            estimatedListHeight,
            maxItemWidth)
            ? ChecklistViewMode.Columns
            : ChecklistViewMode.List;
    }

    public static Checklist? ResolveDefaultChecklist(Workspace workspace)
    {
        if (workspace.Checklists is null || workspace.Checklists.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(workspace.DefaultChecklistId))
        {
            var configured = workspace.Checklists.FirstOrDefault(c =>
                string.Equals(c.Id, workspace.DefaultChecklistId, StringComparison.Ordinal));
            if (configured is not null)
            {
                return configured;
            }
        }

        return workspace.Checklists[0];
    }

    public static bool IsDefaultChecklist(Workspace workspace, string checklistId)
    {
        var resolved = ResolveDefaultChecklist(workspace);
        return resolved is not null && string.Equals(resolved.Id, checklistId, StringComparison.Ordinal);
    }

    public static ChecklistProgress GetProgress(Checklist checklist)
    {
        if (checklist.Items is null || checklist.Items.Count == 0)
        {
            return new ChecklistProgress(0, 0);
        }

        int done = checklist.Items.Count(i => i.DoneStatus);
        return new ChecklistProgress(done, checklist.Items.Count);
    }

    public static Checklist CloneChecklist(
        Checklist source,
        bool resetDoneStatus = false,
        bool linkToWorkspaceSource = false)
    {
        return new Checklist
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(source.Name) ? "Checklist" : source.Name.Trim(),
            SourceWorkspaceChecklistId = linkToWorkspaceSource ? source.Id : null,
            ViewMode = source.ViewMode,
            ColumnCount = ClampColumnCount(source.ColumnCount),
            AutoSwitchToColumns = source.AutoSwitchToColumns,
            Items = (source.Items ?? [])
                .Select(item => new ChecklistItem
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Text = item.Text?.Trim() ?? string.Empty,
                    DoneStatus = resetDoneStatus ? false : item.DoneStatus,
                    SourceItemId = linkToWorkspaceSource ? item.Id : null
                })
                .ToList()
        };
    }

    /// <summary>
    /// Ensures the workspace's default checklist is present on the given group.
    /// If already linked via SourceWorkspaceChecklistId and syncExisting is true,
    /// updates name and items while preserving existing per-group DoneStatus values.
    /// </summary>
    public static bool ApplyDefaultChecklistToGroup(
        Workspace workspace,
        PinnedDocumentGroup group,
        bool syncExisting = true)
    {
        var template = ResolveDefaultChecklist(workspace);
        if (template is null)
        {
            return false;
        }

        group.Checklists ??= [];
        var existing = group.Checklists.FirstOrDefault(c =>
            string.Equals(c.SourceWorkspaceChecklistId, template.Id, StringComparison.Ordinal));

        if (existing is null)
        {
            group.Checklists.Add(CloneChecklist(template, resetDoneStatus: true, linkToWorkspaceSource: true));
            return true;
        }

        if (!syncExisting)
        {
            return false;
        }

        return SyncLinkedChecklist(template, existing);
    }

    public static int ApplyDefaultChecklistToAllGroups(Workspace workspace, bool syncExisting = true)
    {
        int changedCount = 0;
        var visited = new HashSet<PinnedDocumentGroup>(ReferenceEqualityComparer.Instance);
        foreach (var group in workspace.PinnedGroups ?? [])
        {
            if (!visited.Add(group)) continue;
            if (ApplyDefaultChecklistToGroup(workspace, group, syncExisting))
            {
                changedCount++;
            }
        }

        return changedCount;
    }

    public static bool SyncLinkedChecklist(Checklist template, Checklist target)
    {
        bool changed = false;
        string cleanName = string.IsNullOrWhiteSpace(template.Name) ? "Checklist" : template.Name.Trim();
        if (!string.Equals(target.Name, cleanName, StringComparison.Ordinal))
        {
            target.Name = cleanName;
            changed = true;
        }

        var existingBySourceId = (target.Items ?? [])
            .Where(i => !string.IsNullOrWhiteSpace(i.SourceItemId))
            .GroupBy(i => i.SourceItemId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        var customItems = (target.Items ?? [])
            .Where(i => string.IsNullOrWhiteSpace(i.SourceItemId))
            .ToList();

        var newItems = new List<ChecklistItem>();
        var templateIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var templateItem in template.Items ?? [])
        {
            templateIds.Add(templateItem.Id);
            string cleanText = templateItem.Text?.Trim() ?? string.Empty;

            if (existingBySourceId.TryGetValue(templateItem.Id, out var matched))
            {
                if (!string.Equals(matched.Text, cleanText, StringComparison.Ordinal))
                {
                    matched.Text = cleanText;
                    changed = true;
                }
                newItems.Add(matched);
            }
            else
            {
                newItems.Add(new ChecklistItem
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Text = cleanText,
                    DoneStatus = false,
                    SourceItemId = templateItem.Id
                });
                changed = true;
            }
        }

        if (existingBySourceId.Keys.Any(id => !templateIds.Contains(id)))
        {
            changed = true;
        }

        newItems.AddRange(customItems);

        if (!changed && target.Items is not null && target.Items.Count == newItems.Count)
        {
            for (int i = 0; i < newItems.Count; i++)
            {
                if (!string.Equals(target.Items[i].Id, newItems[i].Id, StringComparison.Ordinal))
                {
                    changed = true;
                    break;
                }
            }
        }

        if (changed)
        {
            target.Items = newItems;
        }

        return changed;
    }

    public static void NormalizeChecklist(Checklist checklist)
    {
        if (string.IsNullOrWhiteSpace(checklist.Id))
        {
            checklist.Id = Guid.NewGuid().ToString("N");
        }
        checklist.Name = string.IsNullOrWhiteSpace(checklist.Name) ? "Checklist" : checklist.Name.Trim();
        checklist.ColumnCount = ClampColumnCount(checklist.ColumnCount);
        checklist.Items ??= [];
        foreach (var item in checklist.Items)
        {
            if (string.IsNullOrWhiteSpace(item.Id))
            {
                item.Id = Guid.NewGuid().ToString("N");
            }
            item.Text ??= string.Empty;
        }
    }
}
