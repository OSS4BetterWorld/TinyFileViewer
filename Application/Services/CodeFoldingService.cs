using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Pure service that detects collapsible sections for YAML, JSON, and code files,
/// and computes visible 1-based line numbers when folding is combined with optional search filtering.
/// </summary>
public static class CodeFoldingService
{
    public const int DefaultMaxScanLines = 50_000;

    private static readonly HashSet<string> HtmlVoidTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "br", "col", "embed", "hr", "img", "input",
        "link", "meta", "param", "source", "track", "wbr"
    };

    public static FoldingStrategy GetStrategyForLanguage(string? languageId)
    {
        if (string.IsNullOrWhiteSpace(languageId)) return FoldingStrategy.None;

        return languageId.Trim().ToLowerInvariant() switch
        {
            "yaml" or "yml" or "python" or "py" => FoldingStrategy.Indentation,
            "json" or "csharp" or "cs" or "javascript" or "js" or "typescript" or "ts"
                or "css" or "powershell" or "go" or "rust" or "cpp" or "c" or "java"
                or "bash" or "sh" => FoldingStrategy.Braces,
            "xml" or "html" => FoldingStrategy.XmlTags,
            _ => FoldingStrategy.None
        };
    }

    public static IReadOnlyList<FoldableRegion> DetectRegions(
        ILineIndexedFileSource source,
        string? languageId,
        int maxScanLines = DefaultMaxScanLines)
    {
        ArgumentNullException.ThrowIfNull(source);
        FoldingStrategy strategy = GetStrategyForLanguage(languageId);
        if (strategy == FoldingStrategy.None || source.LineCount < 2 || source.LineCount > maxScanLines)
        {
            return [];
        }

        var lines = new string[source.LineCount];
        for (int i = 0; i < source.LineCount; i++)
        {
            lines[i] = source.GetLine(i + 1).Text;
        }

        return DetectRegions(lines, strategy);
    }

    public static IReadOnlyList<FoldableRegion> DetectRegions(
        IReadOnlyList<string> lines,
        FoldingStrategy strategy)
    {
        if (strategy == FoldingStrategy.None || lines.Count < 2)
        {
            return [];
        }

        return strategy switch
        {
            FoldingStrategy.Braces => DetectBraceRegions(lines),
            FoldingStrategy.Indentation => DetectIndentationRegions(lines),
            FoldingStrategy.XmlTags => DetectXmlRegions(lines),
            _ => []
        };
    }

    /// <summary>
    /// Computes visible 1-based line numbers by hiding interiors of collapsed regions,
    /// optionally intersected with a base search filter array (also sorted 1-based line numbers).
    /// Returns null when no filtering or collapsing is active (all lines visible).
    /// </summary>
    public static int[]? ComputeVisibleLineNumbers(
        int lineCount,
        IReadOnlyList<FoldableRegion> regions,
        IReadOnlySet<int> collapsedStartLines,
        int[]? baseFilterLineNumbers = null)
    {
        if (lineCount <= 0)
        {
            return [];
        }

        if (collapsedStartLines.Count == 0 || regions.Count == 0)
        {
            return baseFilterLineNumbers;
        }

        var hidden = new bool[lineCount + 1];
        bool anyHidden = false;

        foreach (var region in regions)
        {
            if (!collapsedStartLines.Contains(region.StartLine)) continue;
            if (region.EndLine <= region.StartLine) continue;

            int start = Math.Max(1, region.StartLine + 1);
            int end = Math.Min(lineCount, region.EndLine);
            for (int line = start; line <= end; line++)
            {
                if (!hidden[line])
                {
                    hidden[line] = true;
                    anyHidden = true;
                }
            }
        }

        if (!anyHidden)
        {
            return baseFilterLineNumbers;
        }

        if (baseFilterLineNumbers is not null)
        {
            var filtered = new List<int>(baseFilterLineNumbers.Length);
            foreach (int lineNum in baseFilterLineNumbers)
            {
                if (lineNum >= 1 && lineNum <= lineCount && !hidden[lineNum])
                {
                    filtered.Add(lineNum);
                }
            }
            return [.. filtered];
        }

        var visible = new List<int>(lineCount);
        for (int line = 1; line <= lineCount; line++)
        {
            if (!hidden[line])
            {
                visible.Add(line);
            }
        }
        return [.. visible];
    }

    private static List<FoldableRegion> DetectBraceRegions(IReadOnlyList<string> lines)
    {
        var regions = new List<FoldableRegion>();
        var stack = new Stack<(char Opener, int LineNumber, int Indent)>();

        bool inBlockComment = false;

        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            int lineNumber = i + 1;
            int indent = GetIndentWidth(line);

            bool inDoubleQuote = false;
            bool inSingleQuote = false;

            for (int j = 0; j < line.Length; j++)
            {
                char c = line[j];
                char next = j + 1 < line.Length ? line[j + 1] : '\0';

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        j++;
                    }
                    continue;
                }

                if (inDoubleQuote)
                {
                    if (c == '\\') { j++; continue; }
                    if (c == '"') inDoubleQuote = false;
                    continue;
                }

                if (inSingleQuote)
                {
                    if (c == '\\') { j++; continue; }
                    if (c == '\'') inSingleQuote = false;
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    break; // rest of line is comment
                }
                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    j++;
                    continue;
                }
                if (c == '"')
                {
                    inDoubleQuote = true;
                    continue;
                }
                if (c == '\'')
                {
                    inSingleQuote = true;
                    continue;
                }

                if (c == '{' || c == '[')
                {
                    stack.Push((c, lineNumber, indent));
                }
                else if (c == '}' || c == ']')
                {
                    char expected = c == '}' ? '{' : '[';
                    if (stack.Count > 0 && stack.Peek().Opener == expected)
                    {
                        var open = stack.Pop();
                        if (lineNumber > open.LineNumber)
                        {
                            regions.Add(new FoldableRegion(open.LineNumber, lineNumber, open.Indent));
                        }
                    }
                }
            }
        }

        // Keep one primary (outermost / largest) region per StartLine so chevron behavior is unambiguous
        return NormalizeRegions(regions);
    }

    private static List<FoldableRegion> DetectIndentationRegions(IReadOnlyList<string> lines)
    {
        var regions = new List<FoldableRegion>();
        int count = lines.Count;

        // Precompute metadata for non-blank, non-comment lines
        var effective = new List<(int LineNumber, int Indent)>(count);
        for (int i = 0; i < count; i++)
        {
            string line = lines[i];
            int firstNonSpace = FirstNonWhitespaceIndex(line);
            if (firstNonSpace < 0) continue; // blank line
            if (line[firstNonSpace] == '#') continue; // comment line

            effective.Add((i + 1, ComputeColumnIndent(line, firstNonSpace)));
        }

        for (int e = 0; e < effective.Count - 1; e++)
        {
            var (lineNum, indent) = effective[e];
            var next = effective[e + 1];
            if (next.Indent <= indent) continue;

            // Find the last effective line belonging to this indented block
            int endLine = next.LineNumber;
            for (int k = e + 1; k < effective.Count; k++)
            {
                if (effective[k].Indent <= indent) break;
                endLine = effective[k].LineNumber;
            }

            if (endLine > lineNum)
            {
                regions.Add(new FoldableRegion(lineNum, endLine, indent));
            }
        }

        return NormalizeRegions(regions);
    }

    private static List<FoldableRegion> DetectXmlRegions(IReadOnlyList<string> lines)
    {
        var regions = new List<FoldableRegion>();
        var stack = new Stack<(string TagName, int LineNumber, int Indent)>();
        bool inComment = false;

        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            int lineNumber = i + 1;
            int indent = GetIndentWidth(line);

            int pos = 0;
            while (pos < line.Length)
            {
                if (inComment)
                {
                    int endComment = line.IndexOf("-->", pos, StringComparison.Ordinal);
                    if (endComment < 0) break;
                    inComment = false;
                    pos = endComment + 3;
                    continue;
                }

                int lt = line.IndexOf('<', pos);
                if (lt < 0) break;

                if (lt + 3 < line.Length && line.AsSpan(lt, 4).SequenceEqual("<!--"))
                {
                    inComment = true;
                    pos = lt + 4;
                    continue;
                }

                if (lt + 1 < line.Length && (line[lt + 1] == '?' || line[lt + 1] == '!'))
                {
                    int gtDecl = line.IndexOf('>', lt + 2);
                    if (gtDecl < 0) break;
                    pos = gtDecl + 1;
                    continue;
                }

                int gt = line.IndexOf('>', lt + 1);
                if (gt < 0) break;

                bool isClosing = lt + 1 < line.Length && line[lt + 1] == '/';
                bool isSelfClosing = gt > lt && line[gt - 1] == '/';

                int nameStart = isClosing ? lt + 2 : lt + 1;
                int nameEnd = nameStart;
                while (nameEnd < gt && (char.IsLetterOrDigit(line[nameEnd]) || line[nameEnd] is ':' or '_' or '-' or '.'))
                {
                    nameEnd++;
                }

                if (nameEnd > nameStart)
                {
                    string tagName = line[nameStart..nameEnd];
                    if (isClosing)
                    {
                        if (stack.Count > 0 && string.Equals(stack.Peek().TagName, tagName, StringComparison.OrdinalIgnoreCase))
                        {
                            var open = stack.Pop();
                            if (lineNumber > open.LineNumber)
                            {
                                regions.Add(new FoldableRegion(open.LineNumber, lineNumber, open.Indent));
                            }
                        }
                    }
                    else if (!isSelfClosing && !HtmlVoidTags.Contains(tagName))
                    {
                        stack.Push((tagName, lineNumber, indent));
                    }
                }

                pos = gt + 1;
            }
        }

        return NormalizeRegions(regions);
    }

    private static List<FoldableRegion> NormalizeRegions(List<FoldableRegion> raw)
    {
        if (raw.Count == 0) return raw;

        return raw
            .GroupBy(r => r.StartLine)
            .Select(g => g.OrderByDescending(r => r.EndLine).First())
            .OrderBy(r => r.StartLine)
            .ToList();
    }

    private static int FirstNonWhitespaceIndex(string line)
    {
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] != ' ' && line[i] != '\t') return i;
        }
        return -1;
    }

    private static int GetIndentWidth(string line)
    {
        int idx = FirstNonWhitespaceIndex(line);
        return idx < 0 ? 0 : ComputeColumnIndent(line, idx);
    }

    private static int ComputeColumnIndent(string line, int firstNonSpaceIndex)
    {
        int col = 0;
        for (int i = 0; i < firstNonSpaceIndex; i++)
        {
            col += line[i] == '\t' ? 4 : 1;
        }
        return col;
    }
}
