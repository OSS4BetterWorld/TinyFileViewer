using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class GroupChecklistPanelControl : UserControl
{
    private IAppDataStore? _appData;
    private IChecklistStore? _checklistStore;
    private string? _workspaceId;
    private string? _groupId;
    private string? _activeChecklistId;
    private bool _isExpanded;
    private bool _userToggledExpanded;
    private bool _isSyncingViewControls;
    private Checklist? _lastActiveChecklist;
    private ChecklistViewMode? _lastRenderedEffectiveMode;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler? ChecklistsChanged;

    public GroupChecklistPanelControl()
    {
        InitializeComponent();
        cmb_gc_columns.ItemsSource = ChecklistLayoutBuilder.SupportedColumnCounts;
        cmb_gc_columns.SelectedItem = ChecklistService.DefaultColumnCount;
    }

    public void Bind(IAppDataStore appData, IChecklistStore checklistStore, string? workspaceId, string? groupId)
    {
        bool contextChanged = !string.Equals(_workspaceId, workspaceId, StringComparison.Ordinal) ||
                              !string.Equals(_groupId, groupId, StringComparison.Ordinal);

        _appData = appData;
        _checklistStore = checklistStore;
        _workspaceId = workspaceId;
        _groupId = groupId;

        if (contextChanged)
        {
            _activeChecklistId = null;
            _userToggledExpanded = false;
        }

        Refresh();
    }

    public void Refresh()
    {
        sp_gc_tabs.Children.Clear();
        grid_gc_items.Children.Clear();
        grid_gc_items.ColumnDefinitions.Clear();
        grid_gc_items.RowDefinitions.Clear();

        if (_appData is null || _checklistStore is null || _workspaceId is null || _groupId is null)
        {
            lbl_gc_summary.Text = "(0)";
            ApplyExpandedState(false);
            return;
        }

        var checklists = _checklistStore.GetGroupChecklists(_workspaceId, _groupId);
        int totalDone = 0;
        int totalItems = 0;
        foreach (var cl in checklists)
        {
            var p = ChecklistService.GetProgress(cl);
            totalDone += p.DoneCount;
            totalItems += p.TotalCount;
        }

        lbl_gc_summary.Text = checklists.Count == 0
            ? "(0)"
            : $"({checklists.Count}) · {totalDone}/{totalItems} done";

        if (!_userToggledExpanded)
        {
            _isExpanded = checklists.Count > 0;
        }
        ApplyExpandedState(_isExpanded);

        if (_activeChecklistId is null || !checklists.Any(c => c.Id == _activeChecklistId))
        {
            _activeChecklistId = checklists.FirstOrDefault()?.Id;
        }

        if (checklists.Count == 0)
        {
            bar_gc_actions.Visibility = Visibility.Collapsed;
            bar_gc_add_item.Visibility = Visibility.Collapsed;

            var empty = new TextBlock
            {
                Text = "No checklists for this Pinned Group yet. Click '+ New Checklist' or configure a Workspace default checklist.",
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 2, 2, 2)
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            grid_gc_items.Children.Add(empty);
            return;
        }

        foreach (var cl in checklists)
        {
            bool isSelected = string.Equals(cl.Id, _activeChecklistId, StringComparison.Ordinal);
            var progress = ChecklistService.GetProgress(cl);
            string prefix = !string.IsNullOrWhiteSpace(cl.SourceWorkspaceChecklistId) ? "★ " : string.Empty;

            var tabBtn = new Button
            {
                Content = $"{prefix}{cl.Name} ({progress.Summary})",
                Style = (Style)FindResource(isSelected ? "sc_btn_primary" : "sc_btn"),
                Tag = isSelected ? "sc_btn_primary" : "sc_btn",
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 0),
                ToolTip = !string.IsNullOrWhiteSpace(cl.SourceWorkspaceChecklistId)
                    ? "Applied from Workspace default checklist"
                    : "Custom checklist for this Pinned Group"
            };
            string clId = cl.Id;
            tabBtn.Click += (_, _) =>
            {
                _activeChecklistId = clId;
                Refresh();
            };
            sp_gc_tabs.Children.Add(tabBtn);
        }

        var active = checklists.FirstOrDefault(c => c.Id == _activeChecklistId);
        if (active is null)
        {
            bar_gc_actions.Visibility = Visibility.Collapsed;
            bar_gc_add_item.Visibility = Visibility.Collapsed;
            return;
        }

        var activeProgress = ChecklistService.GetProgress(active);
        bar_gc_actions.Visibility = Visibility.Visible;
        bar_gc_add_item.Visibility = Visibility.Visible;
        lbl_gc_active_name.Text = active.Name;
        lbl_gc_active_progress.Text = activeProgress.TotalCount == 0
            ? "0 items"
            : $"{activeProgress.DoneCount}/{activeProgress.TotalCount} done";
        badge_gc_source.Visibility = !string.IsNullOrWhiteSpace(active.SourceWorkspaceChecklistId)
            ? Visibility.Visible
            : Visibility.Collapsed;

        bool hasOtherGroup = GetCopyTargets().Count > 0;
        btn_gc_copy.IsEnabled = hasOtherGroup;
        _lastActiveChecklist = active;

        if (active.Items.Count == 0)
        {
            _lastRenderedEffectiveMode = active.ViewMode;
            SyncViewModeControls(active, active.ViewMode);
            var emptyItems = new TextBlock
            {
                Text = "No todo items yet. Type below and press Enter to add one.",
                FontSize = 11.5,
                Margin = new Thickness(2, 4, 2, 4)
            };
            emptyItems.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            grid_gc_items.Children.Add(emptyItems);
            return;
        }

        var itemElements = active.Items.Select(item => BuildChecklistItemRow(active.Id, item)).ToList();
        var effectiveMode = ChecklistLayoutBuilder.ResolveEffectiveViewMode(active, sv_gc_items, itemElements);
        _lastRenderedEffectiveMode = effectiveMode;
        SyncViewModeControls(active, effectiveMode);
        ChecklistLayoutBuilder.PopulateItems(grid_gc_items, itemElements, effectiveMode, active.ColumnCount);
    }

    private void SyncViewModeControls(Checklist checklist, ChecklistViewMode effectiveMode)
    {
        bool isAuto = checklist.AutoSwitchToColumns;
        bool isColumnsEffective = effectiveMode == ChecklistViewMode.Columns;

        btn_gc_view_auto.Style = (Style)FindResource(isAuto ? "sc_btn_primary" : "sc_btn");
        btn_gc_view_auto.Tag = isAuto ? "sc_btn_primary" : "sc_btn";
        btn_gc_view_list.Style = (Style)FindResource(!isAuto && checklist.ViewMode == ChecklistViewMode.List ? "sc_btn_primary" : "sc_btn");
        btn_gc_view_list.Tag = !isAuto && checklist.ViewMode == ChecklistViewMode.List ? "sc_btn_primary" : "sc_btn";
        btn_gc_view_columns.Style = (Style)FindResource(!isAuto && checklist.ViewMode == ChecklistViewMode.Columns ? "sc_btn_primary" : "sc_btn");
        btn_gc_view_columns.Tag = !isAuto && checklist.ViewMode == ChecklistViewMode.Columns ? "sc_btn_primary" : "sc_btn";
        cmb_gc_columns.Visibility = isColumnsEffective ? Visibility.Visible : Visibility.Collapsed;

        _isSyncingViewControls = true;
        try
        {
            cmb_gc_columns.SelectedItem = ChecklistService.ClampColumnCount(checklist.ColumnCount);
        }
        finally
        {
            _isSyncingViewControls = false;
        }
    }

    private void OnViewAutoClick(object sender, RoutedEventArgs e)
        => SetActiveChecklistViewMode(ChecklistViewMode.List, autoSwitchToColumns: true);

    private void OnViewListClick(object sender, RoutedEventArgs e)
        => SetActiveChecklistViewMode(ChecklistViewMode.List, autoSwitchToColumns: false);

    private void OnViewColumnsClick(object sender, RoutedEventArgs e)
        => SetActiveChecklistViewMode(ChecklistViewMode.Columns, autoSwitchToColumns: false);

    private void OnColumnCountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingViewControls) return;
        if (cmb_gc_columns.SelectedItem is int colCount && _lastActiveChecklist is not null)
        {
            SetActiveChecklistViewMode(
                _lastActiveChecklist.AutoSwitchToColumns ? _lastActiveChecklist.ViewMode : ChecklistViewMode.Columns,
                columnCount: colCount,
                autoSwitchToColumns: _lastActiveChecklist.AutoSwitchToColumns);
        }
    }

    private void OnItemsViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_lastActiveChecklist is null || !_lastActiveChecklist.AutoSwitchToColumns || _lastActiveChecklist.Items.Count <= 1)
        {
            return;
        }

        var itemElements = _lastActiveChecklist.Items.Select(item => BuildChecklistItemRow(_lastActiveChecklist.Id, item)).ToList();
        var effectiveMode = ChecklistLayoutBuilder.ResolveEffectiveViewMode(_lastActiveChecklist, sv_gc_items, itemElements);
        if (effectiveMode != _lastRenderedEffectiveMode)
        {
            _lastRenderedEffectiveMode = effectiveMode;
            SyncViewModeControls(_lastActiveChecklist, effectiveMode);
            ChecklistLayoutBuilder.PopulateItems(grid_gc_items, itemElements, effectiveMode, _lastActiveChecklist.ColumnCount);
        }
    }

    private void SetActiveChecklistViewMode(
        ChecklistViewMode mode,
        int? columnCount = null,
        bool? autoSwitchToColumns = null)
    {
        if (_checklistStore is null || _workspaceId is null || _groupId is null || _activeChecklistId is null) return;
        _checklistStore.SetGroupChecklistViewMode(_workspaceId, _groupId, _activeChecklistId, mode, columnCount, autoSwitchToColumns);
        ChecklistsChanged?.Invoke(this, EventArgs.Empty);
        Refresh();
    }

    private UIElement BuildChecklistItemRow(string checklistId, ChecklistItem item)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 0, 3),
            BorderThickness = new Thickness(1),
            Tag = item.DoneStatus ? "sc_checklist_item sc_checklist_item_done" : "sc_checklist_item"
        };
        if (item.DoneStatus)
        {
            border.SetResourceReference(Border.BackgroundProperty, "ChecklistDoneBgBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "ChecklistDoneBorderBrush");
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty, "BgSecondaryBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
        }

        var dock = new DockPanel { LastChildFill = true };

        var btnRemove = new Button
        {
            Content = "×",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(5, 1, 5, 1),
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "Remove item"
        };
        DockPanel.SetDock(btnRemove, Dock.Right);
        string itemId = item.Id;
        btnRemove.Click += (_, _) =>
        {
            if (_checklistStore is null || _workspaceId is null || _groupId is null) return;
            _checklistStore.RemoveGroupChecklistItem(_workspaceId, _groupId, checklistId, itemId);
            ChecklistsChanged?.Invoke(this, EventArgs.Empty);
            Refresh();
        };
        dock.Children.Add(btnRemove);

        var textBlock = new TextBlock
        {
            Text = item.Text,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (item.DoneStatus)
        {
            textBlock.TextDecorations = TextDecorations.Strikethrough;
            textBlock.SetResourceReference(TextBlock.ForegroundProperty, "ChecklistDoneFgBrush");
        }
        else
        {
            textBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        }

        var checkBox = new CheckBox
        {
            IsChecked = item.DoneStatus,
            Content = textBlock,
            VerticalContentAlignment = VerticalAlignment.Center,
            Tag = "sc_checkbox"
        };
        checkBox.Click += (_, _) =>
        {
            if (_checklistStore is null || _workspaceId is null || _groupId is null) return;
            bool done = checkBox.IsChecked == true;
            _checklistStore.SetGroupChecklistItemDoneStatus(_workspaceId, _groupId, checklistId, itemId, done);
            ChecklistsChanged?.Invoke(this, EventArgs.Empty);
            Refresh();
        };
        dock.Children.Add(checkBox);

        border.Child = dock;
        return border;
    }

    private void ApplyExpandedState(bool expanded)
    {
        _isExpanded = expanded;
        grid_gc_body.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
        lbl_gc_arrow.Text = expanded ? "▾" : "▸";
    }

    private void OnToggleExpandedClick(object sender, RoutedEventArgs e)
    {
        _userToggledExpanded = true;
        ApplyExpandedState(!_isExpanded);
    }

    private void OnNewChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_checklistStore is null || _workspaceId is null || _groupId is null) return;

        int nextNumber = _checklistStore.GetGroupChecklists(_workspaceId, _groupId).Count + 1;
        string? name = PromptTextDialog("New Custom Checklist", "Checklist name:", $"Checklist {nextNumber}");
        if (string.IsNullOrWhiteSpace(name)) return;

        var created = _checklistStore.CreateGroupChecklist(_workspaceId, _groupId, name);
        _activeChecklistId = created.Id;
        _userToggledExpanded = true;
        _isExpanded = true;
        ChecklistsChanged?.Invoke(this, EventArgs.Empty);
        StatusChanged?.Invoke(this, $"Created checklist '{created.Name}'");
        Refresh();
        txt_gc_new_item.Focus();
    }

    private void OnRenameChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_checklistStore is null || _workspaceId is null || _groupId is null || _activeChecklistId is null) return;
        var current = _checklistStore.GetGroupChecklists(_workspaceId, _groupId)
            .FirstOrDefault(c => c.Id == _activeChecklistId);
        if (current is null) return;

        string? newName = PromptTextDialog("Rename Checklist", "New checklist name:", current.Name);
        if (string.IsNullOrWhiteSpace(newName)) return;

        _checklistStore.RenameGroupChecklist(_workspaceId, _groupId, current.Id, newName);
        ChecklistsChanged?.Invoke(this, EventArgs.Empty);
        StatusChanged?.Invoke(this, $"Renamed checklist to '{newName.Trim()}'");
        Refresh();
    }

    private void OnCopyChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_checklistStore is null || _workspaceId is null || _groupId is null || _activeChecklistId is null) return;
        var current = _checklistStore.GetGroupChecklists(_workspaceId, _groupId)
            .FirstOrDefault(c => c.Id == _activeChecklistId);
        if (current is null) return;

        var targets = GetCopyTargets();
        if (targets.Count == 0)
        {
            StatusChanged?.Invoke(this, "Create another Pinned Group first to copy a checklist.");
            return;
        }

        var dlg = new CopyChecklistDialog(current.Name, targets)
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() != true || dlg.SelectedTarget is null) return;

        var target = dlg.SelectedTarget;
        var copied = _checklistStore.CopyChecklistToGroup(
            _workspaceId,
            _groupId,
            current.Id,
            target.WorkspaceId,
            target.GroupId,
            resetDoneStatus: dlg.ResetDoneStatus);

        if (copied is not null)
        {
            ChecklistsChanged?.Invoke(this, EventArgs.Empty);
            StatusChanged?.Invoke(this, $"Copied checklist '{current.Name}' to '{target.DisplayName}'");
        }
    }

    private void OnDeleteChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_checklistStore is null || _workspaceId is null || _groupId is null || _activeChecklistId is null) return;
        var current = _checklistStore.GetGroupChecklists(_workspaceId, _groupId)
            .FirstOrDefault(c => c.Id == _activeChecklistId);
        if (current is null) return;

        _checklistStore.DeleteGroupChecklist(_workspaceId, _groupId, current.Id);
        _activeChecklistId = null;
        ChecklistsChanged?.Invoke(this, EventArgs.Empty);
        StatusChanged?.Invoke(this, $"Deleted checklist '{current.Name}'");
        Refresh();
    }

    private void OnAddItemClick(object sender, RoutedEventArgs e) => AddItem();

    private void OnNewItemKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            AddItem();
        }
    }

    private void AddItem()
    {
        if (_checklistStore is null || _workspaceId is null || _groupId is null || _activeChecklistId is null) return;
        string text = txt_gc_new_item.Text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;

        _checklistStore.AddGroupChecklistItem(_workspaceId, _groupId, _activeChecklistId, text);
        txt_gc_new_item.Clear();
        ChecklistsChanged?.Invoke(this, EventArgs.Empty);
        Refresh();
        txt_gc_new_item.Focus();
    }

    private List<CopyChecklistDialog.TargetGroupOption> GetCopyTargets()
    {
        var results = new List<CopyChecklistDialog.TargetGroupOption>();
        if (_appData is null || _workspaceId is null || _groupId is null) return results;

        var activeWs = _appData.State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, _workspaceId, StringComparison.Ordinal));
        if (activeWs is not null)
        {
            foreach (var group in activeWs.PinnedGroups)
            {
                if (string.Equals(group.Id, _groupId, StringComparison.Ordinal)) continue;
                results.Add(new CopyChecklistDialog.TargetGroupOption(activeWs.Id, group.Id, group.Name));
            }
        }

        foreach (var ws in _appData.State.Workspaces)
        {
            if (string.Equals(ws.Id, _workspaceId, StringComparison.Ordinal)) continue;
            foreach (var group in ws.PinnedGroups)
            {
                results.Add(new CopyChecklistDialog.TargetGroupOption(ws.Id, group.Id, $"{ws.Name} / {group.Name}"));
            }
        }

        return results;
    }

    private string? PromptTextDialog(string title, string label, string initialValue)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 350,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this)
        };
        dialog.SetResourceReference(BackgroundProperty, "BgPrimaryBrush");
        dialog.SetResourceReference(ForegroundProperty, "TextPrimaryBrush");

        var panel = new StackPanel { Margin = new Thickness(14) };
        var lbl = new TextBlock { Text = label, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
        lbl.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");

        var txt = new TextBox
        {
            Text = initialValue,
            Style = (Style)FindResource("sc_input"),
            Tag = "sc_input"
        };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        var btnCancel = new Button { Content = "Cancel", Style = (Style)FindResource("sc_btn"), Tag = "sc_btn", IsCancel = true, MinWidth = 72 };
        var btnOk = new Button { Content = "OK", Style = (Style)FindResource("sc_btn_primary"), Tag = "sc_btn_primary", IsDefault = true, MinWidth = 72, Margin = new Thickness(6, 0, 0, 0) };
        btnOk.Click += (_, _) => dialog.DialogResult = true;

        actions.Children.Add(btnCancel);
        actions.Children.Add(btnOk);
        panel.Children.Add(lbl);
        panel.Children.Add(txt);
        panel.Children.Add(actions);
        dialog.Content = panel;
        dialog.Loaded += (_, _) =>
        {
            txt.Focus();
            txt.SelectAll();
        };

        return dialog.ShowDialog() == true ? txt.Text.Trim() : null;
    }
}
