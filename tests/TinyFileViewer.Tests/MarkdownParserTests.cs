using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Parsing;

namespace TinyFileViewer.Tests;

public class MarkdownParserTests
{
    [Fact]
    public void Parse_SupportsHeadingsCodeListsQuotesTablesAndInlines()
    {
        string md = """
            # Title **Bold**

            A paragraph with *italic*, `code`, and [link](https://example.com).

            > Quoted line

            - Item 1
            - Item 2

            ```csharp
            var x = 42;
            ```

            | ColA | ColB |
            | --- | --- |
            | 1 | 2 |

            ---
            """;

        var parser = new SimpleMarkdownParser();
        var doc = parser.Parse(md);

        Assert.Contains(doc.Blocks, b => b is HeadingBlock { Level: 1 });
        Assert.Contains(doc.Blocks, b => b is ParagraphBlock);
        Assert.Contains(doc.Blocks, b => b is BlockquoteBlock);
        Assert.Contains(doc.Blocks, b => b is ListBlock { IsOrdered: false, Items.Count: 2 });
        Assert.Contains(doc.Blocks, b => b is CodeBlock { Language: "csharp" });
        Assert.Contains(doc.Blocks, b => b is TableBlock { Headers.Count: 2, Rows.Count: 1 });
        Assert.Contains(doc.Blocks, b => b is HorizontalRuleBlock);

        var para = doc.Blocks.OfType<ParagraphBlock>().First();
        Assert.Contains(para.Inlines, i => i is ItalicRun { Text: "italic" });
        Assert.Contains(para.Inlines, i => i is CodeRun { Text: "code" });
        Assert.Contains(para.Inlines, i => i is LinkRun { Text: "link", Url: "https://example.com" });
    }
}
