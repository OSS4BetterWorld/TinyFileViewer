using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Tests;

public class PinnedDocumentSorterTests
{
    private readonly FileTypeDetector _detector = new();

    [Fact]
    public void Sort_Default_PreservesOriginalOrder()
    {
        var input = new[]
        {
            @"C:\docs\notes.txt",
            @"C:\docs\program.cs",
            @"C:\docs\photo.png",
            @"C:\docs\data.csv"
        };

        var result = PinnedDocumentSorter.Sort(input, PinnedSortMode.Default, _detector);

        Assert.Equal(input, result);
    }

    [Fact]
    public void Sort_TypeAsc_OrdersByFileKindThenExtensionThenName()
    {
        var input = new[]
        {
            @"C:\docs\notes.txt",     // Text
            @"C:\docs\program.cs",    // Code
            @"C:\docs\photo.png",     // Image
            @"C:\docs\data.csv",      // Csv
            @"C:\docs\alpha.cs",      // Code
            @"C:\docs\readme.md"      // Markdown
        };

        var result = PinnedDocumentSorter.Sort(input, PinnedSortMode.TypeAsc, _detector);

        // FileKind alphabetical: Code (.cs: alpha, program), Csv (.csv), Image (.png), Markdown (.md), Text (.txt)
        Assert.Equal(new[]
        {
            @"C:\docs\alpha.cs",
            @"C:\docs\program.cs",
            @"C:\docs\data.csv",
            @"C:\docs\photo.png",
            @"C:\docs\readme.md",
            @"C:\docs\notes.txt"
        }, result);
    }

    [Fact]
    public void Sort_TypeDesc_OrdersByFileKindDescendingThenNameAscending()
    {
        var input = new[]
        {
            @"C:\docs\program.cs",    // Code
            @"C:\docs\notes.txt",     // Text
            @"C:\docs\photo.png",     // Image
            @"C:\docs\data.csv"       // Csv
        };

        var result = PinnedDocumentSorter.Sort(input, PinnedSortMode.TypeDesc, _detector);

        Assert.Equal(new[]
        {
            @"C:\docs\notes.txt",
            @"C:\docs\photo.png",
            @"C:\docs\data.csv",
            @"C:\docs\program.cs"
        }, result);
    }
}
