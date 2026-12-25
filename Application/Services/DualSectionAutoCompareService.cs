using System.IO;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Determines whether active tab documents in the Primary and Secondary sections
/// share the same filename and formats concise comparison summaries.
/// </summary>
public static class DualSectionAutoCompareService
{
    public static bool HaveSameFileName(string? leftPath, string? rightPath)
    {
        if (string.IsNullOrWhiteSpace(leftPath) || string.IsNullOrWhiteSpace(rightPath))
        {
            return false;
        }

        string leftName = Path.GetFileName(leftPath);
        string rightName = Path.GetFileName(rightPath);

        if (string.IsNullOrWhiteSpace(leftName) || string.IsNullOrWhiteSpace(rightName))
        {
            return false;
        }

        return string.Equals(leftName, rightName, StringComparison.OrdinalIgnoreCase);
    }

    public static SectionCompareMatch? EvaluateActiveTabMatch(
        string? primaryFilePath,
        bool primaryIsCompare,
        string? secondaryFilePath,
        bool secondaryIsCompare)
    {
        if (primaryIsCompare || secondaryIsCompare)
        {
            return null;
        }

        if (!HaveSameFileName(primaryFilePath, secondaryFilePath))
        {
            return null;
        }

        string fullLeft = Path.GetFullPath(primaryFilePath!);
        string fullRight = Path.GetFullPath(secondaryFilePath!);
        string fileName = Path.GetFileName(fullLeft);
        bool sameFullPath = string.Equals(fullLeft, fullRight, StringComparison.OrdinalIgnoreCase);

        return new SectionCompareMatch(fullLeft, fullRight, fileName, sameFullPath);
    }

    public static string FormatTextDiffSummary(SectionCompareMatch match, TextDiffResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.AreIdentical)
        {
            return $"{match.FileName} — Identical (0 differences)";
        }

        var parts = new List<string>(3);
        if (result.AddedCount > 0) parts.Add($"+{result.AddedCount} added");
        if (result.RemovedCount > 0) parts.Add($"-{result.RemovedCount} removed");
        if (result.ModifiedCount > 0) parts.Add($"~{result.ModifiedCount} modified");

        return $"{match.FileName} — {string.Join(", ", parts)} ({result.Hunks.Count} hunk(s))";
    }

    public static string FormatBinaryDiffSummary(SectionCompareMatch match, BinaryCompareMetadata meta)
    {
        ArgumentNullException.ThrowIfNull(meta);

        if (meta.AreBytesIdentical)
        {
            return $"{match.FileName} — Identical ({meta.LeftSize:N0} bytes)";
        }

        return $"{match.FileName} — Different ({meta.LeftSize:N0} B vs {meta.RightSize:N0} B)";
    }
}
