namespace TinyFileViewer.Domain;

public sealed record DocxRun(
    string Text,
    bool IsBold = false,
    bool IsItalic = false,
    bool IsUnderline = false,
    bool IsStrikethrough = false,
    bool IsMonospace = false,
    string? HyperlinkUrl = null);

public abstract record DocxBlock;

public sealed record DocxParagraphBlock(
    IReadOnlyList<DocxRun> Runs,
    int HeadingLevel = 0,
    bool IsListItem = false) : DocxBlock;

public sealed record DocxTableBlock(
    IReadOnlyList<IReadOnlyList<IReadOnlyList<DocxParagraphBlock>>> Rows) : DocxBlock;

public sealed record DocxDocumentData(
    string FilePath,
    IReadOnlyList<DocxBlock> Blocks,
    int ParagraphCount,
    int WordCount);
