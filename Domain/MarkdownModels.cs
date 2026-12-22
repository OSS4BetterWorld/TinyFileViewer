namespace TinyFileViewer.Domain;

/// <summary>
/// Root AST node for a parsed Markdown document.
/// </summary>
public sealed record MarkdownDocument(IReadOnlyList<MarkdownBlock> Blocks);

public abstract record MarkdownBlock;

public sealed record HeadingBlock(int Level, IReadOnlyList<MarkdownInline> Inlines) : MarkdownBlock;
public sealed record ParagraphBlock(IReadOnlyList<MarkdownInline> Inlines) : MarkdownBlock;
public sealed record CodeBlock(string Language, string Code) : MarkdownBlock;
public sealed record BlockquoteBlock(IReadOnlyList<MarkdownInline> Inlines) : MarkdownBlock;
public sealed record ListBlock(bool IsOrdered, IReadOnlyList<IReadOnlyList<MarkdownInline>> Items) : MarkdownBlock;
public sealed record TableBlock(
    IReadOnlyList<IReadOnlyList<MarkdownInline>> Headers,
    IReadOnlyList<IReadOnlyList<IReadOnlyList<MarkdownInline>>> Rows) : MarkdownBlock;
public sealed record HorizontalRuleBlock() : MarkdownBlock;

public abstract record MarkdownInline;

public sealed record TextRun(string Text) : MarkdownInline;
public sealed record BoldRun(string Text) : MarkdownInline;
public sealed record ItalicRun(string Text) : MarkdownInline;
public sealed record CodeRun(string Text) : MarkdownInline;
public sealed record LinkRun(string Text, string Url) : MarkdownInline;
