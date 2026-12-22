using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class DocumentCenterControl : UserControl
{
    private IAppDataStore? _appData;
    private IFileTypeDetector? _fileTypeDetector;
    private string? _activeGroupId;

    public event EventHandler<string>? OpenFileRequested;
    public event EventHandler<IReadOnlyList<string>>? OpenMultipleFilesRequested;
    public event EventHandler? BrowseOpenFileRequested;
    public event EventHandler<string>? StatusChanged;

    public string? ActiveGroupId => _activeGroupId;

    public DocumentCenterControl()
    {
        InitializeComponent();
    }

    public void Initialize(IAppDataStore appData, IFileTypeDetector fileTypeDetector)
    {
        _appData = appData;
        _fileTypeDetector = fileTypeDetector;
        _activeGroupId ??= _appData.State.PinnedGroups.FirstOrDefault()?.Id;
        Refresh();
    }

    public void Refresh()
    {
        if (_appData is null) return;

        var groups = _appData.State.PinnedGroups;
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
            sp_recent_list.Children.Add(new TextBlock
            {
                Text = "No recent documents yet. Click 'Open File...' or drag & drop a file.",
                Foreground = (Brush)FindResource("TextMutedBrush"),
                FontSize = 12,
                Margin = new Thickness(4, 12, 4, 4),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var entry in recents)
        {
            sp_recent_list.Children.Add(BuildRecentRow(entry));
        }
    }

    private UIElement BuildRecentRow(RecentDocumentEntry entry)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 6),
            BorderThickness = new Thickness(1)
        };
        border.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

        var dock = new DockPanel { LastChildFill = true };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Right);

        var btnOpen = new Button { Content = "Open", Style = (Style)FindResource("sc_btn_primary"), Padding = new Thickness(8, 3, 8, 3) };
        btnOpen.Click += (_, _) => OpenFileRequested?.Invoke(this, entry.FilePath);

        var btnPin = new Button { Content = "Pin", Style = (Style)FindResource("sc_btn"), Padding = new Thickness(8, 3, 8, 3), ToolTip = "Pin to active group" };
        btnPin.Click += (_, _) =>
        {
            if (_appData is null || _activeGroupId is null) return;
            _appData.PinFileToGroup(_activeGroupId, entry.FilePath);
            Refresh();
            StatusChanged?.Invoke(this, $"Pinned {Path.GetFileName(entry.FilePath)}");
        };

        var btnRemove = new Button { Content = "×", Style = (Style)FindResource("sc_btn"), Padding = new Thickness(7, 3, 7, 3), ToolTip = "Remove from recent" };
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

        border.Child = dock;
        return border;
    }

    private void RenderGroupTabs()
    {
        sp_group_tabs.Children.Clear();
        if (_appData is null) return;

        foreach (var group in _appData.State.PinnedGroups)
        {
            bool isActive = group.Id == _activeGroupId;
            var btn = new Button
            {
                Content = $"{group.Name} ({group.FilePaths.Count})",
                Style = (Style)FindResource(isActive ? "sc_btn_primary" : "sc_btn"),
                Margin = new Thickness(0, 0, 6, 0),
                Padding = new Thickness(10, 5, 10, 5)
            };
            string id = group.Id;
            btn.Click += (_, _) =>
            {
                _activeGroupId = id;
                RenderGroupTabs();
                RenderPinnedFiles();
            };
            sp_group_tabs.Children.Add(btn);
        }

        btn_dc_delete_group.IsEnabled = _appData.State.PinnedGroups.Count > 1;
    }

    private void RenderPinnedFiles()
    {
        sp_pinned_files.Children.Clear();
        if (_appData is null || _activeGroupId is null) return;

        var group = _appData.State.PinnedGroups.FirstOrDefault(g => g.Id == _activeGroupId);
        if (group is null) return;

        string filter = txt_dc_filter.Text.Trim();
        var files = group.FilePaths
            .Where(p => string.IsNullOrEmpty(filter) ||
                        Path.GetFileName(p).Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                        p.Contains(filter, StringComparison.OrdinalIgnoreCase))
            .ToList();

        btn_dc_open_group_tabs.IsEnabled = group.FilePaths.Count > 0;

        if (files.Count == 0)
        {
            sp_pinned_files.Children.Add(new TextBlock
            {
                Text = "No pinned files in this group. Click 'Pin' on a recent file or '+ Pin File to Group'.",
                Foreground = (Brush)FindResource("TextMutedBrush"),
                FontSize = 12,
                Margin = new Thickness(4, 12, 4, 4),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (string path in files)
        {
            sp_pinned_files.Children.Add(BuildPinnedRow(group.Id, path));
        }
    }

    private UIElement BuildPinnedRow(string groupId, string filePath)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8, 10, 8),
            Margin = new Thickness(0, 0, 0, 6),
            BorderThickness = new Thickness(1)
        };
        border.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
        border.SetResourceReference(Border.BorderBrushProperty, "BorderSubtleBrush");

        var dock = new DockPanel { LastChildFill = true };

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(actions, Dock.Right);

        var btnOpen = new Button { Content = "Open", Style = (Style)FindResource("sc_btn_primary"), Padding = new Thickness(8, 3, 8, 3) };
        btnOpen.Click += (_, _) => OpenFileRequested?.Invoke(this, filePath);

        var btnUnpin = new Button { Content = "Unpin", Style = (Style)FindResource("sc_btn"), Padding = new Thickness(8, 3, 8, 3) };
        btnUnpin.Click += (_, _) =>
        {
            _appData?.UnpinFileFromGroup(groupId, filePath);
            Refresh();
        };

        actions.Children.Add(btnOpen);
        actions.Children.Add(btnUnpin);
        dock.Children.Add(actions);

        var kind = _fileTypeDetector?.Detect(filePath) ?? FileKind.Text;
        var badge = new Border
        {
            Style = (Style)FindResource("sc_badge"),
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

        border.Child = dock;
        return border;
    }

    private void OnFilterTextChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void OnOpenFileClick(object sender, RoutedEventArgs e) => BrowseOpenFileRequested?.Invoke(this, EventArgs.Empty);

    private void OnClearRecentClick(object sender, RoutedEventArgs e)
    {
        _appData?.ClearRecentDocuments();
        Refresh();
        StatusChanged?.Invoke(this, "Cleared recent documents");
    }

    private void OnAddGroupClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null) return;
        string name = txt_new_group_name.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"Group {_appData.State.PinnedGroups.Count + 1}";
        }

        var created = _appData.CreatePinnedGroup(name);
        txt_new_group_name.Clear();
        _activeGroupId = created.Id;
        Refresh();
        StatusChanged?.Invoke(this, $"Created pinned group '{created.Name}'");
    }

    private void OnDeleteGroupClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _activeGroupId is null || _appData.State.PinnedGroups.Count <= 1) return;
        _appData.DeletePinnedGroup(_activeGroupId);
        _activeGroupId = _appData.State.PinnedGroups.FirstOrDefault()?.Id;
        Refresh();
        StatusChanged?.Invoke(this, "Deleted pinned group");
    }

    private void OnOpenGroupAsTabsClick(object sender, RoutedEventArgs e)
    {
        if (_appData is null || _activeGroupId is null) return;
        var group = _appData.State.PinnedGroups.FirstOrDefault(g => g.Id == _activeGroupId);
        if (group is null || group.FilePaths.Count == 0) return;

        OpenMultipleFilesRequested?.Invoke(this, group.FilePaths.ToList());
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
