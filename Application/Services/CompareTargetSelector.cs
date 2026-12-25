using System.IO;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Selects opened document tabs to compare based on a <see cref="CompareGroupMode"/>.
/// </summary>
public static class CompareTargetSelector
{
    public static IReadOnlyList<string> SelectFiles(
        IEnumerable<string> openFilePaths,
        string targetFilePath,
        CompareGroupMode mode,
        IFileTypeDetector fileTypeDetector)
    {
        ArgumentNullException.ThrowIfNull(openFilePaths);
        ArgumentNullException.ThrowIfNull(fileTypeDetector);

        var distinct = openFilePaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (mode == CompareGroupMode.All)
        {
            return distinct;
        }

        if (string.IsNullOrWhiteSpace(targetFilePath))
        {
            return [];
        }

        return mode switch
        {
            CompareGroupMode.SameType => SelectSameType(distinct, targetFilePath, fileTypeDetector),
            CompareGroupMode.SameName => SelectSameName(distinct, targetFilePath),
            _ => distinct
        };
    }

    public static IReadOnlyList<string> SelectFromOtherGroups(
        IEnumerable<PinnedDocumentGroup> groups,
        string currentGroupId,
        string targetFilePath,
        CompareGroupMode mode,
        IFileTypeDetector fileTypeDetector)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(fileTypeDetector);

        var otherGroupPaths = groups
            .Where(g => !string.Equals(g.Id, currentGroupId, StringComparison.Ordinal))
            .SelectMany(g => g.FilePaths);

        return SelectFiles(otherGroupPaths, targetFilePath, mode, fileTypeDetector);
    }

    public static string GetModeDisplayName(
        CompareGroupMode mode,
        string targetFilePath,
        IFileTypeDetector fileTypeDetector)
    {
        return mode switch
        {
            CompareGroupMode.All => "All Open",
            CompareGroupMode.SameType => $"Same Type: {fileTypeDetector.Detect(targetFilePath)}",
            CompareGroupMode.SameName => $"Same Name: {Path.GetFileName(targetFilePath)}",
            _ => "Compare"
        };
    }

    private static IReadOnlyList<string> SelectSameType(
        List<string> openPaths,
        string targetFilePath,
        IFileTypeDetector fileTypeDetector)
    {
        FileKind targetKind = fileTypeDetector.Detect(targetFilePath);
        return openPaths
            .Where(p => fileTypeDetector.Detect(p) == targetKind)
            .ToList();
    }

    private static IReadOnlyList<string> SelectSameName(
        List<string> openPaths,
        string targetFilePath)
    {
        string targetName = Path.GetFileName(targetFilePath);
        return openPaths
            .Where(p => string.Equals(Path.GetFileName(p), targetName, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
