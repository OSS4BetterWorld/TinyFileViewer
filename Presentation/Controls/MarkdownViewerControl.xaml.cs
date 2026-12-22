using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class MarkdownViewerControl : UserControl
{
    private const long LargeMarkdownThresholdBytes = 2 * 1024 * 1024; // 2 MB

    private ILineIndexedFileSource? _source;
    private IMarkdownParser? _parser;
    private IClipboardService? _clipboard;
    private bool _isRenderedBuilt;

    public event EventHandler<string>? StatusChanged;

    public MarkdownViewerControl()
    {
        InitializeComponent();
        ctrl_md_raw.StatusChanged += (_, msg) => StatusChanged?.Invoke(this, msg);
    }

    public async Task LoadSourceAsync(
        ILineIndexedFileSource source,
        IMarkdownParser parser,
        IClipboardService clipboard)
    {
        _source = source;
        _parser = parser;
        _clipboard = clipboard;
        _isRenderedBuilt = false;

        ctrl_md_raw.LoadSource(source, clipboard);

        if (source.SizeBytes > LargeMarkdownThresholdBytes)
        {
            ShowRawMode();
            StatusChanged?.Invoke(this, $"Large Markdown ({source.SizeBytes / 1024.0 / 1024.0:F1} MB): opened in Virtualized Raw mode. Click 'Rendered' to render.");
            return;
        }

        await BuildRenderedViewAsync();
        ShowRenderedMode();
    }

    public void RefreshTheme()
    {
        if (_isRenderedBuilt)
        {
            _ = BuildRenderedViewAsync();
        }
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

        foreach (var block in docModel.Blocks)
        {
            flow.Blocks.Add(ConvertBlock(block));
        }

        return flow;
    }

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
        fdsv_markdown.Visibility = Visibility.Visible;
        ctrl_md_raw.Visibility = Visibility.Collapsed;
        btn_md_mode_rendered.Style = (Style)FindResource("sc_btn_primary");
        btn_md_mode_raw.Style = (Style)FindResource("sc_btn");
    }

    private void ShowRawMode()
    {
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
