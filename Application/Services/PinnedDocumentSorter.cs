using System.IO;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Sorts pinned document paths according to the selected <see cref="PinnedSortMode"/>.
/// </summary>
public static class PinnedDocumentSorter
{
    public static IReadOnlyList<string> Sort(
        IEnumerable<string> filePaths,
        PinnedSortMode sortMode,
        IFileTypeDetector? fileTypeDetector)
    {
        var list = filePaths.ToList();
        if (sortMode == PinnedSortMode.Default || list.Count <= 1)
        {
            return list;
        }

        return sortMode switch
        {
            PinnedSortMode.TypeAsc => list
                .OrderBy(p => GetTypeSortKey(p, fileTypeDetector), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => Path.GetExtension(p), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            PinnedSortMode.TypeDesc => list
                .OrderByDescending(p => GetTypeSortKey(p, fileTypeDetector), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => Path.GetExtension(p), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList(),

            _ => list
        };
    }

    private static string GetTypeSortKey(string filePath, IFileTypeDetector? fileTypeDetector)
    {
        FileKind kind = fileTypeDetector?.Detect(filePath) ?? FileKind.Unknown;
        return kind.ToString();
    }
}
