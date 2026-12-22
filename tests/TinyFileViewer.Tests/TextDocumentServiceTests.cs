using System.IO;
using System.Text;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Tests;

public class TextDocumentServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly TextDocumentService _service = new();

    public TextDocumentServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TinyFileViewerTextEditTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task LoadAndSave_PreservesUtf8NoBomAndLfLineEndings()
    {
        string path = Path.Combine(_tempDir, "unix.txt");
        await File.WriteAllBytesAsync(path, new UTF8Encoding(false).GetBytes("alpha\nbeta\ngamma"));

        var loaded = await _service.LoadForEditAsync(path);
        Assert.Equal("utf-8", loaded.EncodingWebName);
        Assert.False(loaded.HasBom);
        Assert.Equal(LineEndingStyle.Lf, loaded.LineEnding);

        var modified = loaded with { Text = "alpha\r\nBETA\r\ngamma\r\ndelta" };
        await _service.SaveAsync(modified, path);

        byte[] savedBytes = await File.ReadAllBytesAsync(path);
        Assert.False(savedBytes.Length >= 3 && savedBytes[0] == 0xEF && savedBytes[1] == 0xBB && savedBytes[2] == 0xBF);
        string savedRaw = Encoding.UTF8.GetString(savedBytes);
        Assert.Equal("alpha\nBETA\ngamma\ndelta", savedRaw);
        Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp"));
    }

    [Fact]
    public async Task LoadAndSave_PreservesUtf8BomAndCrLf()
    {
        string path = Path.Combine(_tempDir, "win_bom.txt");
        await File.WriteAllTextAsync(path, "line1\r\nline2", new UTF8Encoding(true));

        var loaded = await _service.LoadForEditAsync(path);
        Assert.True(loaded.HasBom);
        Assert.Equal(LineEndingStyle.CrLf, loaded.LineEnding);

        await _service.SaveAsync(loaded with { Text = "line1\nupdated" }, path);

        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
        string content = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Equal("line1\r\nupdated", content);
    }

    [Fact]
    public async Task LoadAndSave_PreservesUtf16LeEncoding()
    {
        string path = Path.Combine(_tempDir, "utf16.txt");
        await File.WriteAllTextAsync(path, "hello\r\nworld", Encoding.Unicode);

        var loaded = await _service.LoadForEditAsync(path);
        Assert.Equal("utf-16", loaded.EncodingWebName);
        Assert.True(loaded.HasBom);

        await _service.SaveAsync(loaded with { Text = "hello\nutf16" }, path);

        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal(0xFF, bytes[0]);
        Assert.Equal(0xFE, bytes[1]);
        string decoded = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        Assert.Equal("hello\r\nutf16", decoded);
    }

    [Fact]
    public async Task LoadForEdit_RejectsFilesOverMaxSize()
    {
        var strictService = new TextDocumentService(warningSizeBytes: 10, maxEditableSizeBytes: 20);
        string path = Path.Combine(_tempDir, "large.txt");
        await File.WriteAllTextAsync(path, new string('A', 64));

        await Assert.ThrowsAsync<InvalidOperationException>(() => strictService.LoadForEditAsync(path));
    }

    [Fact]
    public void ReplaceAll_RespectsMatchCaseAndCountsReplacements()
    {
        string text = "Foo foo FOO bar";

        var insensitive = _service.ReplaceAll(text, "foo", "baz", matchCase: false);
        Assert.Equal(3, insensitive.ReplacementCount);
        Assert.Equal("baz baz baz bar", insensitive.UpdatedText);

        var sensitive = _service.ReplaceAll(text, "foo", "baz", matchCase: true);
        Assert.Equal(1, sensitive.ReplacementCount);
        Assert.Equal("Foo baz FOO bar", sensitive.UpdatedText);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
