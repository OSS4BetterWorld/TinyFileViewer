using System.Diagnostics;
using System.IO;
using TinyFileViewer.Application.Services;
using Xunit;

namespace TinyFileViewer.Tests;

public sealed class FileLocationServiceTests : IDisposable
{
    private readonly string _tempDir;

    public FileLocationServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"tfv_location_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void OpenContainingFolder_RejectsEmptyPath(string? filePath)
    {
        bool launched = false;
        var result = FileLocationService.OpenContainingFolder(
            filePath,
            launcher: _ => launched = true);

        Assert.False(result.Success);
        Assert.False(launched);
        Assert.NotNull(result.ErrorMessage);
    }

    [Fact]
    public void OpenContainingFolder_ExistingFile_SelectsFileInExplorer()
    {
        string filePath = Path.Combine(_tempDir, "my report.txt");
        File.WriteAllText(filePath, "data");

        ProcessStartInfo? captured = null;
        var result = FileLocationService.OpenContainingFolder(
            filePath,
            launcher: psi => captured = psi);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(_tempDir, result.TargetPath);
        Assert.NotNull(captured);
        Assert.Equal("explorer.exe", captured!.FileName);
        Assert.Equal($"/select,\"{Path.GetFullPath(filePath)}\"", captured.Arguments);
        Assert.True(captured.UseShellExecute);
    }

    [Fact]
    public void OpenContainingFolder_MissingFileWithExistingFolder_OpensFolder()
    {
        string missingFile = Path.Combine(_tempDir, "deleted.md");

        ProcessStartInfo? captured = null;
        var result = FileLocationService.OpenContainingFolder(
            missingFile,
            launcher: psi => captured = psi);

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(_tempDir, result.TargetPath);
        Assert.NotNull(captured);
        Assert.Equal("explorer.exe", captured!.FileName);
        Assert.Equal($"\"{_tempDir}\"", captured.Arguments);
        Assert.True(captured.UseShellExecute);
    }

    [Fact]
    public void OpenContainingFolder_MissingFileAndFolder_ReturnsError()
    {
        string missingPath = Path.Combine(_tempDir, "no_such_dir", "missing.txt");

        bool launched = false;
        var result = FileLocationService.OpenContainingFolder(
            missingPath,
            launcher: _ => launched = true);

        Assert.False(result.Success);
        Assert.False(launched);
        Assert.Contains("not found", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OpenContainingFolder_LauncherThrows_ReturnsFailure()
    {
        string filePath = Path.Combine(_tempDir, "doc.txt");
        File.WriteAllText(filePath, "hello");

        var result = FileLocationService.OpenContainingFolder(
            filePath,
            launcher: _ => throw new InvalidOperationException("shell unavailable"));

        Assert.False(result.Success);
        Assert.Contains("shell unavailable", result.ErrorMessage);
    }

    [Fact]
    public void OpenContainingFolder_ExistingDirectoryPath_OpensDirectory()
    {
        ProcessStartInfo? captured = null;
        var result = FileLocationService.OpenContainingFolder(
            _tempDir,
            launcher: psi => captured = psi,
            fileExists: _ => false,
            directoryExists: p => string.Equals(p, _tempDir, StringComparison.OrdinalIgnoreCase));

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Equal(_tempDir, result.TargetPath);
        Assert.NotNull(captured);
        Assert.Equal($"\"{_tempDir}\"", captured!.Arguments);
    }
}
