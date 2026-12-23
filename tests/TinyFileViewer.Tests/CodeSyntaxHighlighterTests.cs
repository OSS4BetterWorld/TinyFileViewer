using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Parsing;
using Xunit;

namespace TinyFileViewer.Tests;

public class CodeSyntaxHighlighterTests
{
    private readonly CodeSyntaxHighlighter _highlighter = new();

    [Theory]
    [InlineData("Program.cs", FileKind.Code)]
    [InlineData("app.py", FileKind.Code)]
    [InlineData("index.ts", FileKind.Code)]
    [InlineData("config.json", FileKind.Code)]
    [InlineData("MainWindow.xaml", FileKind.Code)]
    [InlineData("query.sql", FileKind.Code)]
    [InlineData("page.html", FileKind.Html)]
    [InlineData("index.htm", FileKind.Html)]
    [InlineData("doc.xhtml", FileKind.Html)]
    [InlineData("header.shtml", FileKind.Html)]
    [InlineData("logo.svg", FileKind.Html)]
    [InlineData("notes.txt", FileKind.Text)]
    public void FileTypeDetector_ClassifiesCodeFilesAsCode(string fileName, FileKind expected)
    {
        var detector = new FileTypeDetector();
        Assert.Equal(expected, detector.Detect(fileName));
    }

    [Theory]
    [InlineData("Program.cs", "csharp")]
    [InlineData("script.py", "python")]
    [InlineData("app.js", "javascript")]
    [InlineData("app.tsx", "typescript")]
    [InlineData("data.json", "json")]
    [InlineData("MainWindow.xaml", "xml")]
    [InlineData("index.html", "html")]
    [InlineData("index.htm", "html")]
    [InlineData("doc.xhtml", "html")]
    [InlineData("header.shtml", "html")]
    [InlineData("logo.svg", "html")]
    [InlineData("styles.css", "css")]
    [InlineData("schema.sql", "sql")]
    [InlineData("deploy.ps1", "powershell")]
    [InlineData("build.sh", "bash")]
    [InlineData("config.yaml", "yaml")]
    [InlineData("settings.ini", "ini")]
    [InlineData("main.go", "go")]
    [InlineData("lib.rs", "rust")]
    [InlineData("engine.cpp", "cpp")]
    [InlineData("App.java", "java")]
    [InlineData("readme.txt", "plain")]
    public void DetectLanguage_MapsExtensionsAccurately(string fileName, string expectedLangId)
    {
        var lang = _highlighter.DetectLanguage(fileName);
        Assert.Equal(expectedLangId, lang.Id);
    }

    [Fact]
    public void TokenizeLine_CSharp_HighlightsKeywordsTypesStringsNumbersFunctionsAndComments()
    {
        var lang = _highlighter.FindLanguageById("csharp")!;
        string line = "public async Task<int> RunAsync(string name) => CountItems(42); // done";

        var tokens = _highlighter.TokenizeLine(line, lang, SyntaxLineState.Initial, out var nextState);

        Assert.False(nextState.InBlockComment);
        Assert.Equal(line, string.Concat(tokens.Select(t => line.Substring(t.Start, t.Length))));
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Keyword && line.Substring(t.Start, t.Length) == "public");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Keyword && line.Substring(t.Start, t.Length) == "async");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Type && line.Substring(t.Start, t.Length) == "Task");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Type && line.Substring(t.Start, t.Length) == "int");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Function && line.Substring(t.Start, t.Length) == "RunAsync");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Function && line.Substring(t.Start, t.Length) == "CountItems");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Number && line.Substring(t.Start, t.Length) == "42");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Comment && line.Substring(t.Start, t.Length) == "// done");
    }

    [Fact]
    public void TokenizeLine_MultiLineBlockComment_CarriesStateAcrossLines()
    {
        var lang = _highlighter.FindLanguageById("csharp")!;

        var line1Tokens = _highlighter.TokenizeLine("int x = 1; /* start", lang, SyntaxLineState.Initial, out var state1);
        Assert.True(state1.InBlockComment);
        Assert.Contains(line1Tokens, t => t.Kind == SyntaxTokenKind.Comment && "int x = 1; /* start".Substring(t.Start, t.Length) == "/* start");

        var line2Tokens = _highlighter.TokenizeLine("still inside comment", lang, state1, out var state2);
        Assert.True(state2.InBlockComment);
        Assert.Single(line2Tokens);
        Assert.Equal(SyntaxTokenKind.Comment, line2Tokens[0].Kind);

        var line3Tokens = _highlighter.TokenizeLine("end */ return x;", lang, state2, out var state3);
        Assert.False(state3.InBlockComment);
        Assert.Contains(line3Tokens, t => t.Kind == SyntaxTokenKind.Comment && "end */ return x;".Substring(t.Start, t.Length) == "end */");
        Assert.Contains(line3Tokens, t => t.Kind == SyntaxTokenKind.Keyword && "end */ return x;".Substring(t.Start, t.Length) == "return");
    }

    [Fact]
    public void TokenizeLine_Json_DistinguishesKeysStringsNumbersAndKeywords()
    {
        var lang = _highlighter.FindLanguageById("json")!;
        string line = "  \"enabled\": true, \"count\": 12, \"name\": \"tiny\"";

        var tokens = _highlighter.TokenizeLine(line, lang, SyntaxLineState.Initial, out _);

        Assert.Equal(line, string.Concat(tokens.Select(t => line.Substring(t.Start, t.Length))));
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Key && line.Substring(t.Start, t.Length) == "\"enabled\"");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Keyword && line.Substring(t.Start, t.Length) == "true");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Number && line.Substring(t.Start, t.Length) == "12");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.String && line.Substring(t.Start, t.Length) == "\"tiny\"");
    }

    [Fact]
    public void TokenizeLine_Xml_HighlightsTagsAttributesStringsAndComments()
    {
        var lang = _highlighter.FindLanguageById("xml")!;
        string line = "<Button x:Name=\"btn_ok\" Content=\"Save\" /> <!-- action -->";

        var tokens = _highlighter.TokenizeLine(line, lang, SyntaxLineState.Initial, out _);

        Assert.Equal(line, string.Concat(tokens.Select(t => line.Substring(t.Start, t.Length))));
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Tag && line.Substring(t.Start, t.Length) == "Button");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Attribute && line.Substring(t.Start, t.Length) == "x:Name");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.String && line.Substring(t.Start, t.Length) == "\"btn_ok\"");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Comment && line.Substring(t.Start, t.Length) == "<!-- action -->");
    }

    [Fact]
    public void TokenizeLine_Sql_IsCaseInsensitive()
    {
        var lang = _highlighter.FindLanguageById("sql")!;
        string line = "select id, name from users where active = 1 -- filter";

        var tokens = _highlighter.TokenizeLine(line, lang, SyntaxLineState.Initial, out _);

        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Keyword && line.Substring(t.Start, t.Length) == "select");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Keyword && line.Substring(t.Start, t.Length) == "from");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Keyword && line.Substring(t.Start, t.Length) == "where");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Number && line.Substring(t.Start, t.Length) == "1");
        Assert.Contains(tokens, t => t.Kind == SyntaxTokenKind.Comment && line.Substring(t.Start, t.Length) == "-- filter");
    }
}
