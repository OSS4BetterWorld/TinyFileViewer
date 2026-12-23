using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class MarkdownViewerControl : UserControl, IEditableDocumentControl
{
    private const long LargeMarkdownThresholdBytes = 2 * 1024 * 1024; // 2 MB

    private sealed record BlockSectionInfo(int BlockIndex, string SectionText, bool IsCodeOrQuote);

    private ILineIndexedFileSource? _source;
    private IMarkdownParser? _parser;
    private IClipboardService? _clipboard;
    private IAppDataStore? _appData;
    private ITextDocumentService? _textDocumentService;
    private bool _isRenderedBuilt;
    private bool _isEditMode;
    private readonly DispatcherTimer _livePreviewTimer;

    private readonly Dictionary<int, string> _highlightedBlocks = [];
    private List<int> _highlightedLines = [];
    private Block? _lastInteractedBlock;

    private bool _isPanning;
    private Point _panStart;
    private double _panStartH;
    private double _panStartV;
    private ScrollViewer? _flowScrollViewer;

    private bool _clickToCopyEnabled;
    public bool ClickToCopyEnabled
    {
        get => _clickToCopyEnabled;
        set
        {
            _clickToCopyEnabled = value;
            ctrl_md_raw.ClickToCopyEnabled = value;
        }
    }

    public bool IsEditMode => _isEditMode;
    public bool HasUnsavedChanges => ctrl_md_raw.HasUnsavedChanges;

    public event EventHandler<string>? StatusChanged;
    public event EventHandler<bool>? DirtyStateChanged;
    public event EventHandler<bool>? EditModeChanged;
    public event EventHandler<string>? FileSaved;

    public MarkdownViewerControl()
    {
        InitializeComponent();
        HighlightBrushHelper.PopulateColorSelector(cmb_md_highlight_color);
        _livePreviewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _livePreviewTimer.Tick += (_, _) =>
        {
            _livePreviewTimer.Stop();
            RenderLivePreviewText(ctrl_md_raw.CurrentEditorText);
        };

        ctrl_md_raw.StatusChanged += (_, msg) => StatusChanged?.Invoke(this, msg);
        ctrl_md_raw.DirtyStateChanged += (_, dirty) => DirtyStateChanged?.Invoke(this, dirty);
        ctrl_md_raw.FileSaved += (_, path) =>
        {
            RenderLivePreviewText(ctrl_md_raw.CurrentEditorText);
            FileSaved?.Invoke(this, path);
        };
        ctrl_md_raw.EditorTextChanged += (_, _) =>
        {
            if (_isEditMode && btn_md_split_preview.IsChecked == true)
            {
                _livePreviewTimer.Stop();
                _livePreviewTimer.Start();
            }
        };
    }

    public async Task LoadSourceAsync(
        ILineIndexedFileSource source,
        IMarkdownParser parser,
        IClipboardService clipboard,
        IAppDataStore? appData = null,
        ITextDocumentService? textDocumentService = null)
    {
        _source = source;
        _parser = parser;
        _clipboard = clipboard;
        _appData = appData;
        _textDocumentService = textDocumentService;
        _isRenderedBuilt = false;
        _lastInteractedBlock = null;

        _highlightedBlocks.Clear();
        _highlightedLines.Clear();
        if (_appData is not null)
        {
            var saved = _appData.GetMarkdownHighlights(source.FilePath);
            foreach (int b in saved.HighlightedBlocks)
            {
                _highlightedBlocks[b] = saved.HighlightedBlockColors.TryGetValue(b, out string? hex) ? hex : string.Empty;
            }
            foreach (var kvp in saved.HighlightedBlockColors)
            {
                _highlightedBlocks[kvp.Key] = kvp.Value;
            }
            _highlightedLines = [.. saved.HighlightedLines];
        }

        ctrl_md_raw.LoadSource(
            source,
            clipboard,
            _highlightedLines,
            lines =>
            {
                _highlightedLines = [.. lines];
                SaveHighlights();
            },
            textDocumentService: _textDocumentService);

        if (source.SizeBytes > LargeMarkdownThresholdBytes)
        {
            ShowRawMode();
            StatusChanged?.Invoke(this, $"Large Markdown ({source.SizeBytes / 1024.0 / 1024.0:F1} MB): opened in Virtualized Raw mode. Click 'Rendered' to render.");
            return;
        }

        await BuildRenderedViewAsync();
        ShowRenderedMode();
    }

    public async Task RefreshViewSourceAsync(ILineIndexedFileSource newSource)
    {
        _source = newSource;
        ctrl_md_raw.RefreshViewSource(newSource);
        _isRenderedBuilt = false;
        if (!_isEditMode && fdsv_markdown.Visibility == Visibility.Visible)
        {
            await BuildRenderedViewAsync();
        }
    }

    public async Task<bool> SetEditModeAsync(bool enabled)
    {
        if (_source is null) return false;
        if (_isEditMode == enabled) return true;

        bool ok = await ctrl_md_raw.SetEditModeAsync(enabled);
        if (!ok) return false;

        _isEditMode = enabled;
        btn_md_split_preview.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        btn_md_mode_rendered.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;
        btn_md_mode_raw.Visibility = enabled ? Visibility.Collapsed : Visibility.Visible;

        if (enabled)
        {
            ApplyEditSplitLayout();
            if (btn_md_split_preview.IsChecked == true)
            {
                RenderLivePreviewText(ctrl_md_raw.CurrentEditorText);
            }
        }
        else
        {
            _livePreviewTimer.Stop();
            await BuildRenderedViewAsync();
            ShowRenderedMode();
        }

        EditModeChanged?.Invoke(this, enabled);
        return true;
    }

    public Task<bool> SaveAsync() => ctrl_md_raw.SaveAsync();
    public Task<bool> SaveAsAsync() => ctrl_md_raw.SaveAsAsync();
    public Task<bool> ConfirmDiscardOrSaveAsync() => ctrl_md_raw.ConfirmDiscardOrSaveAsync();

    private void OnSplitPreviewToggled(object sender, RoutedEventArgs e)
    {
        if (!_isEditMode) return;
        ApplyEditSplitLayout();
        if (btn_md_split_preview.IsChecked == true)
        {
            RenderLivePreviewText(ctrl_md_raw.CurrentEditorText);
        }
    }

    private void ApplyEditSplitLayout()
    {
        bool split = btn_md_split_preview.IsChecked == true;
        ctrl_md_raw.Visibility = Visibility.Visible;
        if (split)
        {
            col_md_editor.Width = new GridLength(1, GridUnitType.Star);
            col_md_splitter.Width = new GridLength(4);
            col_md_preview.Width = new GridLength(1, GridUnitType.Star);
            splitter_md_live.Visibility = Visibility.Visible;
            fdsv_markdown.Visibility = Visibility.Visible;
        }
        else
        {
            col_md_editor.Width = new GridLength(1, GridUnitType.Star);
            col_md_splitter.Width = new GridLength(0);
            col_md_preview.Width = new GridLength(0);
            splitter_md_live.Visibility = Visibility.Collapsed;
            fdsv_markdown.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderLivePreviewText(string markdown)
    {
        if (_parser is null) return;
        var docModel = _parser.Parse(markdown ?? string.Empty);
        fdsv_markdown.Document = BuildFlowDocument(docModel);
        _isRenderedBuilt = true;
    }

    public void RefreshTheme()
    {
        ctrl_md_raw.RefreshTheme();
        if (_isRenderedBuilt)
        {
            _ = BuildRenderedViewAsync();
        }
    }

    private void SaveHighlights()
    {
        if (_source is null || _appData is null) return;
        _appData.SaveMarkdownHighlights(_source.FilePath, new MarkdownHighlightData
        {
            HighlightedBlocks = [.. _highlightedBlocks.Keys],
            HighlightedLines = [.. _highlightedLines],
            HighlightedBlockColors = _highlightedBlocks
                .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value)
        });
    }

    private async Task BuildRenderedViewAsync()
    {
        if (_source is null || _parser is null) return;

        string raw = await _source.GetFullTextAsync();
        var docModel = _parser.Parse(raw);
        fdsv_markdown.Document = BuildFlowDocument(docModel);
        _isRenderedBuilt = true;
    }

    private FlowDocument BuildFlowDocument(MarkdownDocument docModel)
    {
        var flow = new FlowDocument
        {
            PagePadding = new Thickness(28, 20, 28, 28),
            FontFamily = new FontFamily("Segoe UI, Inter, Arial"),
            FontSize = 14
        };
        flow.SetResourceReference(FlowDocument.BackgroundProperty, "BgPrimaryBrush");
        flow.SetResourceReference(FlowDocument.ForegroundProperty, "TextPrimaryBrush");

        for (int i = 0; i < docModel.Blocks.Count; i++)
        {
            var blockModel = docModel.Blocks[i];
            var wpfBlock = ConvertBlock(blockModel);
            string sectionText = ExtractSectionText(docModel.Blocks, i);
            bool isSpecial = blockModel is CodeBlock or BlockquoteBlock;
            wpfBlock.Tag = new BlockSectionInfo(i, sectionText, isSpecial);
            ApplyBlockHighlightVisual(wpfBlock, i, isSpecial);
            flow.Blocks.Add(wpfBlock);
        }

        return flow;
    }

    private void ApplyBlockHighlightVisual(Block wpfBlock, int blockIndex, bool isSpecial)
    {
        if (_highlightedBlocks.TryGetValue(blockIndex, out string? blockHex))
        {
            Brush? brush = HighlightBrushHelper.CreateHighlightBrush(blockHex, this);
            if (brush is not null)
            {
                wpfBlock.Background = brush;
            }
            else
            {
                wpfBlock.SetResourceReference(TextElement.BackgroundProperty, "HighlightBgBrush");
            }
        }
        else if (!isSpecial)
        {
            wpfBlock.ClearValue(TextElement.BackgroundProperty);
        }
        else if (wpfBlock is Paragraph && wpfBlock.Tag is BlockSectionInfo info && info.IsCodeOrQuote)
        {
            // Restore code block background if not highlighted
            wpfBlock.SetResourceReference(TextElement.BackgroundProperty, "CodeBgBrush");
        }
    }

    private static string ExtractSectionText(IReadOnlyList<MarkdownBlock> blocks, int index)
    {
        var current = blocks[index];
        if (current is HeadingBlock heading)
        {
            var sb = new StringBuilder();
            sb.AppendLine(ExtractBlockText(heading));
            for (int j = index + 1; j < blocks.Count; j++)
            {
                if (blocks[j] is HeadingBlock nextHeading && nextHeading.Level <= heading.Level)
                {
                    break;
                }
                string t = ExtractBlockText(blocks[j]);
                if (!string.IsNullOrEmpty(t))
                {
                    sb.AppendLine(t);
                }
            }
            return sb.ToString().TrimEnd();
        }

        return ExtractBlockText(current);
    }

    private static string ExtractBlockText(MarkdownBlock block) => block switch
    {
        HeadingBlock h => string.Concat(h.Inlines.Select(InlineToText)),
        ParagraphBlock p => string.Concat(p.Inlines.Select(InlineToText)),
        CodeBlock c => c.Code,
        BlockquoteBlock q => string.Concat(q.Inlines.Select(InlineToText)),
        ListBlock l => string.Join(Environment.NewLine, l.Items.Select(item => "• " + string.Concat(item.Select(InlineToText)))),
        TableBlock t => string.Join(Environment.NewLine,
            new[] { string.Join("\t", t.Headers.Select(h => string.Concat(h.Select(InlineToText)))) }
            .Concat(t.Rows.Select(r => string.Join("\t", r.Select(c => string.Concat(c.Select(InlineToText))))))),
        HorizontalRuleBlock => "---",
        _ => string.Empty
    };

    private static string InlineToText(MarkdownInline inline) => inline switch
    {
        TextRun t => t.Text,
        BoldRun b => b.Text,
        ItalicRun i => i.Text,
        CodeRun c => c.Text,
        LinkRun l => l.Text,
        _ => string.Empty
    };

    private Block ConvertBlock(MarkdownBlock block)
    {
        switch (block)
        {
            case HeadingBlock h:
            {
                var p = new Paragraph { Margin = new Thickness(0, 14, 0, 6), FontWeight = FontWeights.Bold };
                p.FontSize = h.Level switch
                {
                    1 => 26,
                    2 => 22,
                    3 => 18,
                    4 => 16,
                    _ => 14
                };
                AddInlines(p.Inlines, h.Inlines);
                return p;
            }
            case ParagraphBlock para:
            {
                var p = new Paragraph { Margin = new Thickness(0, 4, 0, 10), LineHeight = 22 };
                AddInlines(p.Inlines, para.Inlines);
                return p;
            }
            case CodeBlock code:
            {
                var p = new Paragraph
                {
                    FontFamily = new FontFamily("Consolas, Cascadia Mono, Courier New"),
                    FontSize = 13,
                    Padding = new Thickness(12),
                    Margin = new Thickness(0, 6, 0, 12)
                };
                p.SetResourceReference(TextElement.BackgroundProperty, "CodeBgBrush");
                p.Inlines.Add(new Run(code.Code));
                return p;
            }
            case BlockquoteBlock quote:
            {
                var p = new Paragraph
                {
                    Margin = new Thickness(12, 6, 0, 10),
                    Padding = new Thickness(12, 4, 4, 4),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    FontStyle = FontStyles.Italic
                };
                p.SetResourceReference(Block.BorderBrushProperty, "AccentBrush");
                p.SetResourceReference(TextElement.ForegroundProperty, "TextSecondaryBrush");
                AddInlines(p.Inlines, quote.Inlines);
                return p;
            }
            case ListBlock list:
            {
                var wpfList = new List
                {
                    MarkerStyle = list.IsOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
                    Margin = new Thickness(8, 4, 0, 10)
                };
                foreach (var item in list.Items)
                {
                    var p = new Paragraph { Margin = new Thickness(0, 2, 0, 2) };
                    AddInlines(p.Inlines, item);
                    wpfList.ListItems.Add(new ListItem(p));
                }
                return wpfList;
            }
            case TableBlock table:
            {
                var wpfTable = new Table { CellSpacing = 0, Margin = new Thickness(0, 6, 0, 12) };
                for (int c = 0; c < table.Headers.Count; c++)
                {
                    wpfTable.Columns.Add(new TableColumn());
                }

                var group = new TableRowGroup();
                var headerRow = new TableRow();
                headerRow.SetResourceReference(TableRow.BackgroundProperty, "BgElevatedBrush");
                foreach (var hCell in table.Headers)
                {
                    var p = new Paragraph { FontWeight = FontWeights.SemiBold, Margin = new Thickness(4) };
                    AddInlines(p.Inlines, hCell);
                    var cell = new TableCell(p) { BorderThickness = new Thickness(0.5), Padding = new Thickness(6) };
                    cell.SetResourceReference(TableCell.BorderBrushProperty, "BorderSubtleBrush");
                    headerRow.Cells.Add(cell);
                }
                group.Rows.Add(headerRow);

                foreach (var row in table.Rows)
                {
                    var tr = new TableRow();
                    foreach (var rCell in row)
                    {
                        var p = new Paragraph { Margin = new Thickness(4) };
                        AddInlines(p.Inlines, rCell);
                        var cell = new TableCell(p) { BorderThickness = new Thickness(0.5), Padding = new Thickness(6) };
                        cell.SetResourceReference(TableCell.BorderBrushProperty, "BorderSubtleBrush");
                        tr.Cells.Add(cell);
                    }
                    group.Rows.Add(tr);
                }

                wpfTable.RowGroups.Add(group);
                return wpfTable;
            }
            case HorizontalRuleBlock:
            {
                var p = new Paragraph
                {
                    Margin = new Thickness(0, 10, 0, 10),
                    BorderThickness = new Thickness(0, 0, 0, 1)
                };
                p.SetResourceReference(Block.BorderBrushProperty, "BorderSubtleBrush");
                return p;
            }
            default:
                return new Paragraph();
        }
    }

    private static void AddInlines(InlineCollection target, IReadOnlyList<MarkdownInline> inlines)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case TextRun t:
                    target.Add(new Run(t.Text));
                    break;
                case BoldRun b:
                    target.Add(new Bold(new Run(b.Text)));
                    break;
                case ItalicRun it:
                    target.Add(new Italic(new Run(it.Text)));
                    break;
                case CodeRun c:
                {
                    var run = new Run($" {c.Text} ")
                    {
                        FontFamily = new FontFamily("Consolas, Cascadia Mono, Courier New")
                    };
                    run.SetResourceReference(TextElement.BackgroundProperty, "CodeBgBrush");
                    target.Add(run);
                    break;
                }
                case LinkRun l:
                {
                    var link = new Hyperlink(new Run(l.Text)) { ToolTip = l.Url };
                    link.SetResourceReference(TextElement.ForegroundProperty, "AccentHoverBrush");
                    target.Add(link);
                    break;
                }
            }
        }
    }

    private void SetZoom(double newZoomPercent)
    {
        double clamped = Math.Clamp(newZoomPercent, 50, 300);
        fdsv_markdown.Zoom = clamped;
        lbl_md_zoom.Text = $"{clamped:F0}%";
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => SetZoom(fdsv_markdown.Zoom + 15);
    private void OnZoomOutClick(object sender, RoutedEventArgs e) => SetZoom(fdsv_markdown.Zoom - 15);
    private void OnZoomResetClick(object sender, RoutedEventArgs e) => SetZoom(100);

    private void OnViewerPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            SetZoom(fdsv_markdown.Zoom + (e.Delta > 0 ? 10 : -10));
            e.Handled = true;
        }
    }

    private void OnViewerPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _flowScrollViewer ??= FindVisualChild<ScrollViewer>(fdsv_markdown);
            if (_flowScrollViewer is not null)
            {
                _isPanning = true;
                _panStart = e.GetPosition(fdsv_markdown);
                _panStartH = _flowScrollViewer.HorizontalOffset;
                _panStartV = _flowScrollViewer.VerticalOffset;
                fdsv_markdown.Cursor = Cursors.ScrollAll;
                fdsv_markdown.CaptureMouse();
                e.Handled = true;
            }
        }
    }

    private void OnViewerPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPanning || _flowScrollViewer is null) return;
        Point current = e.GetPosition(fdsv_markdown);
        _flowScrollViewer.ScrollToHorizontalOffset(_panStartH - (current.X - _panStart.X));
        _flowScrollViewer.ScrollToVerticalOffset(_panStartV - (current.Y - _panStart.Y));
    }

    private void OnViewerPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && _isPanning)
        {
            _isPanning = false;
            fdsv_markdown.ReleaseMouseCapture();
            fdsv_markdown.Cursor = Cursors.Arrow;
            e.Handled = true;
        }
    }

    private void OnViewerPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        _lastInteractedBlock = FindTopLevelBlock(e.OriginalSource);
    }

    private void OnViewerPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var block = FindTopLevelBlock(e.OriginalSource);
        if (block is not null)
        {
            _lastInteractedBlock = block;
        }

        if (!ClickToCopyEnabled || _clipboard is null) return;
        if (!string.IsNullOrEmpty(fdsv_markdown.Selection?.Text)) return;

        if (block?.Tag is BlockSectionInfo info && !string.IsNullOrEmpty(info.SectionText))
        {
            _clipboard.SetText(info.SectionText);
            StatusChanged?.Invoke(this, $"Copied Markdown section ({info.SectionText.Length:N0} chars)");
        }
    }

    private void OnViewerPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.H && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ToggleHighlightActiveBlock();
            e.Handled = true;
        }
    }

    private void OnToggleHighlightSectionClick(object sender, RoutedEventArgs e) => ToggleHighlightActiveBlock();

    private void ToggleHighlightActiveBlock()
    {
        var target = _lastInteractedBlock ?? FindTopLevelBlock(fdsv_markdown.Selection?.Start?.Parent);
        if (target?.Tag is not BlockSectionInfo info)
        {
            StatusChanged?.Invoke(this, "Click a Markdown section first to highlight it");
            return;
        }

        string selectedHex = HighlightBrushHelper.GetSelectedColorHex(cmb_md_highlight_color);
        if (_highlightedBlocks.TryGetValue(info.BlockIndex, out string? existing) &&
            string.Equals(existing, selectedHex, StringComparison.OrdinalIgnoreCase))
        {
            _highlightedBlocks.Remove(info.BlockIndex);
            StatusChanged?.Invoke(this, "Removed section highlight");
        }
        else
        {
            _highlightedBlocks[info.BlockIndex] = selectedHex;
            StatusChanged?.Invoke(this, $"Highlighted Markdown section ({Domain.PinnedFileHighlightPalette.GetDisplayName(selectedHex)})");
        }

        ApplyBlockHighlightVisual(target, info.BlockIndex, info.IsCodeOrQuote);
        SaveHighlights();
    }

    private void OnCopyContextSectionClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null) return;
        if (_lastInteractedBlock?.Tag is BlockSectionInfo info && !string.IsNullOrEmpty(info.SectionText))
        {
            _clipboard.SetText(info.SectionText);
            StatusChanged?.Invoke(this, $"Copied Markdown section ({info.SectionText.Length:N0} chars)");
        }
    }

    private void OnClearHighlightsClick(object sender, RoutedEventArgs e)
    {
        _highlightedBlocks.Clear();
        if (fdsv_markdown.Document is not null)
        {
            foreach (var block in fdsv_markdown.Document.Blocks)
            {
                if (block.Tag is BlockSectionInfo info)
                {
                    ApplyBlockHighlightVisual(block, info.BlockIndex, info.IsCodeOrQuote);
                }
            }
        }
        SaveHighlights();
        StatusChanged?.Invoke(this, "Cleared Markdown section highlights");
    }

    private Block? FindTopLevelBlock(object? source)
    {
        if (source is not DependencyObject dep || fdsv_markdown.Document is null) return null;

        DependencyObject? current = dep;
        Block? lastBlock = null;
        while (current is not null && current != fdsv_markdown.Document)
        {
            if (current is Block b && fdsv_markdown.Document.Blocks.Contains(b))
            {
                lastBlock = b;
                break;
            }
            current = LogicalTreeHelper.GetParent(current);
        }
        return lastBlock;
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match) return match;
            var nested = FindVisualChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private async void OnShowRenderedClick(object sender, RoutedEventArgs e)
    {
        if (!_isRenderedBuilt)
        {
            await BuildRenderedViewAsync();
        }
        ShowRenderedMode();
    }

    private void OnShowRawClick(object sender, RoutedEventArgs e) => ShowRawMode();

    private void ShowRenderedMode()
    {
        col_md_editor.Width = new GridLength(0);
        col_md_splitter.Width = new GridLength(0);
        col_md_preview.Width = new GridLength(1, GridUnitType.Star);
        splitter_md_live.Visibility = Visibility.Collapsed;
        fdsv_markdown.Visibility = Visibility.Visible;
        ctrl_md_raw.Visibility = Visibility.Collapsed;
        btn_md_mode_rendered.Style = (Style)FindResource("sc_btn_primary");
        btn_md_mode_raw.Style = (Style)FindResource("sc_btn");
    }

    private void ShowRawMode()
    {
        col_md_editor.Width = new GridLength(1, GridUnitType.Star);
        col_md_splitter.Width = new GridLength(0);
        col_md_preview.Width = new GridLength(0);
        splitter_md_live.Visibility = Visibility.Collapsed;
        fdsv_markdown.Visibility = Visibility.Collapsed;
        ctrl_md_raw.Visibility = Visibility.Visible;
        btn_md_mode_raw.Style = (Style)FindResource("sc_btn_primary");
        btn_md_mode_rendered.Style = (Style)FindResource("sc_btn");
    }

    private async void OnCopyFullClick(object sender, RoutedEventArgs e)
    {
        if (_source is null || _clipboard is null) return;
        string full = await _source.GetFullTextAsync();
        _clipboard.SetText(full);
        StatusChanged?.Invoke(this, $"Copied full Markdown ({_source.LineCount:N0} lines)");
    }

    private void OnCopySelectedClick(object sender, RoutedEventArgs e)
    {
        if (_clipboard is null) return;

        if (fdsv_markdown.Visibility == Visibility.Visible)
        {
            string selected = fdsv_markdown.Selection?.Text ?? string.Empty;
            if (string.IsNullOrEmpty(selected))
            {
                StatusChanged?.Invoke(this, "No text selected in Markdown preview");
                return;
            }
            _clipboard.SetText(selected);
            StatusChanged?.Invoke(this, $"Copied {selected.Length:N0} character(s) from Markdown");
        }
        else
        {
            ApplicationCommands.Copy.Execute(null, ctrl_md_raw);
        }
    }

    private void OnSelectAllClick(object sender, RoutedEventArgs e)
    {
        if (fdsv_markdown.Visibility == Visibility.Visible)
        {
            ApplicationCommands.SelectAll.Execute(null, fdsv_markdown);
        }
    }
}
