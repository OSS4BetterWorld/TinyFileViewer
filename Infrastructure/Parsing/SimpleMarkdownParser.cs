using System.Text;
using System.Text.RegularExpressions;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Parsing;

/// <summary>
/// Lightweight zero-dependency Markdown parser supporting headings, code blocks,
/// blockquotes, ordered/unordered lists, pipe tables, horizontal rules, and inline styles.
/// </summary>
public sealed partial class SimpleMarkdownParser : IMarkdownParser
{
    [GeneratedRegex(@"^#{1,6}\s+(.+)$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^(\s*[-*_]\s*){3,}$")]
    private static partial Regex HrRegex();

    [GeneratedRegex(@"^[-*+]\s+(.+)$")]
    private static partial Regex UnorderedListRegex();

    [GeneratedRegex(@"^\d+\.\s+(.+)$")]
    private static partial Regex OrderedListRegex();

    [GeneratedRegex(@"^\|(.+)\|$")]
    private static partial Regex TableRowRegex();

    [GeneratedRegex(@"^\|[\s:\-\|]+\|$")]
    private static partial Regex TableSeparatorRegex();

    public MarkdownDocument Parse(string markdown)
    {
        using var span = ViewerTelemetry.StartSpan("SimpleMarkdownParser.Parse");
        if (string.IsNullOrEmpty(markdown))
        {
            return new MarkdownDocument(Array.Empty<MarkdownBlock>());
        }

        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var blocks = new List<MarkdownBlock>();
        int i = 0;

        while (i < lines.Length)
        {
            string line = lines[i];
            string trimmed = line.Trim();

            if (string.IsNullOrWhiteSpace(trimmed))
            {
                i++;
                continue;
            }

            // Fenced code block
            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                string lang = trimmed.Length > 3 ? trimmed[3..].Trim() : string.Empty;
                var codeSb = new StringBuilder();
                i++;
                while (i < lines.Length && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal))
                {
                    if (codeSb.Length > 0) codeSb.AppendLine();
                    codeSb.Append(lines[i]);
                    i++;
                }
                i++; // skip closing fence
                blocks.Add(new CodeBlock(lang, codeSb.ToString()));
                continue;
            }

            // Horizontal rule
            if (HrRegex().IsMatch(trimmed))
            {
                blocks.Add(new HorizontalRuleBlock());
                i++;
                continue;
            }

            // Heading
            var headingMatch = HeadingRegex().Match(trimmed);
            if (headingMatch.Success)
            {
                int level = 0;
                while (level < trimmed.Length && trimmed[level] == '#') level++;
                blocks.Add(new HeadingBlock(level, ParseInlines(headingMatch.Groups[1].Value.Trim())));
                i++;
                continue;
            }

            // Blockquote
            if (trimmed.StartsWith('>'))
            {
                var quoteLines = new List<string>();
                while (i < lines.Length && lines[i].Trim().StartsWith('>'))
                {
                    quoteLines.Add(lines[i].Trim().TrimStart('>').TrimStart());
                    i++;
                }
                blocks.Add(new BlockquoteBlock(ParseInlines(string.Join(" ", quoteLines))));
                continue;
            }

            // Pipe table
            if (TableRowRegex().IsMatch(trimmed) && i + 1 < lines.Length && TableSeparatorRegex().IsMatch(lines[i + 1].Trim()))
            {
                var headers = SplitTableCells(trimmed).Select(ParseInlines).ToList();
                i += 2; // skip header and separator
                var rows = new List<IReadOnlyList<IReadOnlyList<MarkdownInline>>>();
                while (i < lines.Length && TableRowRegex().IsMatch(lines[i].Trim()))
                {
                    rows.Add(SplitTableCells(lines[i].Trim()).Select(ParseInlines).ToList());
                    i++;
                }
                blocks.Add(new TableBlock(headers, rows));
                continue;
            }

            // Unordered list
            if (UnorderedListRegex().IsMatch(trimmed))
            {
                var items = new List<IReadOnlyList<MarkdownInline>>();
                while (i < lines.Length)
                {
                    var m = UnorderedListRegex().Match(lines[i].Trim());
                    if (!m.Success) break;
                    items.Add(ParseInlines(m.Groups[1].Value));
                    i++;
                }
                blocks.Add(new ListBlock(false, items));
                continue;
            }

            // Ordered list
            if (OrderedListRegex().IsMatch(trimmed))
            {
                var items = new List<IReadOnlyList<MarkdownInline>>();
                while (i < lines.Length)
                {
                    var m = OrderedListRegex().Match(lines[i].Trim());
                    if (!m.Success) break;
                    items.Add(ParseInlines(m.Groups[1].Value));
                    i++;
                }
                blocks.Add(new ListBlock(true, items));
                continue;
            }

            // Paragraph
            var paraLines = new List<string>();
            while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i])
                && !lines[i].Trim().StartsWith('#')
                && !lines[i].Trim().StartsWith("```", StringComparison.Ordinal)
                && !lines[i].Trim().StartsWith('>')
                && !UnorderedListRegex().IsMatch(lines[i].Trim())
                && !OrderedListRegex().IsMatch(lines[i].Trim())
                && !HrRegex().IsMatch(lines[i].Trim()))
            {
                paraLines.Add(lines[i].Trim());
                i++;
            }
            blocks.Add(new ParagraphBlock(ParseInlines(string.Join(" ", paraLines))));
        }

        return new MarkdownDocument(blocks);
    }

    public static IReadOnlyList<MarkdownInline> ParseInlines(string text)
    {
        var runs = new List<MarkdownInline>();
        if (string.IsNullOrEmpty(text))
        {
            return runs;
        }

        int i = 0;
        var plain = new StringBuilder();

        void FlushPlain()
        {
            if (plain.Length > 0)
            {
                runs.Add(new TextRun(plain.ToString()));
                plain.Clear();
            }
        }

        while (i < text.Length)
        {
            // Inline code `...`
            if (text[i] == '`')
            {
                int close = text.IndexOf('`', i + 1);
                if (close > i)
                {
                    FlushPlain();
                    runs.Add(new CodeRun(text[(i + 1)..close]));
                    i = close + 1;
                    continue;
                }
            }

            // Bold **...**
            if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
            {
                int close = text.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (close > i)
                {
                    FlushPlain();
                    runs.Add(new BoldRun(text[(i + 2)..close]));
                    i = close + 2;
                    continue;
                }
            }

            // Italic *...*
            if (text[i] == '*')
            {
                int close = text.IndexOf('*', i + 1);
                if (close > i)
                {
                    FlushPlain();
                    runs.Add(new ItalicRun(text[(i + 1)..close]));
                    i = close + 1;
                    continue;
                }
            }

            // Link [text](url)
            if (text[i] == '[')
            {
                int closeBracket = text.IndexOf(']', i + 1);
                if (closeBracket > i && closeBracket + 1 < text.Length && text[closeBracket + 1] == '(')
                {
                    int closeParen = text.IndexOf(')', closeBracket + 2);
                    if (closeParen > closeBracket + 1)
                    {
                        FlushPlain();
                        string linkText = text[(i + 1)..closeBracket];
                        string url = text[(closeBracket + 2)..closeParen];
                        runs.Add(new LinkRun(linkText, url));
                        i = closeParen + 1;
                        continue;
                    }
                }
            }

            plain.Append(text[i]);
            i++;
        }

        FlushPlain();
        return runs;
    }

    private static IReadOnlyList<string> SplitTableCells(string row)
    {
        string inner = row.Trim().Trim('|');
        return inner.Split('|').Select(c => c.Trim()).ToList();
    }
}
