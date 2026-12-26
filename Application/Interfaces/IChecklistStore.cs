using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Interfaces;

/// <summary>
/// Manages workspace-level checklist definitions, default checklist application,
/// per-pinned-group checklists, and copying checklists across pinned groups.
/// </summary>
public interface IChecklistStore
{
    IReadOnlyList<Checklist> GetWorkspaceChecklists(string workspaceId);
    Checklist? GetWorkspaceDefaultChecklist(string workspaceId);
    Checklist CreateWorkspaceChecklist(string workspaceId, string name, IEnumerable<string>? itemTexts = null);
    void RenameWorkspaceChecklist(string workspaceId, string checklistId, string newName);
    void DeleteWorkspaceChecklist(string workspaceId, string checklistId);
    void SetWorkspaceDefaultChecklist(string workspaceId, string? checklistId);
    ChecklistItem? AddWorkspaceChecklistItem(string workspaceId, string checklistId, string text);
    void UpdateWorkspaceChecklistItem(string workspaceId, string checklistId, string itemId, string? text = null, bool? doneStatus = null);
    void RemoveWorkspaceChecklistItem(string workspaceId, string checklistId, string itemId);
    void SetWorkspaceChecklistViewMode(string workspaceId, string checklistId, ChecklistViewMode viewMode, int? columnCount = null, bool? autoSwitchToColumns = null);
    int ApplyWorkspaceDefaultChecklistToAllGroups(string workspaceId);
    Checklist? CopyWorkspaceChecklistToWorkspace(string sourceWorkspaceId, string checklistId, string targetWorkspaceId, bool resetDoneStatus = false);
    Checklist? CopyWorkspaceChecklistToGroup(string sourceWorkspaceId, string checklistId, string targetWorkspaceId, string targetGroupId, bool resetDoneStatus = false);

    IReadOnlyList<Checklist> GetGroupChecklists(string workspaceId, string groupId);
    Checklist CreateGroupChecklist(string workspaceId, string groupId, string name, IEnumerable<string>? itemTexts = null);
    void RenameGroupChecklist(string workspaceId, string groupId, string checklistId, string newName);
    void DeleteGroupChecklist(string workspaceId, string groupId, string checklistId);
    ChecklistItem? AddGroupChecklistItem(string workspaceId, string groupId, string checklistId, string text);
    void UpdateGroupChecklistItem(string workspaceId, string groupId, string checklistId, string itemId, string? text = null, bool? doneStatus = null);
    void SetGroupChecklistItemDoneStatus(string workspaceId, string groupId, string checklistId, string itemId, bool doneStatus);
    void RemoveGroupChecklistItem(string workspaceId, string groupId, string checklistId, string itemId);
    void SetGroupChecklistViewMode(string workspaceId, string groupId, string checklistId, ChecklistViewMode viewMode, int? columnCount = null, bool? autoSwitchToColumns = null);
    Checklist? CopyGroupChecklistToWorkspace(string sourceWorkspaceId, string sourceGroupId, string checklistId, string targetWorkspaceId, bool resetDoneStatus = false);
    Checklist? CopyChecklistToGroup(
        string sourceWorkspaceId,
        string sourceGroupId,
        string checklistId,
        string targetWorkspaceId,
        string targetGroupId,
        bool resetDoneStatus = false);
}
