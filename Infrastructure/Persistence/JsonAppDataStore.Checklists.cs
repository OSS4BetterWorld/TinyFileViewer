using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Persistence;

public sealed partial class JsonAppDataStore
{
    public IReadOnlyList<Checklist> GetWorkspaceChecklists(string workspaceId)
    {
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            if (ws is null) return [];
            return ws.Checklists.Select(CloneWithIds).ToList();
        }
    }

    public Checklist? GetWorkspaceDefaultChecklist(string workspaceId)
    {
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            if (ws is null) return null;
            var def = ChecklistService.ResolveDefaultChecklist(ws);
            return def is null ? null : CloneWithIds(def);
        }
    }

    public Checklist CreateWorkspaceChecklist(string workspaceId, string name, IEnumerable<string>? itemTexts = null)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? "Checklist" : name.Trim();
        var checklist = new Checklist
        {
            Name = cleanName,
            Items = BuildItemsFromTexts(itemTexts)
        };

        Checklist snapshot;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId)
                ?? throw new ArgumentException($"Workspace '{workspaceId}' not found.", nameof(workspaceId));

            bool wasEmpty = ws.Checklists.Count == 0;
            ws.Checklists.Add(checklist);

            // First checklist automatically becomes the workspace default and applies to all pinned groups.
            if (wasEmpty || ChecklistService.IsDefaultChecklist(ws, checklist.Id))
            {
                ChecklistService.ApplyDefaultChecklistToAllGroups(ws, syncExisting: true);
            }

            snapshot = CloneWithIds(checklist);
        }

        Save();
        return snapshot;
    }

    public void RenameWorkspaceChecklist(string workspaceId, string checklistId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        bool updated = false;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            var checklist = ws?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (ws is not null && checklist is not null)
            {
                string trimmed = newName.Trim();
                if (!string.Equals(checklist.Name, trimmed, StringComparison.Ordinal))
                {
                    checklist.Name = trimmed;
                    updated = true;
                    SyncIfDefaultChecklistUnsafe(ws, checklist.Id);
                }
            }
        }
        if (updated) Save();
    }

    public void DeleteWorkspaceChecklist(string workspaceId, string checklistId)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            if (ws is null) return;

            int removed = ws.Checklists.RemoveAll(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (removed == 0) return;

            updated = true;
            if (string.Equals(ws.DefaultChecklistId, checklistId, StringComparison.Ordinal))
            {
                ws.DefaultChecklistId = null;
            }

            // Detach linked copies in pinned groups so users do not lose checked progress.
            foreach (var group in ws.PinnedGroups)
            {
                foreach (var groupChecklist in group.Checklists)
                {
                    if (string.Equals(groupChecklist.SourceWorkspaceChecklistId, checklistId, StringComparison.Ordinal))
                    {
                        groupChecklist.SourceWorkspaceChecklistId = null;
                        foreach (var item in groupChecklist.Items)
                        {
                            item.SourceItemId = null;
                        }
                    }
                }
            }

            // Apply newly promoted default checklist (first remaining) if any.
            if (ws.Checklists.Count > 0)
            {
                ChecklistService.ApplyDefaultChecklistToAllGroups(ws, syncExisting: true);
            }
        }
        if (updated) Save();
    }

    public void SetWorkspaceDefaultChecklist(string workspaceId, string? checklistId)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            if (ws is null) return;

            string? normalizedId = string.IsNullOrWhiteSpace(checklistId) ? null : checklistId;
            if (normalizedId is not null &&
                !ws.Checklists.Any(c => string.Equals(c.Id, normalizedId, StringComparison.Ordinal)))
            {
                return;
            }

            if (!string.Equals(ws.DefaultChecklistId, normalizedId, StringComparison.Ordinal))
            {
                ws.DefaultChecklistId = normalizedId;
                updated = true;
            }

            if (ChecklistService.ApplyDefaultChecklistToAllGroups(ws, syncExisting: true) > 0)
            {
                updated = true;
            }
        }
        if (updated) Save();
    }

    public ChecklistItem? AddWorkspaceChecklistItem(string workspaceId, string checklistId, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        ChecklistItem? created = null;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            var checklist = ws?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (ws is null || checklist is null) return null;

            created = new ChecklistItem
            {
                Text = text.Trim(),
                DoneStatus = false
            };
            checklist.Items.Add(created);
            SyncIfDefaultChecklistUnsafe(ws, checklist.Id);
            created = CloneItemWithId(created);
        }
        Save();
        return created;
    }

    public void UpdateWorkspaceChecklistItem(
        string workspaceId,
        string checklistId,
        string itemId,
        string? text = null,
        bool? doneStatus = null)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            var checklist = ws?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            var item = checklist?.Items.FirstOrDefault(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));
            if (ws is null || checklist is null || item is null) return;

            if (text is not null)
            {
                string trimmed = text.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed) && !string.Equals(item.Text, trimmed, StringComparison.Ordinal))
                {
                    item.Text = trimmed;
                    updated = true;
                }
            }

            if (doneStatus.HasValue && item.DoneStatus != doneStatus.Value)
            {
                item.DoneStatus = doneStatus.Value;
                updated = true;
            }

            if (updated)
            {
                SyncIfDefaultChecklistUnsafe(ws, checklist.Id);
            }
        }
        if (updated) Save();
    }

    public void RemoveWorkspaceChecklistItem(string workspaceId, string checklistId, string itemId)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            var checklist = ws?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (ws is null || checklist is null) return;

            int removed = checklist.Items.RemoveAll(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));
            if (removed > 0)
            {
                updated = true;
                SyncIfDefaultChecklistUnsafe(ws, checklist.Id);
            }
        }
        if (updated) Save();
    }

    public void SetWorkspaceChecklistViewMode(
        string workspaceId,
        string checklistId,
        ChecklistViewMode viewMode,
        int? columnCount = null,
        bool? autoSwitchToColumns = null)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            var checklist = ws?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (checklist is null) return;

            if (checklist.ViewMode != viewMode)
            {
                checklist.ViewMode = viewMode;
                updated = true;
            }

            if (columnCount.HasValue)
            {
                int clamped = ChecklistService.ClampColumnCount(columnCount.Value);
                if (checklist.ColumnCount != clamped)
                {
                    checklist.ColumnCount = clamped;
                    updated = true;
                }
            }

            if (autoSwitchToColumns.HasValue && checklist.AutoSwitchToColumns != autoSwitchToColumns.Value)
            {
                checklist.AutoSwitchToColumns = autoSwitchToColumns.Value;
                updated = true;
            }
        }
        if (updated) Save();
    }

    public int ApplyWorkspaceDefaultChecklistToAllGroups(string workspaceId)
    {
        int applied = 0;
        lock (_sync)
        {
            var ws = FindWorkspaceUnsafe(workspaceId);
            if (ws is null) return 0;
            applied = ChecklistService.ApplyDefaultChecklistToAllGroups(ws, syncExisting: true);
        }
        if (applied > 0) Save();
        return applied;
    }

    public Checklist? CopyWorkspaceChecklistToWorkspace(
        string sourceWorkspaceId,
        string checklistId,
        string targetWorkspaceId,
        bool resetDoneStatus = false)
    {
        Checklist? copiedSnapshot = null;
        lock (_sync)
        {
            var sourceWs = FindWorkspaceUnsafe(sourceWorkspaceId);
            var targetWs = FindWorkspaceUnsafe(targetWorkspaceId);
            var sourceChecklist = sourceWs?.Checklists.FirstOrDefault(c =>
                string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (sourceWs is null || targetWs is null || sourceChecklist is null)
            {
                return null;
            }

            copiedSnapshot = AddClonedChecklistToWorkspaceUnsafe(targetWs, sourceChecklist, resetDoneStatus);
        }

        Save();
        return copiedSnapshot;
    }

    public Checklist? CopyWorkspaceChecklistToGroup(
        string sourceWorkspaceId,
        string checklistId,
        string targetWorkspaceId,
        string targetGroupId,
        bool resetDoneStatus = false)
    {
        Checklist? copiedSnapshot = null;
        lock (_sync)
        {
            var sourceWs = FindWorkspaceUnsafe(sourceWorkspaceId);
            var targetGroup = FindGroupUnsafe(targetWorkspaceId, targetGroupId);
            var sourceChecklist = sourceWs?.Checklists.FirstOrDefault(c =>
                string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (sourceWs is null || targetGroup is null || sourceChecklist is null)
            {
                return null;
            }

            var clone = ChecklistService.CloneChecklist(
                sourceChecklist,
                resetDoneStatus: resetDoneStatus,
                linkToWorkspaceSource: false);
            targetGroup.Checklists.Add(clone);
            copiedSnapshot = CloneWithIds(clone);
        }

        Save();
        return copiedSnapshot;
    }

    public IReadOnlyList<Checklist> GetGroupChecklists(string workspaceId, string groupId)
    {
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            if (group is null) return [];
            return group.Checklists.Select(CloneWithIds).ToList();
        }
    }

    public Checklist CreateGroupChecklist(
        string workspaceId,
        string groupId,
        string name,
        IEnumerable<string>? itemTexts = null)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? "Checklist" : name.Trim();
        var checklist = new Checklist
        {
            Name = cleanName,
            Items = BuildItemsFromTexts(itemTexts)
        };

        Checklist snapshot;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId)
                ?? throw new ArgumentException($"Pinned group '{groupId}' not found in workspace '{workspaceId}'.", nameof(groupId));
            group.Checklists.Add(checklist);
            snapshot = CloneWithIds(checklist);
        }

        Save();
        return snapshot;
    }

    public void RenameGroupChecklist(string workspaceId, string groupId, string checklistId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        bool updated = false;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            var checklist = group?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (checklist is not null)
            {
                string trimmed = newName.Trim();
                if (!string.Equals(checklist.Name, trimmed, StringComparison.Ordinal))
                {
                    checklist.Name = trimmed;
                    updated = true;
                }
            }
        }
        if (updated) Save();
    }

    public void DeleteGroupChecklist(string workspaceId, string groupId, string checklistId)
    {
        bool updated = false;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            if (group is null) return;
            updated = group.Checklists.RemoveAll(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal)) > 0;
        }
        if (updated) Save();
    }

    public ChecklistItem? AddGroupChecklistItem(string workspaceId, string groupId, string checklistId, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        ChecklistItem? created = null;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            var checklist = group?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (checklist is null) return null;

            created = new ChecklistItem
            {
                Text = text.Trim(),
                DoneStatus = false
            };
            checklist.Items.Add(created);
            created = CloneItemWithId(created);
        }
        Save();
        return created;
    }

    public void UpdateGroupChecklistItem(
        string workspaceId,
        string groupId,
        string checklistId,
        string itemId,
        string? text = null,
        bool? doneStatus = null)
    {
        bool updated = false;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            var checklist = group?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            var item = checklist?.Items.FirstOrDefault(i => string.Equals(i.Id, itemId, StringComparison.Ordinal));
            if (item is null) return;

            if (text is not null)
            {
                string trimmed = text.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed) && !string.Equals(item.Text, trimmed, StringComparison.Ordinal))
                {
                    item.Text = trimmed;
                    updated = true;
                }
            }

            if (doneStatus.HasValue && item.DoneStatus != doneStatus.Value)
            {
                item.DoneStatus = doneStatus.Value;
                updated = true;
            }
        }
        if (updated) Save();
    }

    public void SetGroupChecklistItemDoneStatus(
        string workspaceId,
        string groupId,
        string checklistId,
        string itemId,
        bool doneStatus)
        => UpdateGroupChecklistItem(workspaceId, groupId, checklistId, itemId, text: null, doneStatus: doneStatus);

    public void RemoveGroupChecklistItem(string workspaceId, string groupId, string checklistId, string itemId)
    {
        bool updated = false;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            var checklist = group?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (checklist is null) return;
            updated = checklist.Items.RemoveAll(i => string.Equals(i.Id, itemId, StringComparison.Ordinal)) > 0;
        }
        if (updated) Save();
    }

    public void SetGroupChecklistViewMode(
        string workspaceId,
        string groupId,
        string checklistId,
        ChecklistViewMode viewMode,
        int? columnCount = null,
        bool? autoSwitchToColumns = null)
    {
        bool updated = false;
        lock (_sync)
        {
            var group = FindGroupUnsafe(workspaceId, groupId);
            var checklist = group?.Checklists.FirstOrDefault(c => string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (checklist is null) return;

            if (checklist.ViewMode != viewMode)
            {
                checklist.ViewMode = viewMode;
                updated = true;
            }

            if (columnCount.HasValue)
            {
                int clamped = ChecklistService.ClampColumnCount(columnCount.Value);
                if (checklist.ColumnCount != clamped)
                {
                    checklist.ColumnCount = clamped;
                    updated = true;
                }
            }

            if (autoSwitchToColumns.HasValue && checklist.AutoSwitchToColumns != autoSwitchToColumns.Value)
            {
                checklist.AutoSwitchToColumns = autoSwitchToColumns.Value;
                updated = true;
            }
        }
        if (updated) Save();
    }

    public Checklist? CopyGroupChecklistToWorkspace(
        string sourceWorkspaceId,
        string sourceGroupId,
        string checklistId,
        string targetWorkspaceId,
        bool resetDoneStatus = false)
    {
        Checklist? copiedSnapshot = null;
        lock (_sync)
        {
            var sourceGroup = FindGroupUnsafe(sourceWorkspaceId, sourceGroupId);
            var targetWs = FindWorkspaceUnsafe(targetWorkspaceId);
            var sourceChecklist = sourceGroup?.Checklists.FirstOrDefault(c =>
                string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (sourceGroup is null || targetWs is null || sourceChecklist is null)
            {
                return null;
            }

            copiedSnapshot = AddClonedChecklistToWorkspaceUnsafe(targetWs, sourceChecklist, resetDoneStatus);
        }

        Save();
        return copiedSnapshot;
    }

    public Checklist? CopyChecklistToGroup(
        string sourceWorkspaceId,
        string sourceGroupId,
        string checklistId,
        string targetWorkspaceId,
        string targetGroupId,
        bool resetDoneStatus = false)
    {
        Checklist? copiedSnapshot = null;
        lock (_sync)
        {
            var sourceGroup = FindGroupUnsafe(sourceWorkspaceId, sourceGroupId);
            var targetGroup = FindGroupUnsafe(targetWorkspaceId, targetGroupId);
            var sourceChecklist = sourceGroup?.Checklists.FirstOrDefault(c =>
                string.Equals(c.Id, checklistId, StringComparison.Ordinal));
            if (sourceGroup is null || targetGroup is null || sourceChecklist is null)
            {
                return null;
            }

            var clone = ChecklistService.CloneChecklist(
                sourceChecklist,
                resetDoneStatus: resetDoneStatus,
                linkToWorkspaceSource: false);
            targetGroup.Checklists.Add(clone);
            copiedSnapshot = CloneWithIds(clone);
        }

        Save();
        return copiedSnapshot;
    }

    private Workspace? FindWorkspaceUnsafe(string workspaceId)
        => State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));

    private PinnedDocumentGroup? FindGroupUnsafe(string workspaceId, string groupId)
        => FindWorkspaceUnsafe(workspaceId)?.PinnedGroups.FirstOrDefault(g =>
            string.Equals(g.Id, groupId, StringComparison.Ordinal));

    private static void SyncIfDefaultChecklistUnsafe(Workspace workspace, string checklistId)
    {
        if (ChecklistService.IsDefaultChecklist(workspace, checklistId))
        {
            ChecklistService.ApplyDefaultChecklistToAllGroups(workspace, syncExisting: true);
        }
    }

    private static Checklist AddClonedChecklistToWorkspaceUnsafe(
        Workspace targetWorkspace,
        Checklist sourceChecklist,
        bool resetDoneStatus)
    {
        bool wasEmpty = targetWorkspace.Checklists.Count == 0;
        var clone = ChecklistService.CloneChecklist(
            sourceChecklist,
            resetDoneStatus: resetDoneStatus,
            linkToWorkspaceSource: false);
        targetWorkspace.Checklists.Add(clone);

        if (wasEmpty || ChecklistService.IsDefaultChecklist(targetWorkspace, clone.Id))
        {
            ChecklistService.ApplyDefaultChecklistToAllGroups(targetWorkspace, syncExisting: true);
        }

        return CloneWithIds(clone);
    }

    private static List<ChecklistItem> BuildItemsFromTexts(IEnumerable<string>? itemTexts)
    {
        if (itemTexts is null) return [];
        return itemTexts
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(t => new ChecklistItem
            {
                Text = t.Trim(),
                DoneStatus = false
            })
            .ToList();
    }

    private static Checklist CloneWithIds(Checklist source) => new()
    {
        Id = source.Id,
        Name = source.Name,
        SourceWorkspaceChecklistId = source.SourceWorkspaceChecklistId,
        ViewMode = source.ViewMode,
        ColumnCount = ChecklistService.ClampColumnCount(source.ColumnCount),
        AutoSwitchToColumns = source.AutoSwitchToColumns,
        Items = (source.Items ?? []).Select(CloneItemWithId).ToList()
    };

    private static ChecklistItem CloneItemWithId(ChecklistItem source) => new()
    {
        Id = source.Id,
        Text = source.Text,
        DoneStatus = source.DoneStatus,
        SourceItemId = source.SourceItemId
    };
}
