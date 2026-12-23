using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

public partial class DocxViewerControl : UserControl, IDocumentViewerControl
{
    private DocxDocumentData? _document;
    private IClipboardService? _clipboard;
    private double _zoom = 1.0;

    public bool ClickToCopyEnabled { get; set; }

    public event EventHandler<string>? StatusChanged;

    public DocxViewerControl()
    {
        InitializeComponent();
    }

    public void LoadDocument(DocxDocumentData document, IClipboardService clipboard)
    {
        _document = document;
        _clipboard = clipboard;
        RenderDocument();
        lbl_docx_info.Text = $"{document.WordCount:N0} words | {document.ParagraphCount:N0} paragraphs (Read-Only)";
        StatusChanged?.Invoke(this, $"Loaded DOCX ({document.WordCount:N0} words)");
    }

    public void RefreshTheme()
    {
        RenderDocument();
    }

    private void RenderDocument()
    {
        if (_document is null) return;

        var flowDoc = new FlowDocument
        {
            PagePadding = new Thickness(40, 28, 40, 36),
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14,
            LineHeight = 22
        };
        flowDoc.SetResourceReference(FlowDocument.ForegroundProperty, "TextPrimaryBrush");
        flowDoc.SetResourceReference(FlowDocument.BackgroundProperty, "BgPrimaryBrush");

        foreach (var block in _document.Blocks)
        {
            if (block is DocxParagraphBlock pBlock)
            {
                flowDoc.Blocks.Add(BuildParagraph(pBlock));
            }
            else if (block is DocxTableBlock tBlock)
            {
                flowDoc.Blocks.Add(BuildTable(tBlock));
            }
        }

        fdsv_docx.Document = flowDoc;
        fdsv_docx.Zoom = _zoom * 100.0;
    }

    private Paragraph BuildParagraph(DocxParagraphBlock pBlock)
    {
        var p = new Paragraph
        {
            Margin = pBlock.HeadingLevel > 0
                ? new Thickness(0, 14, 0, 6)
                : new Thickness(pBlock.IsListItem ? 20 : 0, 0, 0, 8)
        };

        if (pBlock.HeadingLevel > 0)
        {
            p.FontWeight = FontWeights.SemiBold;
            p.FontSize = pBlock.HeadingLevel switch
            {
                1 => 24,
                2 => 20,
                3 => 17,
                4 => 15.5,
                _ => 14.5
            };
        }

        if (pBlock.IsListItem)
        {
            p.Inlines.Add(new Run("• ") { FontWeight = FontWeights.Bold });
        }

        if (pBlock.Runs.Count == 0)
        {
            p.Inlines.Add(new Run(string.Empty));
            return p;
        }

        foreach (var runModel in pBlock.Runs)
        {
            var run = new Run(runModel.Text);
            if (runModel.IsBold) run.FontWeight = FontWeights.Bold;
            if (runModel.IsItalic) run.FontStyle = FontStyles.Italic;
            if (runModel.IsMonospace) run.FontFamily = new FontFamily("Consolas");

            if (runModel.IsUnderline && runModel.IsStrikethrough)
            {
                var dec = new TextDecorationCollection();
                dec.Add(TextDecorations.Underline);
                dec.Add(TextDecorations.Strikethrough);
                run.TextDecorations = dec;
            }
            else if (runModel.IsUnderline)
            {
                run.TextDecorations = TextDecorations.Underline;
            }
            else if (runModel.IsStrikethrough)
            {
                run.TextDecorations = TextDecorations.Strikethrough;
            }

            if (!string.IsNullOrWhiteSpace(runModel.HyperlinkUrl))
            {
                var link = new Hyperlink(run)
                {
                    ToolTip = runModel.HyperlinkUrl
                };
                link.SetResourceReference(Hyperlink.ForegroundProperty, "AccentHoverBrush");
                string url = runModel.HyperlinkUrl;
                link.Click += (_, _) => TryOpenUrl(url);
                p.Inlines.Add(link);
            }
            else
            {
                p.Inlines.Add(run);
            }
        }

        return p;
    }

    private Table BuildTable(DocxTableBlock tBlock)
    {
        var table = new Table
        {
            CellSpacing = 0,
            Margin = new Thickness(0, 6, 0, 14),
            BorderThickness = new Thickness(1)
        };
        table.SetResourceReference(Table.BorderBrushProperty, "BorderSubtleBrush");

        int maxCols = tBlock.Rows.Count > 0 ? tBlock.Rows.Max(r => r.Count) : 0;
        for (int c = 0; c < maxCols; c++)
        {
            table.Columns.Add(new TableColumn());
        }

        var rowGroup = new TableRowGroup();
        for (int rIdx = 0; rIdx < tBlock.Rows.Count; rIdx++)
        {
            var tRow = new TableRow();
            if (rIdx == 0)
            {
                tRow.SetResourceReference(TableRow.BackgroundProperty, "BgSecondaryBrush");
            }

            foreach (var cellParagraphs in tBlock.Rows[rIdx])
            {
                var tCell = new TableCell
                {
                    Padding = new Thickness(8, 6, 8, 6),
                    BorderThickness = new Thickness(0.5)
                };
                tCell.SetResourceReference(TableCell.BorderBrushProperty, "BorderSubtleBrush");

                if (cellParagraphs.Count == 0)
                {
                    tCell.Blocks.Add(new Paragraph());
                }
                else
                {
                    foreach (var cp in cellParagraphs)
                    {
                        var p = BuildParagraph(cp);
                        p.Margin = new Thickness(0, 0, 0, 2);
                        tCell.Blocks.Add(p);
                    }
                }
                tRow.Cells.Add(tCell);
            }
            rowGroup.Rows.Add(tRow);
        }

        table.RowGroups.Add(rowGroup);
        return table;
    }

    private void TryOpenUrl(string url)
    {
        try
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeMailto))
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke(this, $"Could not open link: {ex.Message}");
        }
    }

    private void OnCopyAllClick(object sender, RoutedEventArgs e)
    {
        if (_document is null || _clipboard is null) return;

        var sb = new StringBuilder();
        foreach (var block in _document.Blocks)
        {
            if (block is DocxParagraphBlock p)
            {
                sb.AppendLine(string.Concat(p.Runs.Select(r => r.Text)));
            }
            else if (block is DocxTableBlock tbl)
            {
                foreach (var row in tbl.Rows)
                {
                    var cellTexts = row.Select(cell =>
                        string.Join(" ", cell.Select(cp => string.Concat(cp.Runs.Select(r => r.Text)))));
                    sb.AppendLine(string.Join("\t", cellTexts));
                }
            }
        }

        _clipboard.SetText(sb.ToString());
        StatusChanged?.Invoke(this, "Copied DOCX text to clipboard");
    }

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom - 0.1);

    private void OnZoomInClick(object sender, RoutedEventArgs e) => ApplyZoom(_zoom + 0.1);

    private void OnZoomResetClick(object sender, RoutedEventArgs e) => ApplyZoom(1.0);

    private void ApplyZoom(double targetZoom)
    {
        _zoom = Math.Clamp(targetZoom, 0.5, 2.5);
        fdsv_docx.Zoom = _zoom * 100.0;
        lbl_docx_zoom.Text = $"{Math.Round(_zoom * 100)}%";
    }

    private void OnViewerPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            e.Handled = true;
            ApplyZoom(_zoom + (e.Delta > 0 ? 0.1 : -0.1));
        }
    }
}
