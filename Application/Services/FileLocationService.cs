using System.Diagnostics;
using System.IO;
using TinyFileViewer.Application.Telemetry;

namespace TinyFileViewer.Application.Services;

public sealed record OpenFolderResult(
    bool Success,
    string? TargetPath,
    string? ErrorMessage = null);

/// <summary>
/// Resolves containing folders and launches the OS file manager to reveal a document.
/// </summary>
public static class FileLocationService
{
    public static OpenFolderResult TryBuildOpenFolderStartInfo(
        string? filePath,
        out ProcessStartInfo? startInfo,
        Func<string, bool>? fileExists = null,
        Func<string, bool>? directoryExists = null)
    {
        startInfo = null;
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return new OpenFolderResult(false, null, "File path is empty.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(filePath);
        }
        catch (Exception ex)
        {
            return new OpenFolderResult(false, null, $"Invalid file path: {ex.Message}");
        }

        var checkFile = fileExists ?? File.Exists;
        var checkDir = directoryExists ?? Directory.Exists;

        string? directory = Path.GetDirectoryName(fullPath);

        if (checkFile(fullPath))
        {
            string targetFolder = !string.IsNullOrEmpty(directory) ? directory : fullPath;
            startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{fullPath}\"",
                UseShellExecute = true
            };
            return new OpenFolderResult(true, targetFolder);
        }

        if (!string.IsNullOrEmpty(directory) && checkDir(directory))
        {
            startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{directory}\"",
                UseShellExecute = true
            };
            return new OpenFolderResult(true, directory);
        }

        if (checkDir(fullPath))
        {
            startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{fullPath}\"",
                UseShellExecute = true
            };
            return new OpenFolderResult(true, fullPath);
        }

        string missingTarget = !string.IsNullOrEmpty(directory) ? directory : fullPath;
        return new OpenFolderResult(false, missingTarget, $"Containing folder not found: {missingTarget}");
    }

    public static OpenFolderResult OpenContainingFolder(
        string? filePath,
        Action<ProcessStartInfo>? launcher = null,
        Func<string, bool>? fileExists = null,
        Func<string, bool>? directoryExists = null)
    {
        using var span = ViewerTelemetry.StartSpan("pinned.open_folder", filePath);
        var buildResult = TryBuildOpenFolderStartInfo(filePath, out var startInfo, fileExists, directoryExists);
        if (!buildResult.Success || startInfo is null)
        {
            return buildResult;
        }

        try
        {
            if (launcher is not null)
            {
                launcher(startInfo);
            }
            else
            {
                Process.Start(startInfo);
            }

            return buildResult;
        }
        catch (Exception ex)
        {
            return new OpenFolderResult(false, buildResult.TargetPath, $"Could not open folder: {ex.Message}");
        }
    }
}
