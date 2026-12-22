using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Controls;

/// <summary>
/// Shared syntax highlighting state passed to virtualized line presenters.
/// </summary>
public sealed class SyntaxHighlightContext
{
    public required ISyntaxHighlighter Highlighter { get; init; }
    public required SyntaxLanguage Language { get; set; }
    public Func<int, SyntaxLineState>? GetLineStartState { get; set; }
    public int Revision { get; set; }
}

/// <summary>
/// TextBlock that renders a single line of code with syntax-colored Inlines.
/// </summary>
public sealed class SyntaxHighlightedLineTextBlock : TextBlock
{
    public static readonly DependencyProperty LineTextProperty = DependencyProperty.Register(
        nameof(LineText),
        typeof(string),
        typeof(SyntaxHighlightedLineTextBlock),
        new PropertyMetadata(string.Empty, OnRenderPropertyChanged));

    public static readonly DependencyProperty LineNumberProperty = DependencyProperty.Register(
        nameof(LineNumber),
        typeof(int),
        typeof(SyntaxHighlightedLineTextBlock),
        new PropertyMetadata(0, OnRenderPropertyChanged));

    public static readonly DependencyProperty HighlightContextProperty = DependencyProperty.Register(
        nameof(HighlightContext),
        typeof(SyntaxHighlightContext),
        typeof(SyntaxHighlightedLineTextBlock),
        new PropertyMetadata(null, OnRenderPropertyChanged));

    public string LineText
    {
        get => (string)GetValue(LineTextProperty);
        set => SetValue(LineTextProperty, value);
    }

    public int LineNumber
    {
        get => (int)GetValue(LineNumberProperty);
        set => SetValue(LineNumberProperty, value);
    }

    public SyntaxHighlightContext? HighlightContext
    {
        get => (SyntaxHighlightContext?)GetValue(HighlightContextProperty);
        set => SetValue(HighlightContextProperty, value);
    }

    private static void OnRenderPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SyntaxHighlightedLineTextBlock tb)
        {
            tb.RenderTokens();
        }
    }

    public void RenderTokens()
    {
        string text = LineText ?? string.Empty;
        var ctx = HighlightContext;

        if (ctx is null || ctx.Language.Id == ctx.Highlighter.PlainLanguage.Id || string.IsNullOrEmpty(text))
        {
            Inlines.Clear();
            Text = text;
            return;
        }

        SyntaxLineState startState = ctx.GetLineStartState?.Invoke(LineNumber) ?? SyntaxLineState.Initial;
        IReadOnlyList<SyntaxToken> tokens = ctx.Highlighter.TokenizeLine(text, ctx.Language, startState, out _);

        Text = null;
        Inlines.Clear();

        Brush defaultBrush = ResolveBrush(SyntaxTokenKind.Plain);
        foreach (var token in tokens)
        {
            if (token.Length <= 0 || token.Start + token.Length > text.Length) continue;
            string slice = text.Substring(token.Start, token.Length);
            var run = new Run(slice)
            {
                Foreground = token.Kind == SyntaxTokenKind.Plain ? defaultBrush : ResolveBrush(token.Kind)
            };
            Inlines.Add(run);
        }
    }

    private Brush ResolveBrush(SyntaxTokenKind kind)
    {
        string resourceKey = kind switch
        {
            SyntaxTokenKind.Keyword => "SyntaxKeywordBrush",
            SyntaxTokenKind.Type => "SyntaxTypeBrush",
            SyntaxTokenKind.String => "SyntaxStringBrush",
            SyntaxTokenKind.Comment => "SyntaxCommentBrush",
            SyntaxTokenKind.Number => "SyntaxNumberBrush",
            SyntaxTokenKind.Operator => "SyntaxOperatorBrush",
            SyntaxTokenKind.Preprocessor => "SyntaxPreprocessorBrush",
            SyntaxTokenKind.Tag => "SyntaxTagBrush",
            SyntaxTokenKind.Attribute => "SyntaxAttributeBrush",
            SyntaxTokenKind.Function => "SyntaxFunctionBrush",
            SyntaxTokenKind.Key => "SyntaxKeyBrush",
            _ => "TextPrimaryBrush"
        };

        return (TryFindResource(resourceKey) as Brush)
            ?? (TryFindResource("TextPrimaryBrush") as Brush)
            ?? Brushes.White;
    }
}
