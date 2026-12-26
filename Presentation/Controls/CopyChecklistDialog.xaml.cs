using System.Windows;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public enum CopyChecklistTargetKind
{
    Workspace = 0,
    PinnedGroup = 1
}

public partial class CopyChecklistDialog : Window
{
    public sealed record TargetOption(
        CopyChecklistTargetKind Kind,
        string WorkspaceId,
        string? GroupId,
        string DisplayName);

    public TargetOption? SelectedTarget => cmb_copy_cl_target.SelectedItem as TargetOption;
    public bool ResetDoneStatus => chk_copy_cl_reset_done.IsChecked == true;

    public CopyChecklistDialog(
        string checklistName,
        IReadOnlyList<TargetOption> targets)
    {
        InitializeComponent();
        lbl_copy_cl_header.Text = $"Copy '{checklistName}' to:";
        cmb_copy_cl_target.ItemsSource = targets;
        if (targets.Count > 0)
        {
            cmb_copy_cl_target.SelectedIndex = 0;
        }
        btn_copy_cl_confirm.IsEnabled = targets.Count > 0;
    }

    public static List<TargetOption> BuildTargetsForWorkspaceSource(
        AppDataState state,
        string sourceWorkspaceId)
    {
        var results = new List<TargetOption>();
        var activeWs = state.Workspaces.FirstOrDefault(w => string.Equals(w.Id, sourceWorkspaceId, StringComparison.Ordinal));
        if (activeWs is not null)
        {
            foreach (var group in activeWs.PinnedGroups)
            {
                results.Add(new TargetOption(
                    CopyChecklistTargetKind.PinnedGroup,
                    activeWs.Id,
                    group.Id,
                    $"Group: {group.Name}"));
            }
        }

        foreach (var ws in state.Workspaces)
        {
            if (string.Equals(ws.Id, sourceWorkspaceId, StringComparison.Ordinal)) continue;
            results.Add(new TargetOption(
                CopyChecklistTargetKind.Workspace,
                ws.Id,
                null,
                $"Workspace: {ws.Name}"));
            foreach (var group in ws.PinnedGroups)
            {
                results.Add(new TargetOption(
                    CopyChecklistTargetKind.PinnedGroup,
                    ws.Id,
                    group.Id,
                    $"Group: {ws.Name} / {group.Name}"));
            }
        }

        return results;
    }

    public static List<TargetOption> BuildTargetsForGroupSource(
        AppDataState state,
        string sourceWorkspaceId,
        string sourceGroupId)
    {
        var results = new List<TargetOption>();
        var activeWs = state.Workspaces.FirstOrDefault(w => string.Equals(w.Id, sourceWorkspaceId, StringComparison.Ordinal));
        if (activeWs is not null)
        {
            results.Add(new TargetOption(
                CopyChecklistTargetKind.Workspace,
                activeWs.Id,
                null,
                $"Workspace: {activeWs.Name}"));
            foreach (var group in activeWs.PinnedGroups)
            {
                if (string.Equals(group.Id, sourceGroupId, StringComparison.Ordinal)) continue;
                results.Add(new TargetOption(
                    CopyChecklistTargetKind.PinnedGroup,
                    activeWs.Id,
                    group.Id,
                    $"Group: {group.Name}"));
            }
        }

        foreach (var ws in state.Workspaces)
        {
            if (string.Equals(ws.Id, sourceWorkspaceId, StringComparison.Ordinal)) continue;
            results.Add(new TargetOption(
                CopyChecklistTargetKind.Workspace,
                ws.Id,
                null,
                $"Workspace: {ws.Name}"));
            foreach (var group in ws.PinnedGroups)
            {
                results.Add(new TargetOption(
                    CopyChecklistTargetKind.PinnedGroup,
                    ws.Id,
                    group.Id,
                    $"Group: {ws.Name} / {group.Name}"));
            }
        }

        return results;
    }

    private void OnCopyClick(object sender, RoutedEventArgs e)
    {
        if (SelectedTarget is null) return;
        DialogResult = true;
    }
}
