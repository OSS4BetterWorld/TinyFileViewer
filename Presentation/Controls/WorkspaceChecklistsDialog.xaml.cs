using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class WorkspaceChecklistsDialog : Window
{
    private readonly IAppDataStore _appData;
    private readonly IChecklistStore _checklistStore;
    private readonly string _workspaceId;
    private string? _selectedChecklistId;
    private bool _isSyncingViewControls;
    private Checklist? _lastSelectedChecklist;
    private ChecklistViewMode? _lastRenderedEffectiveMode;
    public bool HasChanges { get; private set; }

    public WorkspaceChecklistsDialog(IAppDataStore appData, IChecklistStore checklistStore, string workspaceId)
    {
        InitializeComponent();
        _appData = appData;
        _checklistStore = checklistStore;
        _workspaceId = workspaceId;

        cmb_ws_cl_columns.ItemsSource = ChecklistLayoutBuilder.SupportedColumnCounts;
        cmb_ws_cl_columns.SelectedItem = ChecklistService.DefaultColumnCount;

        var ws = _appData.State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
        lbl_ws_cl_title.Text = ws is null ? "Workspace Checklists" : $"Workspace Checklists — {ws.Name}";

        Refresh();
    }

    private Workspace? GetWorkspace()
        => _appData.State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, _workspaceId, StringComparison.Ordinal));

    private void Refresh()
    {
        var ws = GetWorkspace();
        sp_ws_cl_list.Children.Clear();
        grid_ws_cl_items.Children.Clear();
        grid_ws_cl_items.ColumnDefinitions.Clear();
        grid_ws_cl_items.RowDefinitions.Clear();

        if (ws is null)
        {
            lbl_ws_cl_selected_name.Text = "Workspace not found";
            SetDetailControlsEnabled(false);
            return;
        }

        var checklists = _checklistStore.GetWorkspaceChecklists(_workspaceId);
        var defaultChecklist = _checklistStore.GetWorkspaceDefaultChecklist(_workspaceId);

        if (_selectedChecklistId is null || !checklists.Any(c => c.Id == _selectedChecklistId))
        {
            _selectedChecklistId = defaultChecklist?.Id ?? checklists.FirstOrDefault()?.Id;
        }

        if (checklists.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "No workspace checklists yet. Add one below — the first checklist automatically becomes the default.",
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 6, 4, 6)
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            sp_ws_cl_list.Children.Add(empty);
        }
        else
        {
            foreach (var cl in checklists)
            {
                bool isSelected = string.Equals(cl.Id, _selectedChecklistId, StringComparison.Ordinal);
                bool isDefault = defaultChecklist is not null && string.Equals(cl.Id, defaultChecklist.Id, StringComparison.Ordinal);

                var rowBtn = new Button
                {
                    Style = (Style)FindResource(isSelected ? "sc_btn_primary" : "sc_btn"),
                    Tag = isSelected ? "sc_btn_primary" : "sc_btn",
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(0, 0, 0, 5),
                    Padding = new Thickness(10, 7, 10, 7)
                };

                var dock = new DockPanel { LastChildFill = true };
                if (isDefault)
                {
                    var defTag = new TextBlock
                    {
                        Text = "DEFAULT",
                        FontSize = 9.5,
                        FontWeight = FontWeights.Bold,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 0, 0)
                    };
                    if (!isSelected)
                    {
                        defTag.SetResourceReference(TextBlock.ForegroundProperty, "AccentHoverBrush");
                    }
                    DockPanel.SetDock(defTag, Dock.Right);
                    dock.Children.Add(defTag);
                }

                var countText = new TextBlock
                {
                    Text = $"({cl.Items.Count})",
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center,
                    Opacity = 0.8,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                DockPanel.SetDock(countText, Dock.Right);
                dock.Children.Add(countText);

                var nameText = new TextBlock
                {
                    Text = cl.Name,
                    FontSize = 12,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                dock.Children.Add(nameText);

                rowBtn.Content = dock;
                string clId = cl.Id;
                rowBtn.Click += (_, _) =>
                {
                    _selectedChecklistId = clId;
                    Refresh();
                };
                sp_ws_cl_list.Children.Add(rowBtn);
            }
        }

        var selected = checklists.FirstOrDefault(c => c.Id == _selectedChecklistId);
        bool hasSelected = selected is not null;
        bool isSelectedDefault = selected is not null && defaultChecklist is not null &&
            string.Equals(selected.Id, defaultChecklist.Id, StringComparison.Ordinal);

        lbl_ws_cl_selected_name.Text = selected?.Name ?? "No checklist selected";
        badge_ws_cl_default.Visibility = isSelectedDefault ? Visibility.Visible : Visibility.Collapsed;
        SetDetailControlsEnabled(hasSelected);
        btn_ws_cl_set_default.IsEnabled = hasSelected && !isSelectedDefault;
        btn_ws_cl_apply_all.IsEnabled = defaultChecklist is not null;

        if (selected is null)
        {
            _lastSelectedChecklist = null;
            _lastRenderedEffectiveMode = null;
            var hint = new TextBlock
            {
                Text = "Create or select a checklist on the left to manage its todo items.",
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 12, 4, 4)
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            grid_ws_cl_items.Children.Add(hint);
            return;
        }

        _lastSelectedChecklist = selected;

        if (selected.Items.Count == 0)
        {
            _lastRenderedEffectiveMode = selected.ViewMode;
            SyncViewModeControls(selected, selected.ViewMode);
            var emptyItems = new TextBlock
            {
                Text = "No items yet. Add a todo item below.",
                FontSize = 12,
                Margin = new Thickness(4, 10, 4, 4)
            };
            emptyItems.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            grid_ws_cl_items.Children.Add(emptyItems);
            return;
        }

        var itemElements = selected.Items.Select(item => BuildTemplateItemRow(selected.Id, item)).ToList();
        var effectiveMode = ChecklistLayoutBuilder.ResolveEffectiveViewMode(selected, sv_ws_cl_items, itemElements);
        _lastRenderedEffectiveMode = effectiveMode;
        SyncViewModeControls(selected, effectiveMode);
        ChecklistLayoutBuilder.PopulateItems(grid_ws_cl_items, itemElements, effectiveMode, selected.ColumnCount);
    }

    private void SyncViewModeControls(Checklist checklist, ChecklistViewMode effectiveMode)
    {
        bool isAuto = checklist.AutoSwitchToColumns;
        bool isColumnsEffective = effectiveMode == ChecklistViewMode.Columns;

        btn_ws_cl_view_auto.Style = (Style)FindResource(isAuto ? "sc_btn_primary" : "sc_btn");
        btn_ws_cl_view_auto.Tag = isAuto ? "sc_btn_primary" : "sc_btn";
        btn_ws_cl_view_list.Style = (Style)FindResource(!isAuto && checklist.ViewMode == ChecklistViewMode.List ? "sc_btn_primary" : "sc_btn");
        btn_ws_cl_view_list.Tag = !isAuto && checklist.ViewMode == ChecklistViewMode.List ? "sc_btn_primary" : "sc_btn";
        btn_ws_cl_view_columns.Style = (Style)FindResource(!isAuto && checklist.ViewMode == ChecklistViewMode.Columns ? "sc_btn_primary" : "sc_btn");
        btn_ws_cl_view_columns.Tag = !isAuto && checklist.ViewMode == ChecklistViewMode.Columns ? "sc_btn_primary" : "sc_btn";
        cmb_ws_cl_columns.Visibility = isColumnsEffective ? Visibility.Visible : Visibility.Collapsed;

        _isSyncingViewControls = true;
        try
        {
            cmb_ws_cl_columns.SelectedItem = ChecklistService.ClampColumnCount(checklist.ColumnCount);
        }
        finally
        {
            _isSyncingViewControls = false;
        }
    }

    private void OnViewAutoClick(object sender, RoutedEventArgs e)
        => SetSelectedChecklistViewMode(ChecklistViewMode.List, autoSwitchToColumns: true);

    private void OnViewListClick(object sender, RoutedEventArgs e)
        => SetSelectedChecklistViewMode(ChecklistViewMode.List, autoSwitchToColumns: false);

    private void OnViewColumnsClick(object sender, RoutedEventArgs e)
        => SetSelectedChecklistViewMode(ChecklistViewMode.Columns, autoSwitchToColumns: false);

    private void OnColumnCountSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingViewControls) return;
        if (cmb_ws_cl_columns.SelectedItem is int colCount && _lastSelectedChecklist is not null)
        {
            SetSelectedChecklistViewMode(
                _lastSelectedChecklist.AutoSwitchToColumns ? _lastSelectedChecklist.ViewMode : ChecklistViewMode.Columns,
                columnCount: colCount,
                autoSwitchToColumns: _lastSelectedChecklist.AutoSwitchToColumns);
        }
    }

    private void OnItemsViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_lastSelectedChecklist is null || !_lastSelectedChecklist.AutoSwitchToColumns || _lastSelectedChecklist.Items.Count <= 1)
        {
            return;
        }

        var itemElements = _lastSelectedChecklist.Items.Select(item => BuildTemplateItemRow(_lastSelectedChecklist.Id, item)).ToList();
        var effectiveMode = ChecklistLayoutBuilder.ResolveEffectiveViewMode(_lastSelectedChecklist, sv_ws_cl_items, itemElements);
        if (effectiveMode != _lastRenderedEffectiveMode)
        {
            _lastRenderedEffectiveMode = effectiveMode;
            SyncViewModeControls(_lastSelectedChecklist, effectiveMode);
            ChecklistLayoutBuilder.PopulateItems(grid_ws_cl_items, itemElements, effectiveMode, _lastSelectedChecklist.ColumnCount);
        }
    }

    private void SetSelectedChecklistViewMode(
        ChecklistViewMode mode,
        int? columnCount = null,
        bool? autoSwitchToColumns = null)
    {
        if (_selectedChecklistId is null) return;
        _checklistStore.SetWorkspaceChecklistViewMode(_workspaceId, _selectedChecklistId, mode, columnCount, autoSwitchToColumns);
        HasChanges = true;
        Refresh();
    }

    private UIElement BuildTemplateItemRow(string checklistId, ChecklistItem item)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 0, 0, 5),
            BorderThickness = new Thickness(1),
            Tag = item.DoneStatus ? "sc_ws_cl_item_row sc_checklist_item_done" : "sc_ws_cl_item_row"
        };
        if (item.DoneStatus)
        {
            border.SetResourceReference(Border.BackgroundProperty, "ChecklistDoneBgBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "ChecklistDoneBorderBrush");
        }
        else
        {
            border.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
            border.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
        }

        var dock = new DockPanel { LastChildFill = true };

        var btnRemove = new Button
        {
            Content = "×",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(6, 0, 0, 0),
            ToolTip = "Remove item"
        };
        DockPanel.SetDock(btnRemove, Dock.Right);
        string itemId = item.Id;
        btnRemove.Click += (_, _) =>
        {
            _checklistStore.RemoveWorkspaceChecklistItem(_workspaceId, checklistId, itemId);
            HasChanges = true;
            lbl_ws_cl_status.Text = "Removed item.";
            Refresh();
        };
        dock.Children.Add(btnRemove);

        var chk = new CheckBox
        {
            IsChecked = item.DoneStatus,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            Tag = "sc_checkbox",
            ToolTip = "Template default Done status (applied as unchecked when cloned to groups)"
        };
        chk.Click += (_, _) =>
        {
            _checklistStore.UpdateWorkspaceChecklistItem(_workspaceId, checklistId, itemId, doneStatus: chk.IsChecked == true);
            HasChanges = true;
            Refresh();
        };
        DockPanel.SetDock(chk, Dock.Left);
        dock.Children.Add(chk);

        var txt = new TextBox
        {
            Text = item.Text,
            Style = (Style)FindResource("sc_input"),
            Tag = "sc_input",
            Padding = new Thickness(6, 3, 6, 3)
        };
        if (item.DoneStatus)
        {
            txt.SetResourceReference(Control.ForegroundProperty, "ChecklistDoneFgBrush");
            txt.SetResourceReference(Control.BorderBrushProperty, "ChecklistDoneBorderBrush");
        }
        void CommitText()
        {
            string trimmed = txt.Text.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed) && !string.Equals(trimmed, item.Text, StringComparison.Ordinal))
            {
                _checklistStore.UpdateWorkspaceChecklistItem(_workspaceId, checklistId, itemId, text: trimmed);
                HasChanges = true;
                lbl_ws_cl_status.Text = "Updated item.";
                Refresh();
            }
            else
            {
                txt.Text = item.Text;
            }
        }
        txt.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                CommitText();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                txt.Text = item.Text;
                Keyboard.ClearFocus();
            }
        };
        txt.LostKeyboardFocus += (_, _) => CommitText();
        dock.Children.Add(txt);

        border.Child = dock;
        return border;
    }

    private void SetDetailControlsEnabled(bool enabled)
    {
        btn_ws_cl_view_auto.IsEnabled = enabled;
        btn_ws_cl_view_list.IsEnabled = enabled;
        btn_ws_cl_view_columns.IsEnabled = enabled;
        cmb_ws_cl_columns.IsEnabled = enabled;
        btn_ws_cl_rename.IsEnabled = enabled;
        btn_ws_cl_copy.IsEnabled = enabled &&
            CopyChecklistDialog.BuildTargetsForWorkspaceSource(_appData.State, _workspaceId).Count > 0;
        btn_ws_cl_delete.IsEnabled = enabled;
        txt_ws_cl_new_item.IsEnabled = enabled;
        btn_ws_cl_add_item.IsEnabled = enabled;
    }

    private void OnAddChecklistClick(object sender, RoutedEventArgs e) => AddChecklist();

    private void OnNewChecklistKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            AddChecklist();
        }
    }

    private void AddChecklist()
    {
        string name = txt_ws_cl_new_name.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"Checklist {_checklistStore.GetWorkspaceChecklists(_workspaceId).Count + 1}";
        }

        var created = _checklistStore.CreateWorkspaceChecklist(_workspaceId, name);
        _selectedChecklistId = created.Id;
        txt_ws_cl_new_name.Clear();
        HasChanges = true;
        bool isDef = _checklistStore.GetWorkspaceDefaultChecklist(_workspaceId)?.Id == created.Id;
        lbl_ws_cl_status.Text = isDef
            ? $"Created '{created.Name}' as default and applied to all Pinned Groups."
            : $"Created checklist '{created.Name}'.";
        Refresh();
        txt_ws_cl_new_item.Focus();
    }

    private void OnSetDefaultClick(object sender, RoutedEventArgs e)
    {
        if (_selectedChecklistId is null) return;
        _checklistStore.SetWorkspaceDefaultChecklist(_workspaceId, _selectedChecklistId);
        HasChanges = true;
        lbl_ws_cl_status.Text = "Updated default checklist and applied it to all Pinned Groups.";
        Refresh();
    }

    private void OnApplyDefaultToAllClick(object sender, RoutedEventArgs e)
    {
        int applied = _checklistStore.ApplyWorkspaceDefaultChecklistToAllGroups(_workspaceId);
        HasChanges = HasChanges || applied > 0;
        lbl_ws_cl_status.Text = applied > 0
            ? $"Applied/synced default checklist to {applied} Pinned Group(s)."
            : "All Pinned Groups are already up to date with the default checklist.";
        Refresh();
    }

    private void OnRenameChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_selectedChecklistId is null) return;
        var current = _checklistStore.GetWorkspaceChecklists(_workspaceId)
            .FirstOrDefault(c => c.Id == _selectedChecklistId);
        if (current is null) return;

        string? newName = PromptTextDialog("Rename Checklist", "New checklist name:", current.Name);
        if (string.IsNullOrWhiteSpace(newName)) return;

        _checklistStore.RenameWorkspaceChecklist(_workspaceId, current.Id, newName);
        HasChanges = true;
        lbl_ws_cl_status.Text = $"Renamed checklist to '{newName.Trim()}'.";
        Refresh();
    }

    private void OnCopyChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_selectedChecklistId is null) return;
        var current = _checklistStore.GetWorkspaceChecklists(_workspaceId)
            .FirstOrDefault(c => c.Id == _selectedChecklistId);
        if (current is null) return;

        var targets = CopyChecklistDialog.BuildTargetsForWorkspaceSource(_appData.State, _workspaceId);
        if (targets.Count == 0)
        {
            lbl_ws_cl_status.Text = "No target Workspace or Pinned Group available.";
            return;
        }

        var dlg = new CopyChecklistDialog(current.Name, targets)
        {
            Owner = this
        };
        if (dlg.ShowDialog() != true || dlg.SelectedTarget is null) return;

        var target = dlg.SelectedTarget;
        Checklist? copied = target.Kind == CopyChecklistTargetKind.Workspace
            ? _checklistStore.CopyWorkspaceChecklistToWorkspace(
                _workspaceId,
                current.Id,
                target.WorkspaceId,
                resetDoneStatus: dlg.ResetDoneStatus)
            : _checklistStore.CopyWorkspaceChecklistToGroup(
                _workspaceId,
                current.Id,
                target.WorkspaceId,
                target.GroupId!,
                resetDoneStatus: dlg.ResetDoneStatus);

        if (copied is not null)
        {
            HasChanges = true;
            lbl_ws_cl_status.Text = $"Copied '{current.Name}' to '{target.DisplayName}'.";
            Refresh();
        }
    }

    private void OnDeleteChecklistClick(object sender, RoutedEventArgs e)
    {
        if (_selectedChecklistId is null) return;
        var current = _checklistStore.GetWorkspaceChecklists(_workspaceId)
            .FirstOrDefault(c => c.Id == _selectedChecklistId);
        if (current is null) return;

        var result = MessageBox.Show(
            this,
            $"Delete workspace checklist '{current.Name}'?\n\nExisting copies in Pinned Groups will be kept as standalone checklists so no checked progress is lost.",
            "Delete Workspace Checklist",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        _checklistStore.DeleteWorkspaceChecklist(_workspaceId, current.Id);
        _selectedChecklistId = null;
        HasChanges = true;
        lbl_ws_cl_status.Text = $"Deleted '{current.Name}'.";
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
        if (_selectedChecklistId is null) return;
        string text = txt_ws_cl_new_item.Text.Trim();
        if (string.IsNullOrWhiteSpace(text)) return;

        _checklistStore.AddWorkspaceChecklistItem(_workspaceId, _selectedChecklistId, text);
        txt_ws_cl_new_item.Clear();
        HasChanges = true;
        lbl_ws_cl_status.Text = "Added item.";
        Refresh();
        txt_ws_cl_new_item.Focus();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private string? PromptTextDialog(string title, string label, string initialValue)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 360,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this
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
