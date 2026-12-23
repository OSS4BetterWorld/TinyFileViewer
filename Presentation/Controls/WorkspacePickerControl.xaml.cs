using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class WorkspacePickerControl : UserControl
{
    private sealed record WorkspaceOption(string Id, string Name);

    private IAppDataStore? _appData;
    private bool _isUpdatingWorkspaces;
    private bool _isRenamingWorkspace;
    private bool _isHandlingWorkspaceRenameCommit;

    public event EventHandler<Workspace>? ActiveWorkspaceChanged;
    public event EventHandler<string>? StatusChanged;

    public WorkspacePickerControl()
    {
        InitializeComponent();
    }

    public void Initialize(IAppDataStore appData)
    {
        _appData = appData;
        Refresh();
    }

    public void Refresh()
    {
        if (_appData is null) return;

        var activeWorkspace = _appData.GetActiveWorkspace();
        _isUpdatingWorkspaces = true;
        try
        {
            // Project to fresh immutable items so WPF ComboBox always refreshes SelectionBoxItem after rename.
            cmb_workspace_selector.ItemsSource = _appData.State.Workspaces
                .Select(w => new WorkspaceOption(w.Id, w.Name))
                .ToList();
            cmb_workspace_selector.SelectedValue = activeWorkspace.Id;
        }
        finally
        {
            _isUpdatingWorkspaces = false;
        }

        bool canDeleteWorkspace = _appData.State.Workspaces.Count > 1;
        btn_ws_delete.IsEnabled = canDeleteWorkspace && !_isRenamingWorkspace;
        btn_ws_rename.IsEnabled = !_isRenamingWorkspace;
        btn_ws_new.IsEnabled = !_isRenamingWorkspace;

        cmb_workspace_selector.Visibility = _isRenamingWorkspace ? Visibility.Collapsed : Visibility.Visible;
        txt_rename_workspace.Visibility = _isRenamingWorkspace ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnWorkspaceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingWorkspaces || _appData is null) return;
        if (cmb_workspace_selector.SelectedValue is not string workspaceId) return;

        _appData.SetActiveWorkspace(workspaceId);
        var active = _appData.GetActiveWorkspace();
        Refresh();
        ActiveWorkspaceChanged?.Invoke(this, active);
        StatusChanged?.Invoke(this, $"Switched to workspace '{active.Name}'");
    }

    public void CycleWorkspace(bool forward = true)
    {
        if (_appData is null) return;
        var workspaces = _appData.State.Workspaces;
        if (workspaces.Count <= 1) return;

        var active = _appData.GetActiveWorkspace();
        int currentIndex = workspaces.FindIndex(w => string.Equals(w.Id, active.Id, StringComparison.Ordinal));
        if (currentIndex < 0) currentIndex = 0;

        int nextIndex = forward
            ? (currentIndex + 1) % workspaces.Count
            : (currentIndex - 1 + workspaces.Count) % workspaces.Count;

        var next = workspaces[nextIndex];
        _appData.SetActiveWorkspace(next.Id);
        Refresh();
        ActiveWorkspaceChanged?.Invoke(this, next);
        StatusChanged?.Invoke(this, $"Switched to workspace '{next.Name}'");
    }

    private void OnNewWorkspaceClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null) return;
        var created = _appData.CreateWorkspace(string.Empty);
        Refresh();
        ActiveWorkspaceChanged?.Invoke(this, created);
        StatusChanged?.Invoke(this, $"Created workspace '{created.Name}'");
        BeginRenameWorkspace();
    }

    private void OnRenameWorkspaceClick(object sender, RoutedEventArgs e)
    {
        BeginRenameWorkspace();
    }

    private void BeginRenameWorkspace()
    {
        if (_appData is null) return;
        var active = _appData.GetActiveWorkspace();
        _isRenamingWorkspace = true;
        txt_rename_workspace.Text = active.Name;
        Refresh();
        txt_rename_workspace.Focus();
        txt_rename_workspace.SelectAll();
    }

    private void OnRenameWorkspaceKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            CommitRenameWorkspace();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelRenameWorkspace();
        }
    }

    private void OnRenameWorkspaceLostFocus(object sender, RoutedEventArgs e)
    {
        if (_isRenamingWorkspace)
        {
            CommitRenameWorkspace();
        }
    }

    private void CommitRenameWorkspace()
    {
        if (_isHandlingWorkspaceRenameCommit) return;
        _isHandlingWorkspaceRenameCommit = true;
        try
        {
            _isRenamingWorkspace = false;
            if (_appData is not null)
            {
                var active = _appData.GetActiveWorkspace();
                string trimmed = txt_rename_workspace.Text.Trim();
                if (!string.IsNullOrWhiteSpace(trimmed) &&
                    !string.Equals(trimmed, active.Name, StringComparison.Ordinal))
                {
                    _appData.RenameWorkspace(active.Id, trimmed);
                    StatusChanged?.Invoke(this, $"Renamed workspace to '{trimmed}'");
                }
            }
            Refresh();
        }
        finally
        {
            _isHandlingWorkspaceRenameCommit = false;
        }
    }

    private void CancelRenameWorkspace()
    {
        if (_isHandlingWorkspaceRenameCommit) return;
        _isHandlingWorkspaceRenameCommit = true;
        try
        {
            _isRenamingWorkspace = false;
            Refresh();
        }
        finally
        {
            _isHandlingWorkspaceRenameCommit = false;
        }
    }

    private void OnDeleteWorkspaceClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _appData.State.Workspaces.Count <= 1) return;
        var active = _appData.GetActiveWorkspace();
        _isRenamingWorkspace = false;
        _appData.DeleteWorkspace(active.Id);
        var nextActive = _appData.GetActiveWorkspace();
        Refresh();
        ActiveWorkspaceChanged?.Invoke(this, nextActive);
        StatusChanged?.Invoke(this, $"Deleted workspace '{active.Name}'");
    }
}
