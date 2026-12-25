using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Services;

namespace TinyFileViewer.Presentation.Controls;

public partial class MultiFileCompareControl : UserControl, IDocumentViewerControl
{
    public sealed record FileChoiceItem(string FilePath, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    public sealed class MultiCellVm
    {
        public required string LineText { get; init; }
        public required string Text { get; init; }
        public required Brush Bg { get; init; }
        public required Brush Fg { get; init; }
    }

    public sealed class MultiRowVm
    {
        public required MultiCellVm[] Cells { get; init; }
        public required int HunkIndex { get; init; }
        public required bool HasAnyDiff { get; init; }
        public required MultiDiffRow SourceRow { get; init; }
    }

    public sealed record MultiLineCompareRowVm(
        string FileAndLineLabel,
        string FullFilePath,
        string Text,
        Brush Bg,
        Brush Fg,
        Brush HeaderFg);

    public sealed class MultiColumnLayout : INotifyPropertyChanged
    {
        private double _contentWidth = MinColumnWidth;
        private double _headerWidth = LineGutterWidth + MinColumnWidth;

        public event PropertyChangedEventHandler? PropertyChanged;

        public double ContentWidth
        {
            get => _contentWidth;
            set
            {
                if (Math.Abs(_contentWidth - value) < 0.5) return;
                _contentWidth = value;
                _headerWidth = LineGutterWidth + value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ContentWidth)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeaderWidth)));
            }
        }

        public double HeaderWidth => _headerWidth;
    }

    private const double MinColumnWidth = 280;
    private const double LineGutterWidth = 42;
    private const double SeparatorWidth = 2;

    private readonly MultiColumnLayout _columnLayout = new();

    private MultiFileCompareService? _multiCompareService;
    private IFileTypeDetector? _fileTypeDetector;
    private WpfClipboardService? _clipboardService;

    private readonly List<string> _filePaths = [];
    private string _baselinePath = string.Empty;
    private string _modeLabel = "All Open";
    private MultiTextDiffResult? _lastTextDiff;
    private MultiDiffRow? _selectedMultiRow;
    private IReadOnlyList<MultiBinaryEntry>? _lastBinaryEntries;
    private List<MultiRowVm> _displayedRows = [];
    private List<int> _displayedHunkFirstIndices = [];
    private int _currentHunkCursor = -1;
    private bool _isUpdatingBaseline;

    public static readonly DependencyProperty DiffTextWrappingProperty = DependencyProperty.Register(
        nameof(DiffTextWrapping),
        typeof(TextWrapping),
        typeof(MultiFileCompareControl),
        new PropertyMetadata(TextWrapping.NoWrap));

    public static readonly DependencyProperty DiffTextTrimmingProperty = DependencyProperty.Register(
        nameof(DiffTextTrimming),
        typeof(TextTrimming),
        typeof(MultiFileCompareControl),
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
    public event EventHandler<(string LeftPath, string RightPath)>? OpenPairCompareRequested;

    public string ModeLabel => _modeLabel;
    public IReadOnlyList<string> FilePaths => _filePaths;
    public string BaselinePath => _baselinePath;

    public MultiFileCompareControl()
    {
        InitializeComponent();
    }

    public void Initialize(
        IFileCompareService compareService,
        IFileTypeDetector fileTypeDetector,
        WpfClipboardService clipboardService,
        IReadOnlyList<string> filePaths,
        string baselinePath,
        string modeLabel)
    {
        _multiCompareService = new MultiFileCompareService(compareService);
        _fileTypeDetector = fileTypeDetector;
        _clipboardService = clipboardService;
        _modeLabel = modeLabel;

        _filePaths.Clear();
        _filePaths.AddRange(MultiFileCompareService.OrderWithBaselineFirst(baselinePath, filePaths));
        _baselinePath = _filePaths.FirstOrDefault() ?? baselinePath;

        lbl_multi_compare_mode.Text = _modeLabel;
        SyncBaselineSelector();

        _ = RunComparisonAsync();
    }

    public void RefreshTheme()
    {
        if (_lastTextDiff is not null)
        {
            RenderSummaryChipsForText(_lastTextDiff);
            RenderTextDiff(_lastTextDiff);
            if (_selectedMultiRow is not null)
            {
                UpdateMultiLineComparePanel(_selectedMultiRow);
            }
        }
        else if (_lastBinaryEntries is not null)
        {
            RenderSummaryChipsForBinary(_lastBinaryEntries);
            RenderBinaryEntries(_lastBinaryEntries);
        }
    }

    public void NavigateDiff(bool forward)
    {
        if (_displayedHunkFirstIndices.Count == 0) return;

        int count = _displayedHunkFirstIndices.Count;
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

    private void SyncBaselineSelector()
    {
        _isUpdatingBaseline = true;
        try
        {
            var items = _filePaths
                .Select(p => new FileChoiceItem(p, $"{Path.GetFileName(p)}  ({Path.GetDirectoryName(p)})"))
                .ToList();
            cmb_multi_compare_baseline.ItemsSource = items;
            cmb_multi_compare_baseline.SelectedItem = items.FirstOrDefault(i =>
                string.Equals(i.FilePath, _baselinePath, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _isUpdatingBaseline = false;
        }
    }

    private async Task RunComparisonAsync()
    {
        if (_multiCompareService is null || _fileTypeDetector is null) return;

        if (_filePaths.Count < 2)
        {
            lbl_multi_compare_summary.Text = "Need at least 2 files";
            btn_multi_prev_diff.IsEnabled = false;
            btn_multi_next_diff.IsEnabled = false;
            btn_multi_compare_copy.IsEnabled = false;
            return;
        }

        var ordered = MultiFileCompareService.OrderWithBaselineFirst(_baselinePath, _filePaths);
        _filePaths.Clear();
        _filePaths.AddRange(ordered);
        _baselinePath = ordered[0];

        bool allImages = ordered.All(p => _fileTypeDetector.Detect(p) == FileKind.Image);
        bool allText = ordered.All(p => IsTextComparableKind(_fileTypeDetector.Detect(p)));

        if (allImages)
        {
            await CompareImagesAsync(ordered);
            return;
        }

        if (allText)
        {
            await CompareTextAsync(ordered);
            return;
        }

        await CompareBinaryAsync(ordered);
    }

    private static bool IsTextComparableKind(FileKind kind) =>
        kind is FileKind.Text or FileKind.Code or FileKind.Markdown or FileKind.Csv or FileKind.Html;

    private async Task CompareTextAsync(IReadOnlyList<string> orderedPaths)
    {
        if (_multiCompareService is null) return;

        try
        {
            var options = new FileCompareOptions(
                IgnoreWhitespace: chk_multi_ignore_ws.IsChecked == true,
                IgnoreCase: chk_multi_ignore_case.IsChecked == true);

            _lastBinaryEntries = null;
            _lastTextDiff = await _multiCompareService.CompareTextFilesAsync(_baselinePath, orderedPaths, options);
            _currentHunkCursor = -1;

            RenderSummaryChipsForText(_lastTextDiff);
            RenderTextDiff(_lastTextDiff);

            int diffFiles = _lastTextDiff.Summaries.Count(s => !s.IsBaseline && !s.AreIdentical);
            lbl_multi_compare_summary.Text = diffFiles == 0
                ? $"All {_lastTextDiff.FilePaths.Count} identical"
                : $"{diffFiles} of {_lastTextDiff.FilePaths.Count - 1} differ vs baseline";

            btn_multi_compare_copy.IsEnabled = true;
            ShowOnlyPanel(panel_multi_compare_text);
            StatusChanged?.Invoke(this, $"Compared {_lastTextDiff.FilePaths.Count} files ({_modeLabel}): {lbl_multi_compare_summary.Text}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Multi-compare failed: {ex.Message}");
        }
    }

    private void RenderTextDiff(MultiTextDiffResult diff)
    {
        bool onlyDiffs = chk_multi_diff_only.IsChecked == true;

        Brush addedBg = GetBrush("DiffAddedBgBrush", Brushes.DarkGreen);
        Brush removedBg = GetBrush("DiffRemovedBgBrush", Brushes.DarkRed);
        Brush modifiedBg = GetBrush("DiffModifiedBgBrush", Brushes.DarkGoldenrod);
        Brush placeholderBg = GetBrush("DiffPlaceholderBgBrush", Brushes.Transparent);
        Brush addedFg = GetBrush("DiffAddedFgBrush", Brushes.LightGreen);
        Brush removedFg = GetBrush("DiffRemovedFgBrush", Brushes.LightCoral);
        Brush modifiedFg = GetBrush("DiffModifiedFgBrush", Brushes.Gold);
        Brush primaryFg = GetBrush("TextPrimaryBrush", Brushes.White);

        // Build headers
        sp_multi_column_headers.Children.Clear();
        for (int f = 0; f < diff.FilePaths.Count; f++)
        {
            if (f > 0)
            {
                var sep = new Border { Width = SeparatorWidth };
                sep.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
                sp_multi_column_headers.Children.Add(sep);
            }

            string path = diff.FilePaths[f];
            string label = f == 0
                ? $"★ {Path.GetFileName(path)} (Baseline)"
                : Path.GetFileName(path);

            var headerText = new TextBlock
            {
                Text = label,
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                ToolTip = path
            };
            headerText.SetBinding(FrameworkElement.WidthProperty, new Binding(nameof(MultiColumnLayout.HeaderWidth)) { Source = _columnLayout });
            headerText.SetResourceReference(TextBlock.ForegroundProperty, f == 0 ? "AccentBrush" : "TextSecondaryBrush");
            sp_multi_column_headers.Children.Add(headerText);
        }

        UpdateColumnWidths(diff.FilePaths.Count);

        // Build dynamic row DataTemplate
        lst_multi_compare_rows.ItemTemplate = BuildMultiRowTemplate(diff.FilePaths.Count);

        // Build view-model rows
        var rowsVm = new List<MultiRowVm>(diff.Rows.Count);
        var hunkFirstIndices = new List<int>();
        int lastHunk = -1;

        foreach (MultiDiffRow row in diff.Rows)
        {
            if (onlyDiffs && !row.HasAnyDiff)
            {
                continue;
            }

            var cellsVm = new MultiCellVm[row.Cells.Count];
            for (int f = 0; f < row.Cells.Count; f++)
            {
                MultiDiffCell cell = row.Cells[f];
                bool isEmptyPlaceholder = row.HasAnyDiff && cell.LineNumber is null && cell.Text is null;

                Brush bg = Brushes.Transparent;
                Brush fg = primaryFg;
                if (f > 0)
                {
                    switch (cell.Kind)
                    {
                        case DiffLineKind.Added:
                            bg = addedBg;
                            fg = addedFg;
                            break;
                        case DiffLineKind.Removed:
                            bg = removedBg;
                            fg = removedFg;
                            break;
                        case DiffLineKind.Modified:
                            bg = modifiedBg;
                            fg = modifiedFg;
                            break;
                        default:
                            if (isEmptyPlaceholder) bg = placeholderBg;
                            break;
                    }
                }
                else if (isEmptyPlaceholder)
                {
                    bg = placeholderBg;
                }

                cellsVm[f] = new MultiCellVm
                {
                    LineText = cell.LineNumber?.ToString() ?? string.Empty,
                    Text = cell.Text ?? string.Empty,
                    Bg = bg,
                    Fg = fg
                };
            }

            if (row.HasAnyDiff && row.HunkIndex != lastHunk && row.HunkIndex >= 0)
            {
                lastHunk = row.HunkIndex;
                hunkFirstIndices.Add(rowsVm.Count);
            }

            rowsVm.Add(new MultiRowVm
            {
                Cells = cellsVm,
                HunkIndex = row.HunkIndex,
                HasAnyDiff = row.HasAnyDiff,
                SourceRow = row
            });
        }

        _displayedRows = rowsVm;
        _displayedHunkFirstIndices = hunkFirstIndices;
        lst_multi_compare_rows.ItemsSource = _displayedRows;
        UpdateMultiLineComparePanel(null);

        bool hasHunks = _displayedHunkFirstIndices.Count > 0;
        btn_multi_prev_diff.IsEnabled = hasHunks;
        btn_multi_next_diff.IsEnabled = hasHunks;
        lbl_multi_hunk_pos.Text = hasHunks ? $"0 / {_displayedHunkFirstIndices.Count}" : "0 / 0";
    }

    private DataTemplate BuildMultiRowTemplate(int columnCount)
    {
        var rowFactory = new FrameworkElementFactory(typeof(StackPanel));
        rowFactory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

        var mono = new FontFamily("Consolas");

        for (int f = 0; f < columnCount; f++)
        {
            if (f > 0)
            {
                var sepFactory = new FrameworkElementFactory(typeof(Border));
                sepFactory.SetValue(FrameworkElement.WidthProperty, SeparatorWidth);
                sepFactory.SetResourceReference(Border.BackgroundProperty, "BorderSubtleBrush");
                rowFactory.AppendChild(sepFactory);
            }

            var gutterBorder = new FrameworkElementFactory(typeof(Border));
            gutterBorder.SetValue(FrameworkElement.WidthProperty, LineGutterWidth);
            gutterBorder.SetValue(Border.PaddingProperty, new Thickness(4, 2, 6, 2));
            gutterBorder.SetBinding(Border.BackgroundProperty, new Binding($"Cells[{f}].Bg"));

            var lineNumText = new FrameworkElementFactory(typeof(TextBlock));
            lineNumText.SetValue(TextBlock.FontFamilyProperty, mono);
            lineNumText.SetValue(TextBlock.FontSizeProperty, 12.0);
            lineNumText.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right);
            lineNumText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
            lineNumText.SetBinding(TextBlock.TextProperty, new Binding($"Cells[{f}].LineText"));
            gutterBorder.AppendChild(lineNumText);
            rowFactory.AppendChild(gutterBorder);

            var contentBorder = new FrameworkElementFactory(typeof(Border));
            contentBorder.SetBinding(FrameworkElement.WidthProperty, new Binding(nameof(MultiColumnLayout.ContentWidth)) { Source = _columnLayout });
            contentBorder.SetValue(Border.PaddingProperty, new Thickness(6, 2, 6, 2));
            contentBorder.SetBinding(Border.BackgroundProperty, new Binding($"Cells[{f}].Bg"));

            var lineText = new FrameworkElementFactory(typeof(TextBlock));
            lineText.SetValue(TextBlock.FontFamilyProperty, mono);
            lineText.SetValue(TextBlock.FontSizeProperty, 12.0);
            lineText.SetBinding(TextBlock.TextWrappingProperty, new Binding(nameof(DiffTextWrapping)) { Source = this });
            lineText.SetBinding(TextBlock.TextTrimmingProperty, new Binding(nameof(DiffTextTrimming)) { Source = this });
            lineText.SetBinding(TextBlock.TextProperty, new Binding($"Cells[{f}].Text"));
            lineText.SetBinding(TextBlock.ForegroundProperty, new Binding($"Cells[{f}].Fg"));
            contentBorder.AppendChild(lineText);
            rowFactory.AppendChild(contentBorder);
        }

        return new DataTemplate { VisualTree = rowFactory };
    }

    private async Task CompareImagesAsync(IReadOnlyList<string> orderedPaths)
    {
        if (_multiCompareService is null || _fileTypeDetector is null) return;

        _lastTextDiff = null;
        _displayedHunkFirstIndices = [];
        btn_multi_prev_diff.IsEnabled = false;
        btn_multi_next_diff.IsEnabled = false;
        lbl_multi_hunk_pos.Text = "0 / 0";

        try
        {
            var entries = await _multiCompareService.CompareBinaryMetadataAsync(_baselinePath, orderedPaths, _fileTypeDetector);
            _lastBinaryEntries = entries;

            RenderSummaryChipsForBinary(entries);
            wp_multi_compare_images.Children.Clear();

            foreach (MultiBinaryEntry entry in entries)
            {
                var card = new Border
                {
                    Style = (Style)FindResource("sc_card"),
                    Width = 340,
                    Margin = new Thickness(0, 0, 12, 12)
                };

                var stack = new StackPanel();
                string titlePrefix = entry.IsBaseline ? "★ " : string.Empty;
                var title = new TextBlock
                {
                    Text = $"{titlePrefix}{Path.GetFileName(entry.FilePath)}",
                    FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = entry.FilePath,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                title.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
                stack.Children.Add(title);

                BitmapImage? bmp = null;
                try
                {
                    bmp = LoadBitmap(entry.FilePath);
                }
                catch
                {
                    // leave null if unreadable
                }

                string status = entry.IsBaseline
                    ? "Baseline"
                    : entry.AreBytesIdenticalToBaseline ? "Byte-identical" : "Differs";
                string dims = bmp is not null ? $"{bmp.PixelWidth}×{bmp.PixelHeight} • " : string.Empty;
                var meta = new TextBlock
                {
                    Text = $"{dims}{FormatBytes(entry.SizeBytes)} • {status}",
                    FontSize = 11.5,
                    Margin = new Thickness(0, 0, 0, 8)
                };
                meta.SetResourceReference(TextBlock.ForegroundProperty,
                    entry.AreBytesIdenticalToBaseline ? "TextSecondaryBrush" : "DiffModifiedFgBrush");
                stack.Children.Add(meta);

                if (bmp is not null)
                {
                    var imgBorder = new Border
                    {
                        Height = 200,
                        CornerRadius = new CornerRadius(4),
                        ClipToBounds = true
                    };
                    imgBorder.SetResourceReference(Border.BackgroundProperty, "CodeBgBrush");
                    imgBorder.Child = new Image
                    {
                        Source = bmp,
                        Stretch = Stretch.Uniform
                    };
                    RenderOptions.SetBitmapScalingMode(imgBorder.Child, BitmapScalingMode.HighQuality);
                    stack.Children.Add(imgBorder);
                }

                card.Child = stack;
                wp_multi_compare_images.Children.Add(card);
            }

            int diffCount = entries.Count(e => !e.IsBaseline && !e.AreBytesIdenticalToBaseline);
            lbl_multi_compare_summary.Text = diffCount == 0
                ? $"All {entries.Count} images identical"
                : $"{diffCount} of {entries.Count - 1} differ vs baseline";
            btn_multi_compare_copy.IsEnabled = true;

            ShowOnlyPanel(panel_multi_compare_images);
            StatusChanged?.Invoke(this, $"Compared {entries.Count} images ({_modeLabel}): {lbl_multi_compare_summary.Text}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Image multi-compare failed: {ex.Message}");
        }
    }

    private async Task CompareBinaryAsync(IReadOnlyList<string> orderedPaths)
    {
        if (_multiCompareService is null || _fileTypeDetector is null) return;

        _lastTextDiff = null;
        _displayedHunkFirstIndices = [];
        btn_multi_prev_diff.IsEnabled = false;
        btn_multi_next_diff.IsEnabled = false;
        lbl_multi_hunk_pos.Text = "0 / 0";

        try
        {
            var entries = await _multiCompareService.CompareBinaryMetadataAsync(_baselinePath, orderedPaths, _fileTypeDetector);
            _lastBinaryEntries = entries;

            RenderSummaryChipsForBinary(entries);
            RenderBinaryEntries(entries);

            int diffCount = entries.Count(e => !e.IsBaseline && !e.AreBytesIdenticalToBaseline);
            lbl_multi_compare_summary.Text = diffCount == 0
                ? $"All {entries.Count} identical (SHA-256)"
                : $"{diffCount} of {entries.Count - 1} differ vs baseline";
            btn_multi_compare_copy.IsEnabled = true;

            ShowOnlyPanel(panel_multi_compare_binary);
            StatusChanged?.Invoke(this, $"Metadata comparison of {entries.Count} files ({_modeLabel}): {lbl_multi_compare_summary.Text}");
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Metadata multi-compare failed: {ex.Message}");
        }
    }

    private void RenderBinaryEntries(IReadOnlyList<MultiBinaryEntry> entries)
    {
        sp_multi_compare_binary.Children.Clear();

        foreach (MultiBinaryEntry entry in entries)
        {
            var card = new Border
            {
                Style = (Style)FindResource("sc_card"),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var stack = new StackPanel();
            string status = entry.IsBaseline
                ? "BASELINE"
                : entry.AreBytesIdenticalToBaseline ? "IDENTICAL" : "DIFFERS";

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var name = new TextBlock
            {
                Text = Path.GetFileName(entry.FilePath),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
            DockPanel.SetDock(name, Dock.Left);
            header.Children.Add(name);

            var badge = new Border
            {
                Style = (Style)FindResource("sc_badge"),
                Margin = new Thickness(10, 0, 0, 0)
            };
            var badgeText = new TextBlock
            {
                Text = status,
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold
            };
            badgeText.SetResourceReference(TextBlock.ForegroundProperty,
                entry.IsBaseline ? "AccentBrush" :
                entry.AreBytesIdenticalToBaseline ? "DiffAddedFgBrush" : "DiffModifiedFgBrush");
            badge.Child = badgeText;
            DockPanel.SetDock(badge, Dock.Right);
            header.Children.Add(badge);
            stack.Children.Add(header);

            var details = new TextBlock
            {
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Text =
                    $"Path    : {entry.FilePath}\n" +
                    $"Kind    : {entry.Kind} | Size: {entry.SizeBytes:N0} bytes ({FormatBytes(entry.SizeBytes)}) | Modified: {entry.ModifiedUtc:u}\n" +
                    $"SHA-256 : {entry.Sha256}"
            };
            details.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            stack.Children.Add(details);

            card.Child = stack;
            sp_multi_compare_binary.Children.Add(card);
        }
    }

    private void RenderSummaryChipsForText(MultiTextDiffResult diff)
    {
        sp_multi_compare_chips.Children.Clear();
        foreach (MultiFileDiffSummary summary in diff.Summaries)
        {
            string stat = summary.IsBaseline
                ? "BASELINE"
                : summary.AreIdentical
                    ? "Identical"
                    : $"+{summary.AddedCount} -{summary.RemovedCount} ~{summary.ModifiedCount}";

            Brush statFg = summary.IsBaseline
                ? GetBrush("AccentBrush", Brushes.DeepSkyBlue)
                : summary.AreIdentical
                    ? GetBrush("DiffAddedFgBrush", Brushes.LightGreen)
                    : GetBrush("DiffModifiedFgBrush", Brushes.Gold);

            sp_multi_compare_chips.Children.Add(BuildSummaryChip(summary.FilePath, stat, statFg, summary.IsBaseline));
        }
    }

    private void RenderSummaryChipsForBinary(IReadOnlyList<MultiBinaryEntry> entries)
    {
        sp_multi_compare_chips.Children.Clear();
        foreach (MultiBinaryEntry entry in entries)
        {
            string stat = entry.IsBaseline
                ? "BASELINE"
                : entry.AreBytesIdenticalToBaseline ? "Identical" : "Differs";

            Brush statFg = entry.IsBaseline
                ? GetBrush("AccentBrush", Brushes.DeepSkyBlue)
                : entry.AreBytesIdenticalToBaseline
                    ? GetBrush("DiffAddedFgBrush", Brushes.LightGreen)
                    : GetBrush("DiffModifiedFgBrush", Brushes.Gold);

            sp_multi_compare_chips.Children.Add(BuildSummaryChip(entry.FilePath, stat, statFg, entry.IsBaseline));
        }
    }

    private Border BuildSummaryChip(string filePath, string statusText, Brush statusFg, bool isBaseline)
    {
        var chip = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(0, 0, 8, 0),
            ToolTip = filePath
        };
        chip.SetResourceReference(Border.BackgroundProperty, "BgElevatedBrush");
        chip.SetResourceReference(Border.BorderBrushProperty, isBaseline ? "AccentBrush" : "BorderSubtleBrush");

        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

        var nameText = new TextBlock
        {
            Text = Path.GetFileName(filePath),
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        nameText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimaryBrush");
        row.Children.Add(nameText);

        var statText = new TextBlock
        {
            Text = statusText,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = statusFg,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.Children.Add(statText);

        if (!isBaseline)
        {
            var twoWayBtn = new Button
            {
                Content = "2-Way",
                Style = (Style)FindResource("sc_btn"),
                Padding = new Thickness(5, 1, 5, 1),
                FontSize = 10,
                Margin = new Thickness(8, 0, 0, 0),
                ToolTip = $"Open full 2-file compare: {Path.GetFileName(_baselinePath)} ↔ {Path.GetFileName(filePath)}"
            };
            twoWayBtn.Click += (_, _) => OpenPairCompareRequested?.Invoke(this, (_baselinePath, filePath));
            row.Children.Add(twoWayBtn);
        }

        chip.Child = row;
        return chip;
    }

    private void JumpToHunk(int hunkCursor)
    {
        if (hunkCursor < 0 || hunkCursor >= _displayedHunkFirstIndices.Count) return;

        lbl_multi_hunk_pos.Text = $"{hunkCursor + 1} / {_displayedHunkFirstIndices.Count}";
        int rowIndex = _displayedHunkFirstIndices[hunkCursor];
        if (rowIndex >= 0 && rowIndex < _displayedRows.Count)
        {
            lst_multi_compare_rows.SelectedIndex = rowIndex;
            lst_multi_compare_rows.ScrollIntoView(_displayedRows[rowIndex]);
        }
    }

    private void ShowOnlyPanel(UIElement visiblePanel)
    {
        panel_multi_compare_text.Visibility = visiblePanel == panel_multi_compare_text ? Visibility.Visible : Visibility.Collapsed;
        panel_multi_compare_images.Visibility = visiblePanel == panel_multi_compare_images ? Visibility.Visible : Visibility.Collapsed;
        panel_multi_compare_binary.Visibility = visiblePanel == panel_multi_compare_binary ? Visibility.Visible : Visibility.Collapsed;

        if (visiblePanel != panel_multi_compare_text)
        {
            UpdateMultiLineComparePanel(null);
        }
    }

    public bool IsLineComparePanelVisible => panel_multi_line_compare.Visibility == Visibility.Visible;
    public IReadOnlyList<MultiLineCompareRowVm> MultiLineCompareRows =>
        ic_multi_line_compare_rows.ItemsSource as IReadOnlyList<MultiLineCompareRowVm> ?? [];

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

        if (sv_multi_line_compare is not null)
        {
            sv_multi_line_compare.HorizontalScrollBarVisibility =
                wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        }

        if (btn_multi_compare_wrap is not null && btn_multi_compare_wrap.IsChecked != wrap)
        {
            btn_multi_compare_wrap.IsChecked = wrap;
        }

        StatusChanged?.Invoke(this, wrap ? "Word Wrap: ON" : "Word Wrap: OFF");
    }

    public void SelectMultiRowForLineCompare(MultiDiffRow? row, IReadOnlyList<string>? overrideFilePaths = null)
    {
        if (overrideFilePaths is not null)
        {
            _filePaths.Clear();
            _filePaths.AddRange(overrideFilePaths);
        }
        UpdateMultiLineComparePanel(row);
    }

    private void OnMultiWrapChanged(object sender, RoutedEventArgs e)
    {
        SetLineWrap(btn_multi_compare_wrap.IsChecked == true);
    }

    private void OnMultiLineComparePanelToggleChanged(object sender, RoutedEventArgs e)
    {
        if (panel_multi_line_compare is null || splitter_multi_line_compare is null) return;

        if (btn_multi_compare_line_panel.IsChecked == true)
        {
            UpdateMultiLineComparePanelFromCurrentSelection();
        }
        else
        {
            panel_multi_line_compare.Visibility = Visibility.Collapsed;
            splitter_multi_line_compare.Visibility = Visibility.Collapsed;
        }
    }

    private void OnCloseMultiLineComparePanelClick(object sender, RoutedEventArgs e)
    {
        btn_multi_compare_line_panel.IsChecked = false;
    }

    private void OnMultiRowsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateMultiLineComparePanelFromCurrentSelection();
    }

    private void UpdateMultiLineComparePanelFromCurrentSelection()
    {
        MultiDiffRow? selected = (lst_multi_compare_rows.SelectedItem as MultiRowVm)?.SourceRow;
        UpdateMultiLineComparePanel(selected);
    }

    private void UpdateMultiLineComparePanel(MultiDiffRow? row)
    {
        _selectedMultiRow = row;
        bool shouldShow = row is not null && btn_multi_compare_line_panel.IsChecked == true;

        panel_multi_line_compare.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
        splitter_multi_line_compare.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;

        if (row is null)
        {
            lbl_multi_line_compare_meta.Text = "Select a row";
            ic_multi_line_compare_rows.ItemsSource = Array.Empty<MultiLineCompareRowVm>();
            return;
        }

        Brush addedBg = GetBrush("DiffAddedBgBrush", Brushes.DarkGreen);
        Brush removedBg = GetBrush("DiffRemovedBgBrush", Brushes.DarkRed);
        Brush modifiedBg = GetBrush("DiffModifiedBgBrush", Brushes.DarkGoldenrod);
        Brush placeholderBg = GetBrush("DiffPlaceholderBgBrush", Brushes.Transparent);
        Brush addedFg = GetBrush("DiffAddedFgBrush", Brushes.LightGreen);
        Brush removedFg = GetBrush("DiffRemovedFgBrush", Brushes.LightCoral);
        Brush modifiedFg = GetBrush("DiffModifiedFgBrush", Brushes.Gold);
        Brush primaryFg = GetBrush("TextPrimaryBrush", Brushes.White);
        Brush accentFg = GetBrush("AccentBrush", Brushes.CornflowerBlue);
        Brush secondaryFg = GetBrush("TextSecondaryBrush", Brushes.LightGray);

        int fileCount = Math.Min(row.Cells.Count, _filePaths.Count);
        int diffFiles = 0;
        var items = new List<MultiLineCompareRowVm>(fileCount);

        for (int f = 0; f < fileCount; f++)
        {
            MultiDiffCell cell = row.Cells[f];
            string path = _filePaths[f];
            string fileName = Path.GetFileName(path);
            string lineTag = cell.LineNumber is int ln ? $"L{ln}" : "—";
            string label = f == 0 ? $"★ {fileName} ({lineTag})" : $"{fileName} ({lineTag})";

            bool isEmptyPlaceholder = row.HasAnyDiff && cell.LineNumber is null && cell.Text is null;
            Brush bg = Brushes.Transparent;
            Brush fg = primaryFg;

            if (f > 0)
            {
                if (cell.Kind != DiffLineKind.Unchanged) diffFiles++;
                switch (cell.Kind)
                {
                    case DiffLineKind.Added:
                        bg = addedBg;
                        fg = addedFg;
                        break;
                    case DiffLineKind.Removed:
                        bg = removedBg;
                        fg = removedFg;
                        break;
                    case DiffLineKind.Modified:
                        bg = modifiedBg;
                        fg = modifiedFg;
                        break;
                    default:
                        if (isEmptyPlaceholder) bg = placeholderBg;
                        break;
                }
            }
            else if (isEmptyPlaceholder)
            {
                bg = placeholderBg;
            }

            items.Add(new MultiLineCompareRowVm(
                FileAndLineLabel: label,
                FullFilePath: path,
                Text: cell.Text ?? string.Empty,
                Bg: bg,
                Fg: fg,
                HeaderFg: f == 0 ? accentFg : secondaryFg));
        }

        lbl_multi_line_compare_meta.Text = row.HasAnyDiff
            ? $"{fileCount} files  |  {diffFiles} differing"
            : $"Identical across {fileCount} files";

        ic_multi_line_compare_rows.ItemsSource = items;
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

    private async void OnBaselineSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isUpdatingBaseline) return;
        if (cmb_multi_compare_baseline.SelectedItem is FileChoiceItem item)
        {
            _baselinePath = item.FilePath;
            await RunComparisonAsync();
        }
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await RunComparisonAsync();

    private async void OnOptionChanged(object sender, RoutedEventArgs e) => await RunComparisonAsync();

    private void OnFilterOptionChanged(object sender, RoutedEventArgs e)
    {
        if (_lastTextDiff is not null)
        {
            RenderTextDiff(_lastTextDiff);
        }
    }

    private void UpdateColumnWidths(int columnCount)
    {
        if (columnCount <= 0) return;
        double available = panel_multi_compare_text.ActualWidth > 0
            ? panel_multi_compare_text.ActualWidth
            : ActualWidth;
        if (available <= 0) return;

        double fixedWidth = (columnCount * LineGutterWidth) + ((columnCount - 1) * SeparatorWidth) + 2;
        double computed = Math.Max(MinColumnWidth, (available - fixedWidth) / columnCount);
        _columnLayout.ContentWidth = computed;
    }

    private void OnTextPanelSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_lastTextDiff is not null)
        {
            UpdateColumnWidths(_lastTextDiff.FilePaths.Count);
        }
    }

    private void OnPrevDiffClick(object sender, RoutedEventArgs e) => NavigateDiff(false);

    private void OnNextDiffClick(object sender, RoutedEventArgs e) => NavigateDiff(true);

    private void OnCopySummaryClick(object sender, RoutedEventArgs e)
    {
        if (_clipboardService is null) return;

        var sb = new StringBuilder();
        sb.AppendLine($"Multi-File Compare ({_modeLabel})");
        sb.AppendLine($"Baseline: {_baselinePath}");

        if (_lastTextDiff is not null)
        {
            foreach (MultiFileDiffSummary s in _lastTextDiff.Summaries)
            {
                string status = s.IsBaseline
                    ? "BASELINE"
                    : s.AreIdentical ? "Identical" : $"+{s.AddedCount} -{s.RemovedCount} ~{s.ModifiedCount}";
                sb.AppendLine($"- {s.FilePath}: {status}");
            }
        }
        else if (_lastBinaryEntries is not null)
        {
            foreach (MultiBinaryEntry entry in _lastBinaryEntries)
            {
                string status = entry.IsBaseline
                    ? "BASELINE"
                    : entry.AreBytesIdenticalToBaseline ? "Identical" : "Differs";
                sb.AppendLine($"- {entry.FilePath} ({entry.Kind}, {entry.SizeBytes:N0} B): {status}");
            }
        }

        _clipboardService.SetText(sb.ToString().TrimEnd());
        StatusChanged?.Invoke(this, "Copied multi-file compare summary to clipboard");
    }
}
