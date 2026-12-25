using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using Xunit;

namespace TinyFileViewer.Tests;

public class CodeFoldingServiceTests
{
    [Theory]
    [InlineData("yaml", FoldingStrategy.Indentation)]
    [InlineData("yml", FoldingStrategy.Indentation)]
    [InlineData("python", FoldingStrategy.Indentation)]
    [InlineData("json", FoldingStrategy.Braces)]
    [InlineData("csharp", FoldingStrategy.Braces)]
    [InlineData("javascript", FoldingStrategy.Braces)]
    [InlineData("typescript", FoldingStrategy.Braces)]
    [InlineData("go", FoldingStrategy.Braces)]
    [InlineData("rust", FoldingStrategy.Braces)]
    [InlineData("xml", FoldingStrategy.XmlTags)]
    [InlineData("html", FoldingStrategy.XmlTags)]
    [InlineData("plain", FoldingStrategy.None)]
    public void GetStrategyForLanguage_MapsExpectedStrategy(string langId, FoldingStrategy expected)
    {
        Assert.Equal(expected, CodeFoldingService.GetStrategyForLanguage(langId));
    }

    [Fact]
    public void DetectRegions_Json_FindsNestedObjectsAndArrays()
    {
        string[] lines =
        [
            "{",                    // 1
            "  \"a\": {",           // 2
            "    \"x\": 1",         // 3
            "  },",                 // 4
            "  \"arr\": [",         // 5
            "    1,",               // 6
            "    2",                // 7
            "  ],",                 // 8
            "  \"s\": \"{not}\"",   // 9 (ignored braces in string)
            "}"                     // 10
        ];

        var regions = CodeFoldingService.DetectRegions(lines, FoldingStrategy.Braces);

        Assert.Equal(3, regions.Count);
        Assert.Equal(new FoldableRegion(1, 10, 0), regions[0]);
        Assert.Equal(new FoldableRegion(2, 4, 2), regions[1]);
        Assert.Equal(new FoldableRegion(5, 8, 2), regions[2]);
    }

    [Fact]
    public void DetectRegions_CSharp_IgnoresCommentsAndStrings()
    {
        string[] lines =
        [
            "class Demo",           // 1
            "{",                    // 2
            "    // { fake",        // 3
            "    /* { block */",    // 4
            "    void Run()",       // 5
            "    {",                // 6
            "        var s = \"{\";", // 7
            "    }",                // 8
            "}"                     // 9
        ];

        var regions = CodeFoldingService.DetectRegions(lines, FoldingStrategy.Braces);

        Assert.Equal(2, regions.Count);
        Assert.Equal(new FoldableRegion(2, 9, 0), regions[0]);
        Assert.Equal(new FoldableRegion(6, 8, 4), regions[1]);
    }

    [Fact]
    public void DetectRegions_Yaml_DetectsIndentedSectionsIgnoringCommentsAndBlanks()
    {
        string[] lines =
        [
            "server:",              // 1
            "  host: localhost",    // 2
            "  ports:",             // 3
            "    - 80",             // 4
            "    - 443",            // 5
            "",                     // 6
            "# top comment",        // 7
            "logging:",             // 8
            "  level: info"         // 9
        ];

        var regions = CodeFoldingService.DetectRegions(lines, FoldingStrategy.Indentation);

        Assert.Equal(3, regions.Count);
        Assert.Equal(new FoldableRegion(1, 5, 0), regions[0]);
        Assert.Equal(new FoldableRegion(3, 5, 2), regions[1]);
        Assert.Equal(new FoldableRegion(8, 9, 0), regions[2]);
    }

    [Fact]
    public void DetectRegions_Xml_MatchesOpenAndCloseTagsSkippingVoidAndSelfClosing()
    {
        string[] lines =
        [
            "<root>",               // 1
            "  <item id=\"1\"/>",   // 2
            "  <section>",          // 3
            "    <br>",             // 4 (void html tag)
            "    <p>hi</p>",        // 5 (same line -> ignored)
            "  </section>",         // 6
            "</root>"               // 7
        ];

        var regions = CodeFoldingService.DetectRegions(lines, FoldingStrategy.XmlTags);

        Assert.Equal(2, regions.Count);
        Assert.Equal(new FoldableRegion(1, 7, 0), regions[0]);
        Assert.Equal(new FoldableRegion(3, 6, 2), regions[1]);
    }

    [Fact]
    public void ComputeVisibleLineNumbers_HidesCollapsedInteriorsAndIntersectsSearchFilter()
    {
        var regions = new[]
        {
            new FoldableRegion(1, 5),
            new FoldableRegion(2, 4)
        };

        var collapsedOnlyOuter = new HashSet<int> { 1 };
        int[]? visible = CodeFoldingService.ComputeVisibleLineNumbers(6, regions, collapsedOnlyOuter);
        Assert.Equal([1, 6], visible);

        var collapsedInner = new HashSet<int> { 2 };
        int[]? baseFilter = [1, 2, 3, 5, 6];
        int[]? combined = CodeFoldingService.ComputeVisibleLineNumbers(6, regions, collapsedInner, baseFilter);
        Assert.Equal([1, 2, 5, 6], combined);
    }
}
