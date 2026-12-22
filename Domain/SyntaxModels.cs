namespace TinyFileViewer.Domain;

/// <summary>
/// Semantic token categories used for code syntax highlighting.
/// </summary>
public enum SyntaxTokenKind
{
    Plain = 0,
    Keyword = 1,
    Type = 2,
    String = 3,
    Comment = 4,
    Number = 5,
    Operator = 6,
    Punctuation = 7,
    Preprocessor = 8,
    Tag = 9,
    Attribute = 10,
    Function = 11,
    Key = 12
}

/// <summary>
/// Lexer strategy for a language family.
/// </summary>
public enum SyntaxLexerMode
{
    Standard = 0,
    Json = 1,
    Markup = 2,
    Yaml = 3,
    Ini = 4
}

/// <summary>
/// Represents a single highlighted span within a line of code.
/// </summary>
public readonly record struct SyntaxToken(int Start, int Length, SyntaxTokenKind Kind);

/// <summary>
/// Multi-line lexer state carried across consecutive lines.
/// </summary>
public readonly record struct SyntaxLineState(bool InBlockComment)
{
    public static SyntaxLineState Initial => new(false);
}

/// <summary>
/// Table-driven language definition for syntax highlighting.
/// </summary>
public sealed record SyntaxLanguage(
    string Id,
    string DisplayName,
    IReadOnlyList<string> Extensions,
    SyntaxLexerMode LexerMode,
    string? LineComment,
    string? BlockCommentStart,
    string? BlockCommentEnd,
    bool CaseInsensitive,
    bool SupportPreprocessor,
    bool SupportBacktickString,
    bool SupportSingleQuoteString,
    IReadOnlySet<string> Keywords,
    IReadOnlySet<string> TypeKeywords);
