using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public sealed class OpenFileRequestEventArgs(string filePath, bool activateTab = true) : EventArgs
{
    public string FilePath { get; } = filePath;
    public bool ActivateTab { get; } = activateTab;
}

public partial class DocumentCenterControl : UserControl
{
    private sealed record SortOptionItem(PinnedSortMode Mode, string Label)
    {
        public override string ToString() => Label;
    }

    private sealed record PinnedCardEntry(string FilePath, Border Card, Color? HighlightColor);

    private IAppDataStore? _appData;
    private IChecklistStore? _checklistStore;
    private IFileTypeDetector? _fileTypeDetector;
    private string? _activeGroupId;
    private string? _renamingGroupId;
    private bool _isHandlingRenameCommit;
    private bool _isSyncingSortCombo;
    private Popup? _activeColorPickerPopup;
    private Popup? _activeShareGroupPopup;
    private readonly PinnedSelectionModel _pinnedSelection = new();
    private readonly List<PinnedCardEntry> _pinnedCardEntries = [];
    private List<string> _visiblePinnedPaths = [];
    private bool _isPointerTracking;
    private bool _isMarqueeDragging;
    private Point _pointerDownPoint;
    private string? _pointerDownCardPath;
    private IReadOnlySet<string>? _marqueeBaselineSelection;

    public event EventHandler<OpenFileRequestEventArgs>? OpenFileRequested;
    public event EventHandler<IReadOnlyList<string>>? OpenMultipleFilesRequested;
    public event EventHandler<(string LeftPath, string RightPath)>? CompareFilesRequested;
    public event EventHandler<IReadOnlyList<string>>? RenameFilesRequested;
    public event EventHandler<string>? StatusChanged;
    public event EventHandler? PinnedFilesChanged;

    public string? ActiveGroupId => _activeGroupId;

    public DocumentCenterControl()
    {
        InitializeComponent();
        InitializeSortSelector();
    }

    private void InitializeSortSelector()
    {
        _isSyncingSortCombo = true;
        try
        {
            cmb_dc_pinned_sort.ItemsSource = new[]
            {
                new SortOptionItem(PinnedSortMode.Default, "Default"),
                new SortOptionItem(PinnedSortMode.TypeAsc, "Type (A → Z)"),
                new SortOptionItem(PinnedSortMode.TypeDesc, "Type (Z → A)")
            };
            cmb_dc_pinned_sort.SelectedIndex = 0;
        }
        finally
        {
            _isSyncingSortCombo = false;
        }
    }

    private void SyncSortSelector(PinnedSortMode mode)
    {
        _isSyncingSortCombo = true;
        try
        {
            if (cmb_dc_pinned_sort.ItemsSource is IEnumerable<SortOptionItem> items)
            {
                cmb_dc_pinned_sort.SelectedItem = items.FirstOrDefault(i => i.Mode == mode) ?? items.FirstOrDefault();
            }
        }
        finally
        {
            _isSyncingSortCombo = false;
        }
    }

    public void Initialize(IAppDataStore appData, IFileTypeDetector fileTypeDetector)
    {
        _appData = appData;
        _checklistStore = appData as IChecklistStore;
        _fileTypeDetector = fileTypeDetector;
        _activeGroupId ??= _appData.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
        ctrl_dc_group_checklists.StatusChanged -= OnGroupChecklistsStatusChanged;
        ctrl_dc_group_checklists.StatusChanged += OnGroupChecklistsStatusChanged;
        Refresh();
    }

    private void OnGroupChecklistsStatusChanged(object? sender, string message)
        => StatusChanged?.Invoke(this, message);

    public void OnWorkspaceChanged()
    {
        if (_appData is null) return;
        CloseColorPickerPopup();
        CloseShareGroupPopup();
        _renamingGroupId = null;
        _pinnedSelection.Clear();
        _activeGroupId = _appData.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
        Refresh();
    }

    public void Refresh()
    {
        if (_appData is null) return;

        var workspace = _appData.GetActiveWorkspace();
        var groups = workspace.PinnedGroups;
        if (_activeGroupId is null || !groups.Any(g => g.Id == _activeGroupId))
        {
            _activeGroupId = groups.FirstOrDefault()?.Id;
        }

        RenderRecentList();
        RenderGroupTabs();
        RenderPinnedFiles();
    }

    private void RenderRecentList()
    {
        sp_recent_list.Children.Clear();
        if (_appData is null) return;

        string filter = txt_dc_filter.Text.Trim();
        var recents = _appData.State.RecentDocuments
            .Where(r => string.IsNullOrEmpty(filter) ||
                        Path.GetFileName(r.FilePath).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        r.FilePath.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (recents.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = "No recent documents yet. Click 'Open File...' in the top bar or drag & drop a file.",
                FontSize = 12,
                Margin = new Thickness(4, 12, 4, 4),
                TextWrapping = TextWrapping.Wrap
            };
            emptyText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            sp_recent_list.Children.Add(emptyText);
            return;
        }

        foreach (var entry in recents)
        {
            sp_recent_list.Children.Add(BuildRecentRow(entry));
        }
    }

    private UIElement BuildRecentRow(RecentDocumentEntry entry)
    {
        string? highlightHex = _appData?.GetFileHighlightColor(entry.FilePath, _activeGroupId);
        Color? highlightColor = HighlightBrushHelper.TryParseHexColor(highlightHex);

        var border = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 6),
            Tag = "sc_recent_row"
        };
        HighlightBrushHelper.ApplyRowHighlightBorder(border, highlightColor);

        var dock = new DockPanel { LastChildFill = true };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Right);

        var btnOpen = new Button
        {
            Content = "Open",
            Style = (Style)FindResource("sc_btn_primary"),
            Tag = "sc_btn_primary",
            Padding = new Thickness(8, 3, 8, 3),
            ToolTip = "Click to open • Shift+Click to open in background (stay in Document Center)"
        };
        btnOpen.Click += (_, _) => RequestOpenFile(entry.FilePath);

        var btnPin = new Button { Content = "Pin", Style = (Style)FindResource("sc_btn"), Tag = "sc_btn", Padding = new Thickness(8, 3, 8, 3), ToolTip = "Pin to active group" };
        btnPin.Click += (_, _) =>
        {
            if (_appData is null || _activeGroupId is null) return;
            _appData.PinFileToGroup(_activeGroupId, entry.FilePath);
            Refresh();
            PinnedFilesChanged?.Invoke(this, EventArgs.Empty);
            StatusChanged?.Invoke(this, $"Pinned {Path.GetFileName(entry.FilePath)}");
        };

        var btnRemove = new Button { Content = "×", Style = (Style)FindResource("sc_btn"), Tag = "sc_btn", Padding = new Thickness(7, 3, 7, 3), ToolTip = "Remove from recent" };
        btnRemove.Click += (_, _) =>
        {
            _appData?.RemoveRecentDocument(entry.FilePath);
            Refresh();
        };

        actions.Children.Add(btnOpen);
        actions.Children.Add(btnPin);
        actions.Children.Add(btnRemove);
        dock.Children.Add(actions);

        var badge = new Border
        {
            Style = (Style)FindResource("sc_badge"),
            Tag = "sc_badge",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        DockPanel.SetDock(badge, Dock.Left);
        var badgeText = new TextBlock
        {
            Text = entry.Kind.ToString().ToUpperInvariant(),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold
        };
        badgeText.SetResourceReference(TextBlock.ForegroundProperty, "AccentHoverBrush");
        badge.Child = badgeText;
        dock.Children.Add(badge);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameText = new TextBlock
        {
            Text = Path.GetFileName(entry.FilePath),
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        nameText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");

        var pathText = new TextBlock
        {
            Text = entry.FilePath,
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        pathText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");

        info.Children.Add(nameText);
        info.Children.Add(pathText);
        dock.Children.Add(info);

        var recentMenu = new ContextMenu();
        var renameRecentItem = new MenuItem { Header = "Rename File..." };
        renameRecentItem.Click += (_, _) => RenameFilesRequested?.Invoke(this, [entry.FilePath]);
        recentMenu.Items.Add(renameRecentItem);
        border.ContextMenu = recentMenu;

        border.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount >= 2 && !IsDescendantOfButton(e.OriginalSource as DependencyObject))
            {
                RequestOpenFile(entry.FilePath);
                e.Handled = true;
            }
        };
        border.Child = dock;
        return border;
    }

    private void RenderGroupTabs()
    {
        sp_group_tabs.Children.Clear();
        if (_appData is null) return;

        var groups = _appData.GetActiveWorkspace().PinnedGroups;
        bool canDelete = groups.Count > 1;

        foreach (var group in groups)
        {
            string id = group.Id;
            if (string.Equals(id, _renamingGroupId, StringComparison.Ordinal))
            {
                var renameBox = new TextBox
                {
                    Name = "txt_rename_group",
                    Text = group.Name,
                    MinWidth = 110,
                    MaxWidth = 220,
                    Style = (Style)FindResource("sc_input"),
                    Tag = "sc_input",
                    Margin = new Thickness(0, 0, 6, 0),
                    Padding = new Thickness(8, 4, 8, 4),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                string originalName = group.Name;
                renameBox.Loaded += (_, _) =>
                {
                    renameBox.Focus();
                    renameBox.SelectAll();
                };
                renameBox.KeyDown += (_, e) =>
                {
                    if (e.Key == Key.Enter)
                    {
                        e.Handled = true;
                        CommitRenameGroup(id, originalName, renameBox.Text);
                    }
                    else if (e.Key == Key.Escape)
                    {
                        e.Handled = true;
                        CancelRenameGroup();
                    }
                };
                renameBox.LostKeyboardFocus += (_, _) => CommitRenameGroup(id, originalName, renameBox.Text);
                sp_group_tabs.Children.Add(renameBox);
                continue;
            }

            bool isActive = id == _activeGroupId;
            var btn = new Button
            {
                Content = group.Name,
                Style = (Style)FindResource(isActive ? "sc_btn_primary" : "sc_btn"),
                Tag = isActive ? "sc_btn_primary" : "sc_btn",
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(10, 5, 10, 5),
                ToolTip = "Click to switch group, double-click or right-click to rename"
            };
            btn.Click += (_, _) =>
            {
                _activeGroupId = id;
                _renamingGroupId = null;
                _pinnedSelection.Clear();
                RenderGroupTabs();
                RenderPinnedFiles();
            };
            btn.MouseDoubleClick += (_, e) =>
            {
                e.Handled = true;
                BeginRenameGroup(id);
            };

            var menu = new ContextMenu();
            var renameItem = new MenuItem { Header = "Rename Group" };
            renameItem.Click += (_, _) => BeginRenameGroup(id);

            var shareItem = new MenuItem { Header = "Share to Workspace" };
            var shareAllItem = new MenuItem
            {
                Header = "Share All (Public)",
                IsChecked = group.IsPublic
            };
            shareAllItem.Click += (_, _) => ShareGroupToAllWorkspaces(id);
            shareItem.Items.Add(shareAllItem);

            var activeWorkspaceId = _appData.GetActiveWorkspace().Id;
            var otherWorkspaces = _appData.State.Workspaces
                .Where(w => !string.Equals(w.Id, activeWorkspaceId, StringComparison.Ordinal))
                .ToList();
            if (otherWorkspaces.Count > 0)
            {
                shareItem.Items.Add(new Separator());
                foreach (var targetWs in otherWorkspaces)
                {
                    string targetWsId = targetWs.Id;
                    var targetItem = new MenuItem
                    {
                        Header = targetWs.Name,
                        IsChecked = IsGroupSharedToWorkspace(group.Id, targetWs)
                    };
                    targetItem.Click += (_, _) => ShareGroupToWorkspaces(id, [targetWsId]);
                    shareItem.Items.Add(targetItem);
                }
            }

            var deleteItem = new MenuItem { Header = "Delete Group", IsEnabled = canDelete };
            deleteItem.Click += (_, _) => DeleteGroupById(id);

            var groupPaletteItem = new MenuItem
            {
                Header = group.CustomColorPalette.Count > 0 ? "Group Color Palette... (Custom)" : "Group Color Palette..."
            };
            groupPaletteItem.Click += (_, _) => OpenGroupPaletteEditor(activeWorkspaceId, id, group.Name);

            var workspacePaletteItem = new MenuItem { Header = "Workspace Color Palette..." };
            workspacePaletteItem.Click += (_, _) => OpenWorkspacePaletteEditor(activeWorkspaceId);

            var workspaceChecklistsItem = new MenuItem { Header = "Workspace Checklists..." };
            workspaceChecklistsItem.Click += (_, _) => OpenWorkspaceChecklistsDialog();

            menu.Items.Add(renameItem);
            menu.Items.Add(shareItem);
            menu.Items.Add(groupPaletteItem);
            menu.Items.Add(workspacePaletteItem);
            menu.Items.Add(workspaceChecklistsItem);
            menu.Items.Add(deleteItem);
            btn.ContextMenu = menu;
            if (group.IsPublic)
            {
                btn.ToolTip = "Shared to all workspaces (Public)";
            }

            sp_group_tabs.Children.Add(btn);
        }

        btn_dc_rename_group.IsEnabled = _activeGroupId is not null && groups.Count > 0;
        btn_dc_share_group.IsEnabled = _activeGroupId is not null && groups.Count > 0;
        btn_dc_share_group.ToolTip = "Share active pinned group to workspaces or All (Public)";
        btn_dc_delete_group.IsEnabled = canDelete;
    }

    private void RenderPinnedFiles()
    {
        CloseColorPickerPopup();
        EndPointerTracking();
        sp_pinned_files.Children.Clear();
        _pinnedCardEntries.Clear();
        if (_appData is null || _activeGroupId is null) return;

        var group = _appData.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == _activeGroupId);
        if (group is null) return;

        BindGroupChecklists();
        SyncSortSelector(group.SortMode);

        string filter = txt_dc_filter.Text.Trim();
        var filtered = group.FilePaths
            .Where(p => string.IsNullOrEmpty(filter) ||
                        Path.GetFileName(p).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        p.Contains(filter, StringComparison.OrdinalIgnoreCase));
        var files = PinnedDocumentSorter.Sort(filtered, group.SortMode, _fileTypeDetector).ToList();

        _visiblePinnedPaths = files;
        _pinnedSelection.PruneTo(group.FilePaths);

        btn_dc_open_group_tabs.IsEnabled = group.FilePaths.Count > 0;
        bar_dc_pinned_multiselect.Visibility = files.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        SyncMultiSelectToolbarState();

        if (files.Count == 0)
        {
            var emptyText = new TextBlock
            {
                Text = "No pinned files in this group. Click 'Pin' on a recent file or '+ Pin File to Group'.",
                FontSize = 12,
                Margin = new Thickness(4, 12, 4, 4),
                TextWrapping = TextWrapping.Wrap
            };
            emptyText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            sp_pinned_files.Children.Add(emptyText);
            return;
        }

        foreach (string path in files)
        {
            sp_pinned_files.Children.Add(BuildPinnedRow(group.Id, path));
        }
    }

    private void BindGroupChecklists()
    {
        if (_appData is null || _checklistStore is null)
        {
            ctrl_dc_group_checklists.Visibility = Visibility.Collapsed;
            return;
        }

        ctrl_dc_group_checklists.Visibility = Visibility.Visible;
        var activeWorkspace = _appData.GetActiveWorkspace();
        ctrl_dc_group_checklists.Bind(_appData, _checklistStore, activeWorkspace.Id, _activeGroupId);
    }

    private void OnManageWorkspaceChecklistsClick(object sender, RoutedEventArgs e)
        => OpenWorkspaceChecklistsDialog();

    private void OpenWorkspaceChecklistsDialog()
    {
        if (_appData is null || _checklistStore is null) return;
        var ws = _appData.GetActiveWorkspace();
        var dlg = new WorkspaceChecklistsDialog(_appData, _checklistStore, ws.Id)
        {
            Owner = Window.GetWindow(this)
        };
        dlg.ShowDialog();
        if (dlg.HasChanges)
        {
            Refresh();
            StatusChanged?.Invoke(this, $"Updated checklists for workspace '{ws.Name}'");
        }
    }

    private UIElement BuildPinnedRow(string groupId, string filePath)
    {
        string? highlightHex = _appData?.GetPinnedFileHighlightColor(groupId, filePath);
        Color? highlightColor = HighlightBrushHelper.TryParseHexColor(highlightHex);

        var border = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 6),
            Tag = "sc_pinned_card",
            Cursor = Cursors.Hand,
            ToolTip = "Click to select • Shift+Click for range • Ctrl+Click to toggle • Drag to select range • Double-click to open (Shift+Double-click to stay in Document Center)"
        };
        ApplyPinnedCardVisualState(border, highlightColor, _pinnedSelection.IsSelected(filePath));
        _pinnedCardEntries.Add(new PinnedCardEntry(filePath, border, highlightColor));

        var dock = new DockPanel { LastChildFill = true };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Right);

        var colorDot = new Border
        {
            Width = 12,
            Height = 12,
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1.5)
        };
        if (highlightColor.HasValue)
        {
            colorDot.Background = new SolidColorBrush(highlightColor.Value);
            colorDot.BorderBrush = new SolidColorBrush(Color.FromArgb(140, 255, 255, 255));
        }
        else
        {
            colorDot.Background = Brushes.Transparent;
            colorDot.SetResourceReference(Border.BorderBrushProperty, "TextMutedBrush");
        }

        var btnColor = new Button
        {
            Content = colorDot,
            Style = (Style)FindResource("sc_color_btn"),
            Tag = "sc_color_btn",
            Margin = new Thickness(0, 0, 4, 0),
            ToolTip = highlightColor.HasValue
                ? $"Highlight: {PinnedFileHighlightPalette.GetDisplayName(highlightHex)} (click to change)"
                : "Set highlight color"
        };
        btnColor.Click += (_, _) => OpenHighlightColorPicker(btnColor, groupId, filePath, highlightHex);

        var btnOpen = new Button
        {
            Content = "Open",
            Style = (Style)FindResource("sc_btn_primary"),
            Tag = "sc_btn_primary",
            Padding = new Thickness(8, 3, 8, 3),
            ToolTip = "Click to open • Shift+Click to open in background (stay in Document Center)"
        };
        btnOpen.Click += (_, _) => RequestOpenFile(filePath);

        var btnUnpin = new Button { Content = "Unpin", Style = (Style)FindResource("sc_btn"), Tag = "sc_btn", Padding = new Thickness(8, 3, 8, 3) };
        btnUnpin.Click += (_, _) =>
        {
            _pinnedSelection.Remove(filePath);
            _appData?.UnpinFileFromGroup(groupId, filePath);
            Refresh();
            PinnedFilesChanged?.Invoke(this, EventArgs.Empty);
        };

        actions.Children.Add(btnColor);
        actions.Children.Add(btnOpen);
        actions.Children.Add(btnUnpin);
        dock.Children.Add(actions);

        var kind = _fileTypeDetector?.Detect(filePath) ?? FileKind.Text;
        var badge = new Border
        {
            Style = (Style)FindResource("sc_badge"),
            Tag = "sc_badge",
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        DockPanel.SetDock(badge, Dock.Left);
        var badgeText = new TextBlock
        {
            Text = kind.ToString().ToUpperInvariant(),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold
        };
        badgeText.SetResourceReference(TextBlock.ForegroundProperty, "AccentHoverBrush");
        badge.Child = badgeText;
        dock.Children.Add(badge);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameText = new TextBlock
        {
            Text = Path.GetFileName(filePath),
            FontWeight = FontWeights.SemiBold,
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        nameText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");

        var pathText = new TextBlock
        {
            Text = filePath,
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        pathText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");

        info.Children.Add(nameText);
        info.Children.Add(pathText);
        dock.Children.Add(info);

        border.ContextMenu = BuildPinnedRowContextMenu(groupId, filePath, highlightHex);
        border.ContextMenuOpening += (_, _) => border.ContextMenu = BuildPinnedRowContextMenu(groupId, filePath, highlightHex);
        border.Child = dock;
        return border;
    }

    private ContextMenu BuildPinnedRowContextMenu(string groupId, string filePath, string? currentHex)
    {
        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = "Open" };
        openItem.Click += (_, _) => RequestOpenFile(filePath, activateTab: true);
        menu.Items.Add(openItem);

        var openFolderItem = new MenuItem
        {
            Name = "mnu_pinned_open_folder",
            Tag = "sc_menu_item",
            Header = "Open Folder",
            ToolTip = "Open the containing folder in File Explorer"
        };
        openFolderItem.Click += (_, _) => OpenContainingFolder(filePath);
        menu.Items.Add(openFolderItem);

        if (_pinnedSelection.Count > 1)
        {
            var openSelectedItem = new MenuItem { Header = $"Open Selected ({_pinnedSelection.Count})" };
            openSelectedItem.Click += (_, _) => OpenSelectedPinnedFiles();
            menu.Items.Add(openSelectedItem);
        }

        if (_appData is not null && _fileTypeDetector is not null)
        {
            var groups = _appData.GetActiveWorkspace().PinnedGroups;
            var sameNameOther = CompareTargetSelector.SelectFromOtherGroups(
                groups, groupId, filePath, CompareGroupMode.SameName, _fileTypeDetector);
            var sameTypeOther = CompareTargetSelector.SelectFromOtherGroups(
                groups, groupId, filePath, CompareGroupMode.SameType, _fileTypeDetector);

            var openSameNameItem = new MenuItem
            {
                Header = $"Open all same name ({sameNameOther.Count})",
                IsEnabled = sameNameOther.Count > 0,
                ToolTip = sameNameOther.Count > 0
                    ? $"Open {sameNameOther.Count} pinned document(s) in other groups named '{Path.GetFileName(filePath)}'"
                    : $"No pinned documents named '{Path.GetFileName(filePath)}' in other groups"
            };
            openSameNameItem.Click += (_, _) =>
            {
                OpenMultipleFilesRequested?.Invoke(this, sameNameOther);
                StatusChanged?.Invoke(this, $"Opened {sameNameOther.Count} document(s) with same name from other groups");
            };
            menu.Items.Add(openSameNameItem);

            var targetKind = _fileTypeDetector.Detect(filePath);
            var openSameTypeItem = new MenuItem
            {
                Header = $"Open all same type ({sameTypeOther.Count})",
                IsEnabled = sameTypeOther.Count > 0,
                ToolTip = sameTypeOther.Count > 0
                    ? $"Open {sameTypeOther.Count} pinned {targetKind} document(s) in other groups"
                    : $"No pinned {targetKind} documents in other groups"
            };
            openSameTypeItem.Click += (_, _) =>
            {
                OpenMultipleFilesRequested?.Invoke(this, sameTypeOther);
                StatusChanged?.Invoke(this, $"Opened {sameTypeOther.Count} {targetKind} document(s) from other groups");
            };
            menu.Items.Add(openSameTypeItem);
        }

        menu.Items.Add(new Separator());

        var moveTargets = (_pinnedSelection.IsSelected(filePath) && _pinnedSelection.Count > 1)
            ? GetOrderedSelectedPinnedPaths()
            : [filePath];

        var moveMenu = new MenuItem
        {
            Header = moveTargets.Count > 1 ? $"Move Selected ({moveTargets.Count}) to Group" : "Move to Group"
        };
        if (_appData is not null)
        {
            var otherGroups = _appData.GetActiveWorkspace().PinnedGroups
                .Where(g => !string.Equals(g.Id, groupId, StringComparison.Ordinal))
                .ToList();
            if (otherGroups.Count == 0)
            {
                moveMenu.Items.Add(new MenuItem { Header = "No other groups", IsEnabled = false });
            }
            else
            {
                foreach (var target in otherGroups)
                {
                    string targetId = target.Id;
                    string targetName = target.Name;
                    var groupItem = new MenuItem { Header = $"{targetName} ({target.FilePaths.Count})" };
                    groupItem.Click += (_, _) => MovePinnedFilesToGroup(groupId, targetId, targetName, moveTargets);
                    moveMenu.Items.Add(groupItem);
                }
            }
        }
        menu.Items.Add(moveMenu);

        menu.Items.Add(new Separator());

        var renameItem = new MenuItem { Header = "Rename File..." };
        renameItem.Click += (_, _) => RenameFilesRequested?.Invoke(this, [filePath]);
        menu.Items.Add(renameItem);

        if (_pinnedSelection.IsSelected(filePath) && _pinnedSelection.Count > 1)
        {
            var batchRenameItem = new MenuItem { Header = $"Rename Selected ({_pinnedSelection.Count})..." };
            batchRenameItem.Click += (_, _) =>
            {
                var selected = GetOrderedSelectedPinnedPaths();
                if (selected.Count > 0)
                {
                    RenameFilesRequested?.Invoke(this, selected);
                }
            };
            menu.Items.Add(batchRenameItem);
        }

        menu.Items.Add(new Separator());

        var highlightMenu = new MenuItem { Header = "Highlight Color" };
        IReadOnlyList<HighlightColorPreset> palette = _appData is not null
            ? _appData.GetEffectiveColorPalette(_appData.GetActiveWorkspace().Id, groupId)
            : PinnedFileHighlightPalette.Presets;

        foreach (var preset in palette)
        {
            var swatchIcon = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(HighlightBrushHelper.TryParseHexColor(preset.Hex) ?? Colors.Transparent)
            };
            var item = new MenuItem
            {
                Header = preset.Name,
                Icon = swatchIcon,
                IsChecked = string.Equals(currentHex, preset.Hex, StringComparison.OrdinalIgnoreCase)
            };
            string hex = preset.Hex;
            item.Click += (_, _) => ApplyPinnedFileHighlight(groupId, filePath, hex);
            highlightMenu.Items.Add(item);
        }

        highlightMenu.Items.Add(new Separator());
        var customItem = new MenuItem { Header = "Custom Color..." };
        customItem.Click += (_, _) => OpenCustomColorPickerDialog(currentHex, hex => ApplyPinnedFileHighlight(groupId, filePath, hex));
        highlightMenu.Items.Add(customItem);

        var clearItem = new MenuItem
        {
            Header = "Clear Highlight",
            IsEnabled = !string.IsNullOrWhiteSpace(currentHex)
        };
        clearItem.Click += (_, _) => ApplyPinnedFileHighlight(groupId, filePath, null);
        highlightMenu.Items.Add(clearItem);

        menu.Items.Add(highlightMenu);
        return menu;
    }

    private void OpenHighlightColorPicker(UIElement anchor, string groupId, string filePath, string? currentHex)
    {
        OpenHighlightColorPicker(
            anchor,
            currentHex,
            allowClear: !string.IsNullOrWhiteSpace(currentHex),
            onColorSelected: hex => ApplyPinnedFileHighlight(groupId, filePath, hex));
    }

    private void OpenHighlightColorPicker(
        UIElement anchor,
        string? currentHex,
        bool allowClear,
        Action<string?> onColorSelected)
    {
        CloseColorPickerPopup();

        var container = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            Tag = "sc_color_picker_popup"
        };
        container.SetResourceReference(Border.BackgroundProperty, "BgSecondaryBrush");
        container.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

        var root = new StackPanel { Orientation = Orientation.Vertical };

        var header = new TextBlock
        {
            Text = "Highlight Color",
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        header.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        root.Children.Add(header);

        var swatchRow = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 216 };
        IReadOnlyList<HighlightColorPreset> palette = _appData is not null
            ? _appData.GetEffectiveColorPalette(_appData.GetActiveWorkspace().Id, _activeGroupId)
            : PinnedFileHighlightPalette.Presets;
        foreach (var preset in palette)
        {
            Color presetColor = HighlightBrushHelper.TryParseHexColor(preset.Hex) ?? Colors.Transparent;
            bool isSelected = string.Equals(currentHex, preset.Hex, StringComparison.OrdinalIgnoreCase);
            var swatchBtn = new Button
            {
                Style = (Style)FindResource("sc_color_swatch"),
                Tag = "sc_color_swatch",
                Background = new SolidColorBrush(presetColor),
                ToolTip = $"{preset.Name} ({preset.Hex})",
                Margin = new Thickness(0, 0, 6, 6)
            };
            if (isSelected)
            {
                swatchBtn.SetResourceReference(Control.BorderBrushProperty, "TextPrimaryBrush");
            }

            string hex = preset.Hex;
            swatchBtn.Click += (_, _) =>
            {
                CloseColorPickerPopup();
                onColorSelected(hex);
            };
            swatchRow.Children.Add(swatchBtn);
        }
        root.Children.Add(swatchRow);

        var customRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        var txtCustomHex = new TextBox
        {
            Name = "txt_pinned_custom_hex",
            Width = 84,
            Text = currentHex ?? "#",
            Style = (Style)FindResource("sc_input"),
            Tag = "sc_input",
            ToolTip = "Custom hex color (e.g. #F59E0B)"
        };

        void CommitCustomHex()
        {
            string? normalized = PinnedFileHighlightPalette.NormalizeHex(txtCustomHex.Text);
            if (normalized is null)
            {
                StatusChanged?.Invoke(this, "Invalid hex color. Use #RGB or #RRGGBB.");
                return;
            }
            CloseColorPickerPopup();
            onColorSelected(normalized);
        }

        txtCustomHex.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                CommitCustomHex();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseColorPickerPopup();
            }
        };

        var btnApply = new Button
        {
            Name = "btn_pinned_color_apply",
            Content = "Apply",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(6, 0, 0, 0)
        };
        btnApply.Click += (_, _) => CommitCustomHex();

        var btnPick = new Button
        {
            Name = "btn_pinned_color_picker",
            Content = "Pick...",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(4, 0, 0, 0),
            ToolTip = "Open Color Picker dialog"
        };
        btnPick.Click += (_, _) =>
        {
            string? seed = PinnedFileHighlightPalette.NormalizeHex(txtCustomHex.Text) ?? currentHex;
            CloseColorPickerPopup();
            OpenCustomColorPickerDialog(seed, onColorSelected);
        };

        var btnClear = new Button
        {
            Name = "btn_pinned_color_clear",
            Content = "Clear",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(7, 3, 7, 3),
            Margin = new Thickness(4, 0, 0, 0),
            IsEnabled = allowClear
        };
        btnClear.Click += (_, _) =>
        {
            CloseColorPickerPopup();
            onColorSelected(null);
        };

        customRow.Children.Add(txtCustomHex);
        customRow.Children.Add(btnApply);
        customRow.Children.Add(btnPick);
        customRow.Children.Add(btnClear);
        root.Children.Add(customRow);

        container.Child = root;

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            Child = container
        };
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeColorPickerPopup, popup))
            {
                _activeColorPickerPopup = null;
            }
        };

        _activeColorPickerPopup = popup;
        popup.IsOpen = true;
    }

    private void CloseColorPickerPopup()
    {
        if (_activeColorPickerPopup is not null)
        {
            _activeColorPickerPopup.IsOpen = false;
            _activeColorPickerPopup = null;
        }
    }

    private void OpenCustomColorPickerDialog(string? initialHex, Action<string?> onColorSelected)
    {
        var dialog = new ColorPickerDialog(initialHex)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.SelectedHex))
        {
            onColorSelected(dialog.SelectedHex);
        }
    }

    private void OpenWorkspacePaletteEditor(string workspaceId)
    {
        if (_appData is null) return;
        var ws = _appData.State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
        if (ws is null) return;

        OpenPaletteEditorDialog(
            $"Workspace Palette — {ws.Name}",
            ws.ColorPalette,
            PinnedFileHighlightPalette.Presets,
            "Reset to Default",
            updated =>
            {
                _appData.SetWorkspaceColorPalette(workspaceId, updated);
                RenderGroupTabs();
                RenderPinnedFiles();
                StatusChanged?.Invoke(
                    this,
                    updated.Count == 0
                        ? $"Reset color palette for workspace '{ws.Name}' to default"
                        : $"Updated color palette for workspace '{ws.Name}' ({updated.Count} colors)");
            });
    }

    private void OpenGroupPaletteEditor(string workspaceId, string groupId, string groupName)
    {
        if (_appData is null) return;
        var ws = _appData.State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
        var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
        if (ws is null || group is null) return;

        var inherited = ws.ColorPalette.Count > 0 ? ws.ColorPalette : PinnedFileHighlightPalette.Presets;
        OpenPaletteEditorDialog(
            $"Group Palette — {groupName}",
            group.CustomColorPalette,
            inherited,
            "Inherit Workspace Palette",
            updated =>
            {
                _appData.SetPinnedGroupColorPalette(workspaceId, groupId, updated);
                RenderGroupTabs();
                RenderPinnedFiles();
                StatusChanged?.Invoke(
                    this,
                    updated.Count == 0
                        ? $"Group '{groupName}' now inherits the workspace color palette"
                        : $"Updated custom color palette for group '{groupName}' ({updated.Count} colors)");
            });
    }

    private void OpenPaletteEditorDialog(
        string title,
        IReadOnlyList<HighlightColorPreset> currentPalette,
        IReadOnlyList<HighlightColorPreset> fallbackPalette,
        string resetLabel,
        Action<List<HighlightColorPreset>> onSave)
    {
        var working = (currentPalette.Count > 0 ? currentPalette : fallbackPalette)
            .Select(p => new HighlightColorPreset(p.Name, p.Hex))
            .ToList();

        var dialog = new Window
        {
            Title = title,
            Width = 380,
            Height = 420,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = Window.GetWindow(this),
            ResizeMode = ResizeMode.NoResize
        };
        dialog.SetResourceReference(Window.BackgroundProperty, "BgPrimaryBrush");

        var root = new DockPanel { Margin = new Thickness(14) };

        var footer = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(footer, Dock.Bottom);

        var btnReset = new Button
        {
            Content = resetLabel,
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(8, 4, 8, 4)
        };
        DockPanel.SetDock(btnReset, Dock.Left);
        btnReset.Click += (_, _) =>
        {
            onSave([]);
            dialog.DialogResult = true;
        };

        var rightActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button
        {
            Content = "Cancel",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(10, 4, 10, 4),
            Margin = new Thickness(0, 0, 6, 0)
        };
        btnCancel.Click += (_, _) => dialog.DialogResult = false;
        var btnSave = new Button
        {
            Content = "Save",
            Style = (Style)FindResource("sc_btn_primary"),
            Tag = "sc_btn_primary",
            Padding = new Thickness(12, 4, 12, 4)
        };
        btnSave.Click += (_, _) =>
        {
            onSave(PinnedFileHighlightPalette.NormalizePalette(working));
            dialog.DialogResult = true;
        };
        rightActions.Children.Add(btnCancel);
        rightActions.Children.Add(btnSave);
        footer.Children.Add(btnReset);
        footer.Children.Add(rightActions);
        root.Children.Add(footer);

        var addRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(95) });
        addRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        DockPanel.SetDock(addRow, Dock.Top);

        var txtName = new TextBox
        {
            Style = (Style)FindResource("sc_input"),
            Tag = "sc_input",
            ToolTip = "Color name (optional)",
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 6, 0)
        };
        var txtHex = new TextBox
        {
            Style = (Style)FindResource("sc_input"),
            Tag = "sc_input",
            Text = "#3B82F6",
            ToolTip = "Hex color (e.g. #3B82F6)",
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 6, 0)
        };
        var btnAdd = new Button
        {
            Content = "+ Add",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(8, 4, 8, 4)
        };
        Grid.SetColumn(txtName, 0);
        Grid.SetColumn(txtHex, 1);
        Grid.SetColumn(btnAdd, 2);
        addRow.Children.Add(txtName);
        addRow.Children.Add(txtHex);
        addRow.Children.Add(btnAdd);
        root.Children.Add(addRow);

        var listPanel = new StackPanel();
        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = listPanel
        };
        root.Children.Add(scroll);

        void RenderList()
        {
            listPanel.Children.Clear();
            for (int i = 0; i < working.Count; i++)
            {
                int idx = i;
                var preset = working[i];
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };

                var btnRemove = new Button
                {
                    Content = "×",
                    Style = (Style)FindResource("sc_btn"),
                    Tag = "sc_btn",
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(6, 0, 0, 0)
                };
                DockPanel.SetDock(btnRemove, Dock.Right);
                btnRemove.Click += (_, _) =>
                {
                    working.RemoveAt(idx);
                    RenderList();
                };

                var swatch = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(4),
                    Background = new SolidColorBrush(HighlightBrushHelper.TryParseHexColor(preset.Hex) ?? Colors.Transparent),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                swatch.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");
                DockPanel.SetDock(swatch, Dock.Left);

                var label = new TextBlock
                {
                    Text = $"{preset.Name} ({preset.Hex})",
                    VerticalAlignment = VerticalAlignment.Center,
                    FontSize = 12
                };
                label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");

                row.Children.Add(btnRemove);
                row.Children.Add(swatch);
                row.Children.Add(label);
                listPanel.Children.Add(row);
            }
        }

        btnAdd.Click += (_, _) =>
        {
            string? hex = PinnedFileHighlightPalette.NormalizeHex(txtHex.Text);
            if (hex is null) return;
            string name = string.IsNullOrWhiteSpace(txtName.Text) ? hex : txtName.Text.Trim();
            working.RemoveAll(p => string.Equals(p.Hex, hex, StringComparison.OrdinalIgnoreCase));
            working.Add(new HighlightColorPreset(name, hex));
            txtName.Clear();
            RenderList();
        };

        RenderList();
        dialog.Content = root;
        dialog.ShowDialog();
    }

    private void ApplyPinnedFileHighlight(string groupId, string filePath, string? colorHex)
    {
        if (_appData is null) return;
        _appData.SetPinnedFileHighlightColor(groupId, filePath, colorHex);
        Refresh();
        PinnedFilesChanged?.Invoke(this, EventArgs.Empty);

        string fileName = Path.GetFileName(filePath);
        if (string.IsNullOrWhiteSpace(colorHex))
        {
            StatusChanged?.Invoke(this, $"Cleared highlight for '{fileName}'");
        }
        else
        {
            string label = PinnedFileHighlightPalette.GetDisplayName(colorHex);
            StatusChanged?.Invoke(this, $"Highlighted '{fileName}' ({label})");
        }
    }

    private void ApplyPinnedFilesHighlight(string groupId, IReadOnlyList<string> filePaths, string? colorHex)
    {
        if (_appData is null || filePaths.Count == 0) return;
        foreach (string path in filePaths)
        {
            _appData.SetPinnedFileHighlightColor(groupId, path, colorHex);
        }
        Refresh();
        PinnedFilesChanged?.Invoke(this, EventArgs.Empty);

        if (string.IsNullOrWhiteSpace(colorHex))
        {
            StatusChanged?.Invoke(this, $"Cleared highlight for {filePaths.Count} pinned file(s)");
        }
        else
        {
            string label = PinnedFileHighlightPalette.GetDisplayName(colorHex);
            StatusChanged?.Invoke(this, $"Highlighted {filePaths.Count} pinned file(s) ({label})");
        }
    }

    private void SyncMultiSelectToolbarState()
    {
        int selectedCount = _pinnedSelection.Count;
        int visibleCount = _visiblePinnedPaths.Count;
        bool hasSelection = selectedCount > 0;

        lbl_dc_selected_count.Text = $"{selectedCount} selected";
        btn_dc_open_selected.IsEnabled = hasSelection;
        btn_dc_compare_selected.IsEnabled = selectedCount == 2;
        btn_dc_color_selected.IsEnabled = hasSelection;
        btn_dc_rename_selected.IsEnabled = hasSelection;
        btn_dc_rename_selected.Content = selectedCount > 1 ? $"Rename ({selectedCount})" : "Rename";
        int groupCount = _appData?.GetActiveWorkspace().PinnedGroups.Count ?? 0;
        btn_dc_move_selected.IsEnabled = hasSelection && groupCount > 1;
        btn_dc_unpin_selected.IsEnabled = hasSelection;
        btn_dc_clear_selection.IsEnabled = hasSelection;

        if (visibleCount == 0 || selectedCount == 0)
        {
            chk_dc_select_all_pinned.IsChecked = false;
        }
        else if (_visiblePinnedPaths.All(p => _pinnedSelection.IsSelected(p)))
        {
            chk_dc_select_all_pinned.IsChecked = true;
        }
        else
        {
            chk_dc_select_all_pinned.IsChecked = null;
        }
    }

    private List<string> GetOrderedSelectedPinnedPaths()
    {
        if (_appData is null || _activeGroupId is null) return [];
        var group = _appData.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == _activeGroupId);
        if (group is null) return [];
        return _pinnedSelection.GetOrderedSelection(group.FilePaths);
    }

    private void OnSelectAllPinnedClick(object sender, RoutedEventArgs e)
    {
        bool selectAll = chk_dc_select_all_pinned.IsChecked == true;
        if (selectAll)
        {
            _pinnedSelection.SelectAll(_visiblePinnedPaths);
        }
        else
        {
            _pinnedSelection.DeselectAll(_visiblePinnedPaths);
        }
        RefreshPinnedCardVisuals();
    }

    private void OnOpenSelectedPinnedClick(object sender, RoutedEventArgs e)
        => OpenSelectedPinnedFiles();

    private static bool IsShiftHeld() => Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);

    private void RequestOpenFile(string filePath, bool? activateTab = null)
    {
        bool shouldActivate = activateTab ?? !IsShiftHeld();
        OpenFileRequested?.Invoke(this, new OpenFileRequestEventArgs(filePath, shouldActivate));
    }

    private void OpenContainingFolder(string filePath)
    {
        var result = FileLocationService.OpenContainingFolder(filePath);
        if (result.Success)
        {
            StatusChanged?.Invoke(this, $"Opened folder: {result.TargetPath}");
        }
        else
        {
            StatusChanged?.Invoke(this, result.ErrorMessage ?? "Could not open containing folder.");
        }
    }

    private void OpenSelectedPinnedFiles()
    {
        var selected = GetOrderedSelectedPinnedPaths();
        if (selected.Count == 0) return;
        OpenMultipleFilesRequested?.Invoke(this, selected);
        StatusChanged?.Invoke(this, $"Opened {selected.Count} selected file(s)");
    }

    private void OnMoveSelectedPinnedClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _activeGroupId is null) return;
        var selected = GetOrderedSelectedPinnedPaths();
        if (selected.Count == 0) return;

        var otherGroups = _appData.GetActiveWorkspace().PinnedGroups
            .Where(g => !string.Equals(g.Id, _activeGroupId, StringComparison.Ordinal))
            .ToList();
        if (otherGroups.Count == 0) return;

        string sourceGroupId = _activeGroupId;
        var menu = new ContextMenu
        {
            PlacementTarget = btn_dc_move_selected,
            Placement = PlacementMode.Bottom
        };

        foreach (var target in otherGroups)
        {
            string targetId = target.Id;
            string targetName = target.Name;
            var item = new MenuItem { Header = $"{targetName} ({target.FilePaths.Count})" };
            item.Click += (_, _) => MovePinnedFilesToGroup(sourceGroupId, targetId, targetName, selected);
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    private void MovePinnedFilesToGroup(string sourceGroupId, string targetGroupId, string targetGroupName, IReadOnlyList<string> filePaths)
    {
        if (_appData is null || filePaths.Count == 0) return;

        int moved = _appData.MovePinnedFilesToGroup(sourceGroupId, targetGroupId, filePaths);
        if (moved <= 0) return;

        foreach (string path in filePaths)
        {
            _pinnedSelection.Remove(path);
        }

        Refresh();
        PinnedFilesChanged?.Invoke(this, EventArgs.Empty);
        StatusChanged?.Invoke(this, $"Moved {moved} file(s) to {targetGroupName}");
    }

    private void OnCompareSelectedPinnedClick(object sender, RoutedEventArgs e)
    {
        var selected = GetOrderedSelectedPinnedPaths();
        if (selected.Count != 2) return;
        CompareFilesRequested?.Invoke(this, (selected[0], selected[1]));
    }

    private void OnSetColorSelectedPinnedClick(object sender, RoutedEventArgs e)
    {
        if (_activeGroupId is null) return;
        var selected = GetOrderedSelectedPinnedPaths();
        if (selected.Count == 0) return;

        string groupId = _activeGroupId;
        OpenHighlightColorPicker(
            btn_dc_color_selected,
            currentHex: null,
            allowClear: true,
            onColorSelected: colorHex => ApplyPinnedFilesHighlight(groupId, selected, colorHex));
    }

    public bool TryRequestRenameSelected()
    {
        var selected = GetOrderedSelectedPinnedPaths();
        if (selected.Count == 0) return false;
        RenameFilesRequested?.Invoke(this, selected);
        return true;
    }

    private void OnRenameSelectedPinnedClick(object sender, RoutedEventArgs e)
    {
        TryRequestRenameSelected();
    }

    private void OnUnpinSelectedPinnedClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _activeGroupId is null) return;
        var selected = GetOrderedSelectedPinnedPaths();
        if (selected.Count == 0) return;

        foreach (string path in selected)
        {
            _appData.UnpinFileFromGroup(_activeGroupId, path);
            _pinnedSelection.Remove(path);
        }

        Refresh();
        PinnedFilesChanged?.Invoke(this, EventArgs.Empty);
        StatusChanged?.Invoke(this, $"Unpinned {selected.Count} selected file(s)");
    }

    private void OnClearPinnedSelectionClick(object sender, RoutedEventArgs e)
    {
        if (_pinnedSelection.Count == 0) return;
        _pinnedSelection.Clear();
        RefreshPinnedCardVisuals();
    }

    private void OnPinnedFilesHostMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_visiblePinnedPaths.Count == 0 || IsDescendantOfButton(e.OriginalSource as DependencyObject))
        {
            return;
        }

        string? cardPath = FindCardPathFromSource(e.OriginalSource as DependencyObject);
        if (e.ClickCount >= 2 && cardPath is not null)
        {
            bool activateTab = !IsShiftHeld();
            _pinnedSelection.SelectClick(_visiblePinnedPaths, cardPath, isShiftHeld: false, isCtrlHeld: false);
            RefreshPinnedCardVisuals();
            RequestOpenFile(cardPath, activateTab);
            e.Handled = true;
            return;
        }

        _isPointerTracking = true;
        _isMarqueeDragging = false;
        _pointerDownPoint = e.GetPosition(grd_pinned_files_host);
        _pointerDownCardPath = cardPath;
        _marqueeBaselineSelection = _pinnedSelection.SnapshotSelection();
        grd_pinned_files_host.CaptureMouse();
        e.Handled = true;
    }

    private void OnPinnedFilesHostMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPointerTracking) return;

        Point current = e.GetPosition(grd_pinned_files_host);
        if (!_isMarqueeDragging)
        {
            if (Math.Abs(current.X - _pointerDownPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(current.Y - _pointerDownPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _isMarqueeDragging = true;
            rect_pinned_marquee.Visibility = Visibility.Visible;
        }

        double clampedX = Math.Clamp(current.X, 0, Math.Max(0, grd_pinned_files_host.ActualWidth));
        double clampedY = Math.Clamp(current.Y, 0, Math.Max(0, grd_pinned_files_host.ActualHeight));

        double left = Math.Min(_pointerDownPoint.X, clampedX);
        double top = Math.Min(_pointerDownPoint.Y, clampedY);
        double width = Math.Abs(clampedX - _pointerDownPoint.X);
        double height = Math.Abs(clampedY - _pointerDownPoint.Y);

        Canvas.SetLeft(rect_pinned_marquee, left);
        Canvas.SetTop(rect_pinned_marquee, top);
        rect_pinned_marquee.Width = width;
        rect_pinned_marquee.Height = height;

        var marqueeRect = new Rect(left, top, width, height);
        var hitPaths = new List<string>();
        foreach (var entry in _pinnedCardEntries)
        {
            Rect cardRect = entry.Card
                .TransformToAncestor(grd_pinned_files_host)
                .TransformBounds(new Rect(0, 0, entry.Card.ActualWidth, entry.Card.ActualHeight));
            if (marqueeRect.IntersectsWith(cardRect))
            {
                hitPaths.Add(entry.FilePath);
            }
        }

        bool isShift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        bool isCtrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        _pinnedSelection.ApplyMarqueeSelection(hitPaths, _marqueeBaselineSelection, isCtrl, isShift);
        RefreshPinnedCardVisuals();
    }

    private void OnPinnedFilesHostMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPointerTracking) return;

        bool wasDragging = _isMarqueeDragging;
        string? clickedCardPath = _pointerDownCardPath;
        EndPointerTracking();

        if (!wasDragging)
        {
            bool isShift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
            bool isCtrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;

            if (clickedCardPath is not null)
            {
                _pinnedSelection.SelectClick(_visiblePinnedPaths, clickedCardPath, isShift, isCtrl);
            }
            else if (!isShift && !isCtrl)
            {
                _pinnedSelection.Clear();
            }

            RefreshPinnedCardVisuals();
        }

        e.Handled = true;
    }

    private void OnPinnedFilesHostLostMouseCapture(object sender, MouseEventArgs e)
        => EndPointerTracking();

    private void EndPointerTracking()
    {
        _isPointerTracking = false;
        _isMarqueeDragging = false;
        _pointerDownCardPath = null;
        _marqueeBaselineSelection = null;
        rect_pinned_marquee.Visibility = Visibility.Collapsed;
        if (grd_pinned_files_host.IsMouseCaptured)
        {
            grd_pinned_files_host.ReleaseMouseCapture();
        }
    }

    private void RefreshPinnedCardVisuals()
    {
        foreach (var entry in _pinnedCardEntries)
        {
            ApplyPinnedCardVisualState(entry.Card, entry.HighlightColor, _pinnedSelection.IsSelected(entry.FilePath));
        }

        SyncMultiSelectToolbarState();
    }

    private static void ApplyPinnedCardVisualState(Border card, Color? highlightColor, bool isSelected)
    {
        HighlightBrushHelper.ApplyRowHighlightBorder(card, highlightColor, isActive: isSelected);
        if (isSelected && !highlightColor.HasValue)
        {
            card.BorderThickness = new Thickness(1.5);
        }
    }

    private string? FindCardPathFromSource(DependencyObject? source)
    {
        DependencyObject? current = source;
        while (current is not null && current != grd_pinned_files_host)
        {
            if (current is Border border)
            {
                foreach (var entry in _pinnedCardEntries)
                {
                    if (ReferenceEquals(entry.Card, border))
                    {
                        return entry.FilePath;
                    }
                }
            }

            current = current is System.Windows.Media.Media3D.Visual3D or Visual
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private static bool IsDescendantOfButton(DependencyObject? source)
    {
        DependencyObject? current = source;
        while (current is not null)
        {
            if (current is ButtonBase)
            {
                return true;
            }

            current = current is System.Windows.Media.Media3D.Visual3D or Visual
                ? VisualTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }

    private void OnFilterTextChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void OnClearRecentClick(object sender, RoutedEventArgs e)
    {
        _appData?.ClearRecentDocuments();
        Refresh();
        StatusChanged?.Invoke(this, "Cleared recent documents");
    }

    private void OnAddGroupClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null) return;
        var workspace = _appData.GetActiveWorkspace();
        string name = txt_new_group_name.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"Group {workspace.PinnedGroups.Count + 1}";
        }

        var created = _appData.CreatePinnedGroup(workspace.Id, name);
        txt_new_group_name.Clear();
        _activeGroupId = created.Id;
        Refresh();
        StatusChanged?.Invoke(this, $"Created pinned group '{created.Name}'");
    }

    private void OnRenameGroupClick(object sender, RoutedEventArgs e)
    {
        BeginRenameGroup(_activeGroupId);
    }

    private void OnShareGroupClick(object sender, RoutedEventArgs e)
    {
        ShowShareGroupPopup(btn_dc_share_group, _activeGroupId);
    }

    private void ShowShareGroupPopup(FrameworkElement anchor, string? groupId)
    {
        CloseColorPickerPopup();
        CloseShareGroupPopup();
        if (_appData is null || string.IsNullOrEmpty(groupId)) return;

        var activeWorkspace = _appData.GetActiveWorkspace();
        var group = activeWorkspace.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
        if (group is null) return;

        var otherWorkspaces = _appData.State.Workspaces
            .Where(w => !string.Equals(w.Id, activeWorkspace.Id, StringComparison.Ordinal))
            .ToList();

        var container = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(10),
            MinWidth = 240
        };
        container.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
        container.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

        var root = new StackPanel();
        var title = new TextBlock
        {
            Text = $"Share '{group.Name}' to:",
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 6)
        };
        title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        root.Children.Add(title);

        var checkBoxes = new List<(CheckBox Box, string WorkspaceId)>();
        var btnShare = new Button
        {
            Name = "btn_share_group_confirm",
            Content = "Share",
            Style = (Style)FindResource("sc_btn_primary"),
            Tag = "sc_btn_primary",
            Padding = new Thickness(10, 4, 10, 4)
        };

        bool isSyncingCheckBoxes = false;
        var cbPublic = new CheckBox
        {
            Name = "chk_share_all_public",
            Content = "Share All (Public)",
            Tag = "sc_checkbox",
            IsChecked = group.IsPublic,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        };
        cbPublic.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");

        void SyncShareButtonState()
        {
            btnShare.IsEnabled = cbPublic.IsChecked == true || checkBoxes.Any(c => c.Box.IsChecked == true);
        }

        cbPublic.Checked += (_, _) =>
        {
            if (isSyncingCheckBoxes) return;
            isSyncingCheckBoxes = true;
            try
            {
                foreach (var (box, _) in checkBoxes)
                {
                    box.IsChecked = true;
                }
            }
            finally
            {
                isSyncingCheckBoxes = false;
            }
            SyncShareButtonState();
        };
        cbPublic.Unchecked += (_, _) => SyncShareButtonState();

        root.Children.Add(CreateShareOptionRow(cbPublic, group.IsPublic, "Public (shared to all workspaces)"));

        if (otherWorkspaces.Count > 0)
        {
            var divider = new Border
            {
                Height = 1,
                Margin = new Thickness(0, 4, 0, 4)
            };
            divider.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
            root.Children.Add(divider);
        }

        foreach (var targetWs in otherWorkspaces)
        {
            bool isAlreadyShared = IsGroupSharedToWorkspace(group.Id, targetWs);
            var cb = new CheckBox
            {
                Content = targetWs.Name,
                Tag = "sc_checkbox",
                IsChecked = group.IsPublic || isAlreadyShared || otherWorkspaces.Count == 1,
                VerticalAlignment = VerticalAlignment.Center
            };
            cb.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
            cb.Checked += (_, _) => SyncShareButtonState();
            cb.Unchecked += (_, _) =>
            {
                if (!isSyncingCheckBoxes && cbPublic.IsChecked == true)
                {
                    isSyncingCheckBoxes = true;
                    try
                    {
                        cbPublic.IsChecked = false;
                    }
                    finally
                    {
                        isSyncingCheckBoxes = false;
                    }
                }
                SyncShareButtonState();
            };
            checkBoxes.Add((cb, targetWs.Id));
            root.Children.Add(CreateShareOptionRow(cb, isAlreadyShared, "Already shared to this workspace"));
        }

        SyncShareButtonState();

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 8, 0, 0)
        };

        var btnCancel = new Button
        {
            Name = "btn_share_group_cancel",
            Content = "Cancel",
            Style = (Style)FindResource("sc_btn"),
            Tag = "sc_btn",
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 6, 0)
        };
        btnCancel.Click += (_, _) => CloseShareGroupPopup();

        btnShare.Click += (_, _) =>
        {
            bool shareAllPublic = cbPublic.IsChecked == true;
            var selectedIds = checkBoxes
                .Where(c => c.Box.IsChecked == true)
                .Select(c => c.WorkspaceId)
                .ToList();
            CloseShareGroupPopup();
            if (shareAllPublic)
            {
                ShareGroupToAllWorkspaces(group.Id);
            }
            else
            {
                ShareGroupToWorkspaces(group.Id, selectedIds);
            }
        };

        actions.Children.Add(btnCancel);
        actions.Children.Add(btnShare);
        root.Children.Add(actions);

        container.Child = root;

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 4,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade,
            Child = container
        };
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_activeShareGroupPopup, popup))
            {
                _activeShareGroupPopup = null;
            }
        };

        _activeShareGroupPopup = popup;
        popup.IsOpen = true;
    }

    private void CloseShareGroupPopup()
    {
        if (_activeShareGroupPopup is not null)
        {
            _activeShareGroupPopup.IsOpen = false;
            _activeShareGroupPopup = null;
        }
    }

    private static bool IsGroupSharedToWorkspace(string sourceGroupId, Workspace targetWorkspace)
        => targetWorkspace.PinnedGroups.Any(g =>
               string.Equals(g.Id, sourceGroupId, StringComparison.Ordinal) ||
               string.Equals(g.SharedFromGroupId, sourceGroupId, StringComparison.Ordinal)) ||
           targetWorkspace.SharedGroupIds.Any(id =>
               string.Equals(id, sourceGroupId, StringComparison.Ordinal));

    private static Grid CreateShareOptionRow(CheckBox checkBox, bool showCheckMark, string checkMarkToolTip)
    {
        var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(checkBox, 0);
        row.Children.Add(checkBox);

        if (showCheckMark)
        {
            var checkMark = new TextBlock
            {
                Text = "✓",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = checkMarkToolTip
            };
            checkMark.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
            Grid.SetColumn(checkMark, 1);
            row.Children.Add(checkMark);
        }

        return row;
    }

    private void ShareGroupToAllWorkspaces(string groupId)
    {
        if (_appData is null) return;

        var activeWorkspace = _appData.GetActiveWorkspace();
        var sourceGroup = activeWorkspace.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
        if (sourceGroup is null) return;

        int sharedCount = _appData.SharePinnedGroupToAll(activeWorkspace.Id, groupId);
        RenderGroupTabs();
        StatusChanged?.Invoke(
            this,
            sharedCount > 0
                ? $"Shared group '{sourceGroup.Name}' to all workspaces (Public)"
                : $"Marked group '{sourceGroup.Name}' as Public");
    }

    private void ShareGroupToWorkspaces(string groupId, IReadOnlyList<string> targetWorkspaceIds)
    {
        if (_appData is null || targetWorkspaceIds.Count == 0) return;

        var activeWorkspace = _appData.GetActiveWorkspace();
        var sourceGroup = activeWorkspace.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
        if (sourceGroup is null) return;

        int sharedCount = 0;
        string? lastTargetName = null;
        foreach (string targetId in targetWorkspaceIds)
        {
            var shared = _appData.SharePinnedGroup(activeWorkspace.Id, groupId, targetId);
            if (shared is not null)
            {
                sharedCount++;
                lastTargetName = _appData.State.Workspaces
                    .FirstOrDefault(w => string.Equals(w.Id, targetId, StringComparison.Ordinal))?.Name;
            }
        }

        if (sharedCount > 0)
        {
            RenderGroupTabs();
        }

        if (sharedCount == 1 && !string.IsNullOrWhiteSpace(lastTargetName))
        {
            StatusChanged?.Invoke(this, $"Shared group '{sourceGroup.Name}' to '{lastTargetName}'");
        }
        else if (sharedCount > 1)
        {
            StatusChanged?.Invoke(this, $"Shared group '{sourceGroup.Name}' to {sharedCount} workspaces");
        }
    }

    private void BeginRenameGroup(string? groupId)
    {
        if (_appData is null || string.IsNullOrEmpty(groupId)) return;
        var workspace = _appData.GetActiveWorkspace();
        if (!workspace.PinnedGroups.Any(g => string.Equals(g.Id, groupId, StringComparison.Ordinal))) return;

        _activeGroupId = groupId;
        _renamingGroupId = groupId;
        RenderGroupTabs();
        RenderPinnedFiles();
    }

    private void CommitRenameGroup(string groupId, string originalName, string candidateName)
    {
        if (_isHandlingRenameCommit) return;
        _isHandlingRenameCommit = true;
        try
        {
            _renamingGroupId = null;
            string trimmed = candidateName.Trim();
            if (_appData is not null &&
                !string.IsNullOrWhiteSpace(trimmed) &&
                !string.Equals(trimmed, originalName, StringComparison.Ordinal))
            {
                _appData.RenamePinnedGroup(groupId, trimmed);
                StatusChanged?.Invoke(this, $"Renamed pinned group to '{trimmed}'");
            }
            RenderGroupTabs();
        }
        finally
        {
            _isHandlingRenameCommit = false;
        }
    }

    private void CancelRenameGroup()
    {
        if (_isHandlingRenameCommit) return;
        _isHandlingRenameCommit = true;
        try
        {
            _renamingGroupId = null;
            RenderGroupTabs();
        }
        finally
        {
            _isHandlingRenameCommit = false;
        }
    }

    private void OnDeleteGroupClick(object sender, RoutedEventArgs e)
    {
        if (_activeGroupId is null) return;
        DeleteGroupById(_activeGroupId);
    }

    private void DeleteGroupById(string groupId)
    {
        if (_appData is null) return;
        var workspace = _appData.GetActiveWorkspace();
        if (workspace.PinnedGroups.Count <= 1) return;
        _renamingGroupId = null;
        _appData.DeletePinnedGroup(workspace.Id, groupId);
        if (string.Equals(_activeGroupId, groupId, StringComparison.Ordinal))
        {
            _activeGroupId = _appData.GetActiveWorkspace().PinnedGroups.FirstOrDefault()?.Id;
        }
        Refresh();
        StatusChanged?.Invoke(this, "Deleted pinned group");
    }

    private void OnPinnedSortSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingSortCombo || _appData is null || _activeGroupId is null) return;
        if (cmb_dc_pinned_sort.SelectedItem is not SortOptionItem option) return;

        _appData.SetPinnedGroupSortMode(_activeGroupId, option.Mode);
        RenderPinnedFiles();
        StatusChanged?.Invoke(this, $"Sorted pinned group by {option.Label}");
    }

    private void OnOpenGroupAsTabsClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _activeGroupId is null) return;
        var group = _appData.GetActiveWorkspace().PinnedGroups.FirstOrDefault(g => g.Id == _activeGroupId);
        if (group is null || group.FilePaths.Count == 0) return;

        var sorted = PinnedDocumentSorter.Sort(group.FilePaths, group.SortMode, _fileTypeDetector);
        OpenMultipleFilesRequested?.Invoke(this, sorted.ToList());
    }

    private void OnPinFileBrowseClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _activeGroupId is null) return;
        var dialog = new OpenFileDialog
        {
            Title = "Pin File to Group",
            Multiselect = true
        };
        if (dialog.ShowDialog() == true)
        {
            foreach (string file in dialog.FileNames)
            {
                _appData.PinFileToGroup(_activeGroupId, file);
            }
            Refresh();
            StatusChanged?.Invoke(this, $"Pinned {dialog.FileNames.Length} file(s)");
        }
    }
}
