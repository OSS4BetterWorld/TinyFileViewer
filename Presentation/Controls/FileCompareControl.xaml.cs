using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Services;

namespace TinyFileViewer.Presentation.Controls;

public partial class FileCompareControl : UserControl, IDocumentViewerControl
{
    public sealed record FileChoiceItem(string FilePath, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    private sealed record SideBySideRowVm(
        string LeftLineText,
        string LeftText,
        Brush LeftBg,
        Brush LeftFg,
        string RightLineText,
        string RightText,
        Brush RightBg,
        Brush RightFg,
        int HunkIndex,
        DiffRow SourceRow);

    private sealed record UnifiedRowVm(
        string LeftLineText,
        string RightLineText,
        string Prefix,
        string LineText,
        Brush RowBg,
        Brush RowFg,
        int HunkIndex,
        DiffRow SourceRow);

    private IFileCompareService? _compareService;
    private IFileTypeDetector? _fileTypeDetector;
    private WpfClipboardService? _clipboardService;

    private string? _leftPath;
    private string? _rightPath;
    private TextDiffResult? _lastTextDiff;
    private DiffRow? _selectedLineCompareRow;
    private bool _isUnifiedView;
    private bool _isUpdatingSelectors;
    private int _currentHunkCursor = -1;
    private readonly List<string> _availableFilePaths = [];

    public static readonly DependencyProperty DiffTextWrappingProperty = DependencyProperty.Register(
        nameof(DiffTextWrapping),
        typeof(TextWrapping),
        typeof(FileCompareControl),
        new PropertyMetadata(TextWrapping.NoWrap));

    public static readonly DependencyProperty DiffTextTrimmingProperty = DependencyProperty.Register(
        nameof(DiffTextTrimming),
        typeof(TextTrimming),
        typeof(FileCompareControl),
        new PropertyMetadata(TextTrimming.CharacterEllipsis));

    public TextWrapping DiffTextWrapping
    {
        get => (TextWrapping)GetValue(DiffTextWrappingProperty);
        set => SetValue(DiffTextWrappingProperty, value);
    }

    public TextTrimming DiffTextTrimming
    {
        get => (TextTrimming)GetValue(DiffTextTrimmingProperty);
        set => SetValue(DiffTextTrimmingProperty, value);
    }

    public bool ClickToCopyEnabled { get; set; }
    public event EventHandler<string>? StatusChanged;

    public string? LeftPath => _leftPath;
    public string? RightPath => _rightPath;

    public FileCompareControl()
    {
        InitializeComponent();
    }

    public void Initialize(
        IFileCompareService compareService,
        IFileTypeDetector fileTypeDetector,
        WpfClipboardService clipboardService,
        IEnumerable<string> availablePaths,
        string? initialLeftPath = null,
        string? initialRightPath = null)
    {
        _compareService = compareService;
        _fileTypeDetector = fileTypeDetector;
        _clipboardService = clipboardService;

        UpdateAvailableFiles(availablePaths);
        _leftPath = initialLeftPath;
        _rightPath = initialRightPath;

        SyncSelectors();

        if (!string.IsNullOrWhiteSpace(_leftPath) && !string.IsNullOrWhiteSpace(_rightPath))
        {
            _ = RunComparisonAsync();
        }
    }

    public void UpdateAvailableFiles(IEnumerable<string> paths)
    {
        _availableFilePaths.Clear();
        foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(path))
            {
                _availableFilePaths.Add(path);
            }
        }
        SyncSelectors();
    }

    public async Task SetFilesAsync(string? leftPath, string? rightPath)
    {
        _leftPath = leftPath;
        _rightPath = rightPath;
        SyncSelectors();
        await RunComparisonAsync();
    }

    public void RefreshTheme()
    {
        if (_lastTextDiff is not null)
        {
            RenderTextDiff(_lastTextDiff);
        }
        if (_selectedLineCompareRow is not null)
        {
            UpdateLineComparePanel(_selectedLineCompareRow);
        }
    }

    public void NavigateDiff(bool forward)
    {
        if (_lastTextDiff is null || _lastTextDiff.Hunks.Count == 0) return;

        int count = _lastTextDiff.Hunks.Count;
        if (_currentHunkCursor < 0)
        {
            _currentHunkCursor = forward ? 0 : count - 1;
        }
        else
        {
            _currentHunkCursor = forward
                ? (_currentHunkCursor + 1) % count
                : (_currentHunkCursor - 1 + count) % count;
        }

        JumpToHunk(_currentHunkCursor);
    }

    private void SyncSelectors()
    {
        _isUpdatingSelectors = true;
        try
        {
            var items = BuildChoiceList();
            cmb_compare_left.ItemsSource = items;
            cmb_compare_right.ItemsSource = items;

            cmb_compare_left.SelectedItem = items.FirstOrDefault(i =>
                string.Equals(i.FilePath, _leftPath, StringComparison.OrdinalIgnoreCase));
            cmb_compare_right.SelectedItem = items.FirstOrDefault(i =>
                string.Equals(i.FilePath, _rightPath, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _isUpdatingSelectors = false;
        }
    }

    private List<FileChoiceItem> BuildChoiceList()
    {
        var all = new List<string>(_availableFilePaths);
        if (!string.IsNullOrWhiteSpace(_leftPath) && File.Exists(_leftPath) &&
            !all.Contains(_leftPath, StringComparer.OrdinalIgnoreCase))
        {
            all.Add(_leftPath);
        }
        if (!string.IsNullOrWhiteSpace(_rightPath) && File.Exists(_rightPath) &&
            !all.Contains(_rightPath, StringComparer.OrdinalIgnoreCase))
        {
            all.Add(_rightPath);
        }

        return all
            .Select(p => new FileChoiceItem(p, $"{Path.GetFileName(p)}  ({Path.GetDirectoryName(p)})"))
            .ToList();
    }

    private async Task RunComparisonAsync()
    {
        if (_compareService is null || _fileTypeDetector is null) return;

        if (string.IsNullOrWhiteSpace(_leftPath) || string.IsNullOrWhiteSpace(_rightPath) ||
            !File.Exists(_leftPath) || !File.Exists(_rightPath))
        {
            ShowOnlyPanel(panel_compare_empty);
            lbl_compare_summary.Text = "Select two files";
            btn_compare_prev_diff.IsEnabled = false;
            btn_compare_next_diff.IsEnabled = false;
            btn_compare_copy_diff.IsEnabled = false;
            lbl_compare_hunk_pos.Text = "0 / 0";
            return;
        }

        FileKind leftKind = _fileTypeDetector.Detect(_leftPath);
        FileKind rightKind = _fileTypeDetector.Detect(_rightPath);

        if (leftKind == FileKind.Image && rightKind == FileKind.Image)
        {
            await CompareImagesAsync(_leftPath, _rightPath);
            return;
        }

        if (IsTextComparableKind(leftKind) && IsTextComparableKind(rightKind))
        {
            await CompareTextAsync(_leftPath, _rightPath);
            return;
        }

        await CompareBinaryAsync(_leftPath, _rightPath, leftKind, rightKind);
    }

    private static bool IsTextComparableKind(FileKind kind) =>
        kind is FileKind.Text or FileKind.Code or FileKind.Markdown or FileKind.Csv or FileKind.Html;

    private async Task CompareTextAsync(string leftPath, string rightPath)
    {
        if (_compareService is null) return;

        try
        {
            if (!TryParseOffset(txt_compare_start_offset.Text, out int? startOffset))
            {
                StatusChanged?.Invoke(this, "Invalid start offset: enter a non-negative integer or leave blank.");
                return;
            }
            if (!TryParseOffset(txt_compare_end_offset.Text, out int? endOffset))
            {
                StatusChanged?.Invoke(this, "Invalid end offset: enter a non-negative integer or leave blank.");
                return;
            }
            if (startOffset.HasValue && endOffset.HasValue && endOffset.Value <= startOffset.Value)
            {
                StatusChanged?.Invoke(this, "Warning: end offset is less than or equal to start offset (comparing empty slice).");
            }

            var options = new FileCompareOptions(
                IgnoreWhitespace: chk_compare_ignore_ws.IsChecked == true,
                IgnoreCase: chk_compare_ignore_case.IsChecked == true,
                StartOffset: startOffset,
                EndOffset: endOffset);

            _lastTextDiff = await _compareService.CompareTextFilesAsync(leftPath, rightPath, options);
            _currentHunkCursor = -1;

            lbl_sbs_left_header.Text = leftPath;
            lbl_sbs_right_header.Text = rightPath;

            RenderTextDiff(_lastTextDiff);

            lbl_compare_summary.Text = _lastTextDiff.AreIdentical
                ? "Identical (0 diffs)"
                : $"+{_lastTextDiff.AddedCount}  -{_lastTextDiff.RemovedCount}  ~{_lastTextDiff.ModifiedCount}";

            bool hasHunks = _lastTextDiff.Hunks.Count > 0;
            btn_compare_prev_diff.IsEnabled = hasHunks;
            btn_compare_next_diff.IsEnabled = hasHunks;
            btn_compare_copy_diff.IsEnabled = true;
            lbl_compare_hunk_pos.Text = hasHunks ? $"0 / {_lastTextDiff.Hunks.Count}" : "0 / 0";

            ShowOnlyPanel(_isUnifiedView ? lst_compare_unified : panel_compare_side_by_side);
            StatusChanged?.Invoke(this, $"Compared {Path.GetFileName(leftPath)} vs {Path.GetFileName(rightPath)}: {lbl_compare_summary.Text}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Compare failed: {ex.Message}");
        }
    }

    private void RenderTextDiff(TextDiffResult diff)
    {
        bool onlyDiffs = chk_compare_diff_only.IsChecked == true;
        IEnumerable<DiffRow> rows = onlyDiffs
            ? diff.Rows.Where(r => r.Kind != DiffLineKind.Unchanged)
            : diff.Rows;

        Brush addedBg = GetBrush("DiffAddedBgBrush", Brushes.DarkGreen);
        Brush removedBg = GetBrush("DiffRemovedBgBrush", Brushes.DarkRed);
        Brush modifiedBg = GetBrush("DiffModifiedBgBrush", Brushes.DarkGoldenrod);
        Brush placeholderBg = GetBrush("DiffPlaceholderBgBrush", Brushes.Transparent);
        Brush addedFg = GetBrush("DiffAddedFgBrush", Brushes.LightGreen);
        Brush removedFg = GetBrush("DiffRemovedFgBrush", Brushes.LightCoral);
        Brush modifiedFg = GetBrush("DiffModifiedFgBrush", Brushes.Gold);
        Brush primaryFg = GetBrush("TextPrimaryBrush", Brushes.White);

        var sbsItems = new List<SideBySideRowVm>();
        var unifiedItems = new List<UnifiedRowVm>();

        foreach (DiffRow row in rows)
        {
            switch (row.Kind)
            {
                case DiffLineKind.Unchanged:
                    sbsItems.Add(new SideBySideRowVm(
                        row.LeftLineNumber?.ToString() ?? string.Empty,
                        row.LeftText ?? string.Empty,
                        Brushes.Transparent,
                        primaryFg,
                        row.RightLineNumber?.ToString() ?? string.Empty,
                        row.RightText ?? string.Empty,
                        Brushes.Transparent,
                        primaryFg,
                        row.HunkIndex,
                        row));
                    unifiedItems.Add(new UnifiedRowVm(
                        row.LeftLineNumber?.ToString() ?? string.Empty,
                        row.RightLineNumber?.ToString() ?? string.Empty,
                        " ",
                        row.LeftText ?? string.Empty,
                        Brushes.Transparent,
                        primaryFg,
                        row.HunkIndex,
                        row));
                    break;

                case DiffLineKind.Added:
                    sbsItems.Add(new SideBySideRowVm(
                        string.Empty,
                        string.Empty,
                        placeholderBg,
                        primaryFg,
                        row.RightLineNumber?.ToString() ?? string.Empty,
                        row.RightText ?? string.Empty,
                        addedBg,
                        addedFg,
                        row.HunkIndex,
                        row));
                    unifiedItems.Add(new UnifiedRowVm(
                        string.Empty,
                        row.RightLineNumber?.ToString() ?? string.Empty,
                        "+",
                        row.RightText ?? string.Empty,
                        addedBg,
                        addedFg,
                        row.HunkIndex,
                        row));
                    break;

                case DiffLineKind.Removed:
                    sbsItems.Add(new SideBySideRowVm(
                        row.LeftLineNumber?.ToString() ?? string.Empty,
                        row.LeftText ?? string.Empty,
                        removedBg,
                        removedFg,
                        string.Empty,
                        string.Empty,
                        placeholderBg,
                        primaryFg,
                        row.HunkIndex,
                        row));
                    unifiedItems.Add(new UnifiedRowVm(
                        row.LeftLineNumber?.ToString() ?? string.Empty,
                        string.Empty,
                        "-",
                        row.LeftText ?? string.Empty,
                        removedBg,
                        removedFg,
                        row.HunkIndex,
                        row));
                    break;

                case DiffLineKind.Modified:
                    sbsItems.Add(new SideBySideRowVm(
                        row.LeftLineNumber?.ToString() ?? string.Empty,
                        row.LeftText ?? string.Empty,
                        modifiedBg,
                        modifiedFg,
                        row.RightLineNumber?.ToString() ?? string.Empty,
                        row.RightText ?? string.Empty,
                        modifiedBg,
                        modifiedFg,
                        row.HunkIndex,
                        row));
                    unifiedItems.Add(new UnifiedRowVm(
                        row.LeftLineNumber?.ToString() ?? string.Empty,
                        string.Empty,
                        "-",
                        row.LeftText ?? string.Empty,
                        removedBg,
                        removedFg,
                        row.HunkIndex,
                        row));
                    unifiedItems.Add(new UnifiedRowVm(
                        string.Empty,
                        row.RightLineNumber?.ToString() ?? string.Empty,
                        "+",
                        row.RightText ?? string.Empty,
                        addedBg,
                        addedFg,
                        row.HunkIndex,
                        row));
                    break;
            }
        }

        lst_compare_side_by_side.ItemsSource = sbsItems;
        lst_compare_unified.ItemsSource = unifiedItems;
        UpdateLineComparePanel(null);
    }

    private async Task CompareImagesAsync(string leftPath, string rightPath)
    {
        _lastTextDiff = null;
        btn_compare_prev_diff.IsEnabled = false;
        btn_compare_next_diff.IsEnabled = false;
        btn_compare_copy_diff.IsEnabled = false;
        lbl_compare_hunk_pos.Text = "0 / 0";

        try
        {
            BitmapImage leftBmp = LoadBitmap(leftPath);
            BitmapImage rightBmp = LoadBitmap(rightPath);

            img_compare_left.Source = leftBmp;
            img_compare_right.Source = rightBmp;

            var leftInfo = new FileInfo(leftPath);
            var rightInfo = new FileInfo(rightPath);
            lbl_img_left_title.Text = $"{Path.GetFileName(leftPath)} ({leftBmp.PixelWidth}×{leftBmp.PixelHeight}, {FormatBytes(leftInfo.Length)})";
            lbl_img_right_title.Text = $"{Path.GetFileName(rightPath)} ({rightBmp.PixelWidth}×{rightBmp.PixelHeight}, {FormatBytes(rightInfo.Length)})";

            string metaMatch = leftBmp.PixelWidth == rightBmp.PixelWidth && leftBmp.PixelHeight == rightBmp.PixelHeight
                ? "Same dimensions"
                : "Different dimensions";

            bool bytesMatch = false;
            if (_compareService is not null)
            {
                BinaryCompareMetadata meta = await _compareService.CompareBinaryMetadataAsync(leftPath, rightPath);
                bytesMatch = meta.AreBytesIdentical;
            }

            lbl_compare_summary.Text = bytesMatch ? "Identical images" : metaMatch;
            lbl_compare_image_stats.Text =
                $"Image Comparison — {metaMatch} | Byte-identical: {(bytesMatch ? "Yes" : "No")} | " +
                $"Left: {leftBmp.PixelWidth}×{leftBmp.PixelHeight} ({FormatBytes(leftInfo.Length)}) | " +
                $"Right: {rightBmp.PixelWidth}×{rightBmp.PixelHeight} ({FormatBytes(rightInfo.Length)})";

            ShowOnlyPanel(panel_compare_images);
            StatusChanged?.Invoke(this, $"Compared images: {lbl_compare_summary.Text}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Image compare failed: {ex.Message}");
        }
    }

    private async Task CompareBinaryAsync(string leftPath, string rightPath, FileKind leftKind, FileKind rightKind)
    {
        if (_compareService is null) return;

        _lastTextDiff = null;
        btn_compare_prev_diff.IsEnabled = false;
        btn_compare_next_diff.IsEnabled = false;
        btn_compare_copy_diff.IsEnabled = false;
        lbl_compare_hunk_pos.Text = "0 / 0";

        try
        {
            BinaryCompareMetadata meta = await _compareService.CompareBinaryMetadataAsync(leftPath, rightPath);

            lbl_compare_summary.Text = meta.AreBytesIdentical ? "Identical (SHA-256)" : "Files differ";
            lbl_binary_compare_verdict.Text = meta.AreBytesIdentical
                ? "Files are byte-for-byte identical"
                : "Files differ (Binary / Metadata Comparison)";

            lbl_binary_compare_details.Text =
                $"Left : {meta.LeftPath}\n" +
                $"       Kind={leftKind}, Size={meta.LeftSize:N0} bytes ({FormatBytes(meta.LeftSize)}), Modified={meta.LeftModifiedUtc:u}\n" +
                $"       SHA-256={meta.LeftSha256}\n\n" +
                $"Right: {meta.RightPath}\n" +
                $"       Kind={rightKind}, Size={meta.RightSize:N0} bytes ({FormatBytes(meta.RightSize)}), Modified={meta.RightModifiedUtc:u}\n" +
                $"       SHA-256={meta.RightSha256}";

            ShowOnlyPanel(panel_compare_binary);
            StatusChanged?.Invoke(this, $"Metadata comparison: {lbl_compare_summary.Text}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Binary compare failed: {ex.Message}");
        }
    }

    private void JumpToHunk(int hunkIndex)
    {
        if (_lastTextDiff is null || hunkIndex < 0 || hunkIndex >= _lastTextDiff.Hunks.Count) return;

        lbl_compare_hunk_pos.Text = $"{hunkIndex + 1} / {_lastTextDiff.Hunks.Count}";

        if (_isUnifiedView)
        {
            if (lst_compare_unified.ItemsSource is IList<UnifiedRowVm> items)
            {
                int targetIdx = -1;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].HunkIndex == hunkIndex)
                    {
                        targetIdx = i;
                        break;
                    }
                }
                if (targetIdx >= 0)
                {
                    lst_compare_unified.SelectedIndex = targetIdx;
                    lst_compare_unified.ScrollIntoView(items[targetIdx]);
                }
            }
        }
        else
        {
            if (lst_compare_side_by_side.ItemsSource is IList<SideBySideRowVm> items)
            {
                int targetIdx = -1;
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i].HunkIndex == hunkIndex)
                    {
                        targetIdx = i;
                        break;
                    }
                }
                if (targetIdx >= 0)
                {
                    lst_compare_side_by_side.SelectedIndex = targetIdx;
                    lst_compare_side_by_side.ScrollIntoView(items[targetIdx]);
                }
            }
        }
    }

    private void ShowOnlyPanel(UIElement visiblePanel)
    {
        panel_compare_empty.Visibility = visiblePanel == panel_compare_empty ? Visibility.Visible : Visibility.Collapsed;
        panel_compare_side_by_side.Visibility = visiblePanel == panel_compare_side_by_side ? Visibility.Visible : Visibility.Collapsed;
        lst_compare_unified.Visibility = visiblePanel == lst_compare_unified ? Visibility.Visible : Visibility.Collapsed;
        panel_compare_images.Visibility = visiblePanel == panel_compare_images ? Visibility.Visible : Visibility.Collapsed;
        panel_compare_binary.Visibility = visiblePanel == panel_compare_binary ? Visibility.Visible : Visibility.Collapsed;

        bool isTextDiffVisible = visiblePanel == panel_compare_side_by_side || visiblePanel == lst_compare_unified;
        if (!isTextDiffVisible)
        {
            UpdateLineComparePanel(null);
        }
    }

    private Brush GetBrush(string key, Brush fallback) =>
        TryFindResource(key) as Brush ?? fallback;

    private static BitmapImage LoadBitmap(string path)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(path, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F2} MB";
    }

    private async void OnFileSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingSelectors) return;
        _leftPath = (cmb_compare_left.SelectedItem as FileChoiceItem)?.FilePath ?? _leftPath;
        _rightPath = (cmb_compare_right.SelectedItem as FileChoiceItem)?.FilePath ?? _rightPath;
        await RunComparisonAsync();
    }

    private async void OnBrowseLeftClick(object sender, RoutedEventArgs e)
    {
        string? picked = PickFile("Select Left File");
        if (picked is null) return;
        _leftPath = picked;
        SyncSelectors();
        await RunComparisonAsync();
    }

    private async void OnBrowseRightClick(object sender, RoutedEventArgs e)
    {
        string? picked = PickFile("Select Right File");
        if (picked is null) return;
        _rightPath = picked;
        SyncSelectors();
        await RunComparisonAsync();
    }

    private static string? PickFile(string title)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = "All Files (*.*)|*.*" };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private async void OnSwapFilesClick(object sender, RoutedEventArgs e)
    {
        (_leftPath, _rightPath) = (_rightPath, _leftPath);
        SyncSelectors();
        await RunComparisonAsync();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RunComparisonAsync();

    public bool ToggleLineWrap()
    {
        bool next = DiffTextWrapping != TextWrapping.Wrap;
        SetLineWrap(next);
        return next;
    }

    public void SetLineWrap(bool wrap)
    {
        DiffTextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
        DiffTextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis;
        ScrollViewer.SetHorizontalScrollBarVisibility(
            lst_compare_unified,
            wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto);
        if (sv_line_compare is not null)
        {
            sv_line_compare.HorizontalScrollBarVisibility =
                wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        }

        if (btn_compare_wrap.IsChecked != wrap)
        {
            btn_compare_wrap.IsChecked = wrap;
        }

        StatusChanged?.Invoke(this, wrap ? "Word Wrap: ON" : "Word Wrap: OFF");
    }

    public bool IsLineComparePanelVisible => panel_line_compare.Visibility == Visibility.Visible;
    public string LineCompareLeftText => txt_line_compare_left.Text;
    public string LineCompareRightText => txt_line_compare_right.Text;

    public void SelectDiffRowForLineCompare(DiffRow? row) => UpdateLineComparePanel(row);

    private void OnCompareWrapChanged(object sender, RoutedEventArgs e)
    {
        SetLineWrap(btn_compare_wrap.IsChecked == true);
    }

    private void OnLineComparePanelToggleChanged(object sender, RoutedEventArgs e)
    {
        if (panel_line_compare is null || splitter_line_compare is null) return;

        if (btn_compare_line_panel.IsChecked == true)
        {
            UpdateLineComparePanelFromCurrentSelection();
        }
        else
        {
            panel_line_compare.Visibility = Visibility.Collapsed;
            splitter_line_compare.Visibility = Visibility.Collapsed;
        }
    }

    private void OnCloseLineComparePanelClick(object sender, RoutedEventArgs e)
    {
        btn_compare_line_panel.IsChecked = false;
    }

    private void OnDiffListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateLineComparePanelFromCurrentSelection();
    }

    private void UpdateLineComparePanelFromCurrentSelection()
    {
        DiffRow? selected = _isUnifiedView
            ? (lst_compare_unified.SelectedItem as UnifiedRowVm)?.SourceRow
            : (lst_compare_side_by_side.SelectedItem as SideBySideRowVm)?.SourceRow;

        UpdateLineComparePanel(selected);
    }

    private void UpdateLineComparePanel(DiffRow? row)
    {
        _selectedLineCompareRow = row;
        bool shouldShow = row is not null && btn_compare_line_panel.IsChecked == true;

        panel_line_compare.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
        splitter_line_compare.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;

        if (row is null)
        {
            lbl_line_compare_meta.Text = "Select a line";
            lbl_line_compare_left_num.Text = "LEFT";
            lbl_line_compare_right_num.Text = "RIGHT";
            txt_line_compare_left.Text = string.Empty;
            txt_line_compare_right.Text = string.Empty;
            return;
        }

        string leftNumText = row.LeftLineNumber is int ln ? $"LEFT L{ln}" : "LEFT —";
        string rightNumText = row.RightLineNumber is int rn ? $"RIGHT L{rn}" : "RIGHT —";

        lbl_line_compare_meta.Text = $"{row.Kind}  |  {leftNumText}  vs  {rightNumText}";
        lbl_line_compare_left_num.Text = leftNumText;
        lbl_line_compare_right_num.Text = rightNumText;
        txt_line_compare_left.Text = row.LeftText ?? string.Empty;
        txt_line_compare_right.Text = row.RightText ?? string.Empty;

        Brush addedBg = GetBrush("DiffAddedBgBrush", Brushes.DarkGreen);
        Brush removedBg = GetBrush("DiffRemovedBgBrush", Brushes.DarkRed);
        Brush modifiedBg = GetBrush("DiffModifiedBgBrush", Brushes.DarkGoldenrod);
        Brush placeholderBg = GetBrush("DiffPlaceholderBgBrush", Brushes.Transparent);
        Brush addedFg = GetBrush("DiffAddedFgBrush", Brushes.LightGreen);
        Brush removedFg = GetBrush("DiffRemovedFgBrush", Brushes.LightCoral);
        Brush modifiedFg = GetBrush("DiffModifiedFgBrush", Brushes.Gold);
        Brush primaryFg = GetBrush("TextPrimaryBrush", Brushes.White);

        switch (row.Kind)
        {
            case DiffLineKind.Added:
                border_line_compare_left.Background = placeholderBg;
                txt_line_compare_left.Foreground = primaryFg;
                border_line_compare_right.Background = addedBg;
                txt_line_compare_right.Foreground = addedFg;
                break;
            case DiffLineKind.Removed:
                border_line_compare_left.Background = removedBg;
                txt_line_compare_left.Foreground = removedFg;
                border_line_compare_right.Background = placeholderBg;
                txt_line_compare_right.Foreground = primaryFg;
                break;
            case DiffLineKind.Modified:
                border_line_compare_left.Background = modifiedBg;
                txt_line_compare_left.Foreground = modifiedFg;
                border_line_compare_right.Background = modifiedBg;
                txt_line_compare_right.Foreground = modifiedFg;
                break;
            default:
                border_line_compare_left.Background = Brushes.Transparent;
                txt_line_compare_left.Foreground = primaryFg;
                border_line_compare_right.Background = Brushes.Transparent;
                txt_line_compare_right.Foreground = primaryFg;
                break;
        }
    }

    private void OnViewModeToggleClick(object sender, RoutedEventArgs e)
    {
        _isUnifiedView = btn_compare_view_mode.IsChecked == true;
        btn_compare_view_mode.Content = _isUnifiedView ? "View: Unified" : "View: Side-by-Side";
        if (_lastTextDiff is not null)
        {
            ShowOnlyPanel(_isUnifiedView ? lst_compare_unified : panel_compare_side_by_side);
        }
    }

    private async void OnOptionChanged(object sender, RoutedEventArgs e) => await RunComparisonAsync();

    private static bool TryParseOffset(string? raw, out int? value)
    {
        string trimmed = raw?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmed))
        {
            value = null;
            return true;
        }
        if (int.TryParse(trimmed, out int parsed) && parsed >= 0)
        {
            value = parsed;
            return true;
        }
        value = null;
        return false;
    }

    private async void OnOffsetKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await RunComparisonAsync();
        }
    }

    private async void OnOffsetLostFocus(object sender, RoutedEventArgs e)
    {
        await RunComparisonAsync();
    }

    private async void OnClearOffsetsClick(object sender, RoutedEventArgs e)
    {
        txt_compare_start_offset.Text = string.Empty;
        txt_compare_end_offset.Text = string.Empty;
        await RunComparisonAsync();
    }

    private void OnFilterOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_lastTextDiff is not null)
        {
            RenderTextDiff(_lastTextDiff);
        }
    }

    private void OnPrevDiffClick(object sender, RoutedEventArgs e) => NavigateDiff(false);

    private void OnNextDiffClick(object sender, RoutedEventArgs e) => NavigateDiff(true);

    private void OnCopyDiffClick(object sender, RoutedEventArgs e)
    {
        if (_lastTextDiff is null || _clipboardService is null) return;

        var sb = new StringBuilder();
        sb.AppendLine($"--- {_leftPath}");
        sb.AppendLine($"+++ {_rightPath}");
        sb.AppendLine($"Summary: +{_lastTextDiff.AddedCount} -{_lastTextDiff.RemovedCount} ~{_lastTextDiff.ModifiedCount}");
        foreach (DiffRow row in _lastTextDiff.Rows.Where(r => r.Kind != DiffLineKind.Unchanged))
        {
            switch (row.Kind)
            {
                case DiffLineKind.Removed:
                    sb.AppendLine($"- [{row.LeftLineNumber}] {row.LeftText}");
                    break;
                case DiffLineKind.Added:
                    sb.AppendLine($"+ [{row.RightLineNumber}] {row.RightText}");
                    break;
                case DiffLineKind.Modified:
                    sb.AppendLine($"- [{row.LeftLineNumber}] {row.LeftText}");
                    sb.AppendLine($"+ [{row.RightLineNumber}] {row.RightText}");
                    break;
            }
        }

        _clipboardService.SetText(sb.ToString());
        StatusChanged?.Invoke(this, "Copied diff to clipboard");
    }

    private void OnDiffListMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!ClickToCopyEnabled) return;
        CopySelectedRows();
    }

    private void OnControlPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.C && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (CopySelectedRows())
            {
                e.Handled = true;
            }
        }
    }

    private bool CopySelectedRows()
    {
        if (_clipboardService is null) return false;

        var sb = new StringBuilder();
        if (_isUnifiedView)
        {
            foreach (UnifiedRowVm row in lst_compare_unified.SelectedItems.OfType<UnifiedRowVm>())
            {
                sb.AppendLine($"{row.Prefix} {row.LineText}");
            }
        }
        else
        {
            foreach (SideBySideRowVm row in lst_compare_side_by_side.SelectedItems.OfType<SideBySideRowVm>())
            {
                sb.AppendLine($"{row.LeftText} | {row.RightText}");
            }
        }

        string text = sb.ToString().TrimEnd();
        if (string.IsNullOrEmpty(text)) return false;

        _clipboardService.SetText(text);
        StatusChanged?.Invoke(this, "Copied selected diff line(s)");
        return true;
    }

    private void OnControlDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnControlDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;

        e.Handled = true;
        if (files.Length >= 2)
        {
            await SetFilesAsync(files[0], files[1]);
        }
        else if (string.IsNullOrWhiteSpace(_leftPath))
        {
            await SetFilesAsync(files[0], _rightPath);
        }
        else
        {
            await SetFilesAsync(_leftPath, files[0]);
        }
    }
}
