using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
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
/// Shared search match highlighting state passed to virtualized line presenters.
/// </summary>
public sealed class SearchHighlightContext
{
    public string Query { get; set; } = string.Empty;
    public IReadOnlyList<string>? Queries { get; set; }
    public StringComparison Comparison { get; set; } = StringComparison.OrdinalIgnoreCase;
    public int ActiveLineNumber { get; set; }
    public int ActiveMatchStart { get; set; } = -1;
    public int Revision { get; set; }
}

/// <summary>
/// TextBlock that renders a single line of code with syntax-colored and search-highlighted Inlines.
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

    public static readonly DependencyProperty SearchContextProperty = DependencyProperty.Register(
        nameof(SearchContext),
        typeof(SearchHighlightContext),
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

    public SearchHighlightContext? SearchContext
    {
        get => (SearchHighlightContext?)GetValue(SearchContextProperty);
        set => SetValue(SearchContextProperty, value);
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
        var searchCtx = SearchContext;

        bool hasSyntax = ctx is not null && ctx.Language.Id != ctx.Highlighter.PlainLanguage.Id;
        IReadOnlyList<string>? effectiveQueries = searchCtx?.Queries is { Count: > 0 }
            ? searchCtx.Queries
            : !string.IsNullOrEmpty(searchCtx?.Query) ? [searchCtx.Query] : null;
        bool hasSearch = effectiveQueries is not null;

        if ((!hasSyntax && !hasSearch) || string.IsNullOrEmpty(text))
        {
            Inlines.Clear();
            Text = text;
            return;
        }

        IReadOnlyList<TextMatchSpan>? matches = hasSearch
            ? TextSearchService.FindMatchesInLine(text, effectiveQueries, searchCtx!.Comparison)
            : null;

        if (!hasSyntax && (matches is null || matches.Count == 0))
        {
            Inlines.Clear();
            Text = text;
            return;
        }

        IReadOnlyList<SyntaxToken>? tokens = null;
        if (hasSyntax)
        {
            SyntaxLineState startState = ctx!.GetLineStartState?.Invoke(LineNumber) ?? SyntaxLineState.Initial;
            tokens = ctx.Highlighter.TokenizeLine(text, ctx.Language, startState, out _);
        }

        int? activeMatchStart = hasSearch && searchCtx!.ActiveLineNumber == LineNumber && searchCtx.ActiveMatchStart >= 0
            ? searchCtx.ActiveMatchStart
            : null;

        IReadOnlyList<StyledTextSegment> segments = TextSearchService.SplitTokensWithMatches(
            text.Length,
            tokens,
            matches,
            activeMatchStart);

        Text = null;
        Inlines.Clear();

        Brush defaultBrush = ResolveBrush(SyntaxTokenKind.Plain);
        Brush? matchBgBrush = hasSearch ? TryFindResource("SearchMatchBgBrush") as Brush : null;
        Brush? currentMatchBgBrush = hasSearch ? TryFindResource("SearchCurrentMatchBgBrush") as Brush : null;
        Brush? currentMatchFgBrush = hasSearch ? TryFindResource("SearchCurrentMatchFgBrush") as Brush : null;

        foreach (var seg in segments)
        {
            if (seg.Length <= 0 || seg.Start + seg.Length > text.Length) continue;
            string slice = text.Substring(seg.Start, seg.Length);
            var run = new Run(slice)
            {
                Foreground = seg.IsCurrentMatch && currentMatchFgBrush is not null
                    ? currentMatchFgBrush
                    : (seg.Kind == SyntaxTokenKind.Plain ? defaultBrush : ResolveBrush(seg.Kind))
            };

            if (seg.IsCurrentMatch && currentMatchBgBrush is not null)
            {
                run.Background = currentMatchBgBrush;
            }
            else if (seg.IsMatch && matchBgBrush is not null)
            {
                run.Background = matchBgBrush;
            }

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
