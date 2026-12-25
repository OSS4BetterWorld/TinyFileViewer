using System.IO;
using System.Security.Cryptography;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Aligns and compares N files against a selected baseline file by composing
/// the existing pairwise <see cref="IFileCompareService"/>.
/// </summary>
public sealed class MultiFileCompareService
{
    private readonly IFileCompareService _compareService;

    public MultiFileCompareService(IFileCompareService compareService)
    {
        _compareService = compareService ?? throw new ArgumentNullException(nameof(compareService));
    }

    public MultiTextDiffResult ComputeAlignedTextDiff(
        string baselinePath,
        IReadOnlyList<string> filePaths,
        IReadOnlyDictionary<string, IReadOnlyList<string>> fileLines,
        FileCompareOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(filePaths);
        ArgumentNullException.ThrowIfNull(fileLines);

        options ??= new FileCompareOptions();

        var ordered = OrderWithBaselineFirst(baselinePath, filePaths);
        if (ordered.Count == 0)
        {
            return new MultiTextDiffResult(baselinePath, [], [], [], []);
        }

        string resolvedBaseline = ordered[0];
        IReadOnlyList<string> baselineLines = fileLines.TryGetValue(resolvedBaseline, out var bl) ? bl : [];
        int baseLen = baselineLines.Count;

        // Per-file anchored structures relative to baseline indices [0..baseLen]
        var fileCount = ordered.Count;
        var insertionsBefore = new List<MultiDiffCell>[fileCount][];
        var alignedAt = new MultiDiffCell[fileCount][];
        var summaries = new List<MultiFileDiffSummary>(fileCount);

        for (int f = 0; f < fileCount; f++)
        {
            insertionsBefore[f] = new List<MultiDiffCell>[baseLen + 1];
            for (int s = 0; s <= baseLen; s++)
            {
                insertionsBefore[f][s] = [];
            }
            alignedAt[f] = new MultiDiffCell[baseLen];
        }

        // Baseline column maps directly 1:1
        for (int i = 0; i < baseLen; i++)
        {
            alignedAt[0][i] = new MultiDiffCell(i + 1, baselineLines[i], DiffLineKind.Unchanged);
        }
        summaries.Add(new MultiFileDiffSummary(
            FilePath: resolvedBaseline,
            AddedCount: 0,
            RemovedCount: 0,
            ModifiedCount: 0,
            UnchangedCount: baseLen,
            IsBaseline: true,
            AreIdentical: true));

        // Compare each other file against baseline
        for (int f = 1; f < fileCount; f++)
        {
            string otherPath = ordered[f];
            IReadOnlyList<string> otherLines = fileLines.TryGetValue(otherPath, out var ol) ? ol : [];
            TextDiffResult diff = _compareService.ComputeTextDiff(baselineLines, otherLines, options);

            summaries.Add(new MultiFileDiffSummary(
                FilePath: otherPath,
                AddedCount: diff.AddedCount,
                RemovedCount: diff.RemovedCount,
                ModifiedCount: diff.ModifiedCount,
                UnchangedCount: diff.UnchangedCount,
                IsBaseline: false,
                AreIdentical: diff.AreIdentical));

            int nextBaseSlot = 0;
            foreach (DiffRow row in diff.Rows)
            {
                if (row.LeftLineNumber is int leftLineNum)
                {
                    int idx = Math.Clamp(leftLineNum - 1, 0, Math.Max(0, baseLen - 1));
                    if (idx < baseLen)
                    {
                        alignedAt[f][idx] = new MultiDiffCell(row.RightLineNumber, row.RightText, row.Kind);
                        nextBaseSlot = idx + 1;
                    }
                }
                else
                {
                    int slot = Math.Clamp(nextBaseSlot, 0, baseLen);
                    insertionsBefore[f][slot].Add(new MultiDiffCell(row.RightLineNumber, row.RightText, DiffLineKind.Added));
                }
            }
        }

        // Merge slots into aligned MultiDiffRow sequence
        var rows = new List<MultiDiffRow>(baseLen + 16);
        var hunkFirstRowIndices = new List<int>();
        bool inHunk = false;
        int currentHunkIndex = -1;

        for (int slot = 0; slot <= baseLen; slot++)
        {
            int maxIns = 0;
            for (int f = 1; f < fileCount; f++)
            {
                if (insertionsBefore[f][slot].Count > maxIns)
                {
                    maxIns = insertionsBefore[f][slot].Count;
                }
            }

            for (int insIdx = 0; insIdx < maxIns; insIdx++)
            {
                var cells = new MultiDiffCell[fileCount];
                cells[0] = new MultiDiffCell(null, null, DiffLineKind.Unchanged);
                for (int f = 1; f < fileCount; f++)
                {
                    var bucket = insertionsBefore[f][slot];
                    cells[f] = insIdx < bucket.Count
                        ? bucket[insIdx]
                        : new MultiDiffCell(null, null, DiffLineKind.Unchanged);
                }

                if (!inHunk)
                {
                    inHunk = true;
                    currentHunkIndex++;
                    hunkFirstRowIndices.Add(rows.Count);
                }

                rows.Add(new MultiDiffRow(null, null, cells, HasAnyDiff: true, HunkIndex: currentHunkIndex));
            }

            if (slot < baseLen)
            {
                var cells = new MultiDiffCell[fileCount];
                bool hasDiff = false;
                for (int f = 0; f < fileCount; f++)
                {
                    var cell = alignedAt[f][slot] ?? new MultiDiffCell(null, null, DiffLineKind.Unchanged);
                    cells[f] = cell;
                    if (f > 0 && cell.Kind != DiffLineKind.Unchanged)
                    {
                        hasDiff = true;
                    }
                }

                int rowHunk = -1;
                if (hasDiff)
                {
                    if (!inHunk)
                    {
                        inHunk = true;
                        currentHunkIndex++;
                        hunkFirstRowIndices.Add(rows.Count);
                    }
                    rowHunk = currentHunkIndex;
                }
                else
                {
                    inHunk = false;
                }

                rows.Add(new MultiDiffRow(slot + 1, baselineLines[slot], cells, hasDiff, rowHunk));
            }
        }

        return new MultiTextDiffResult(resolvedBaseline, ordered, rows, summaries, hunkFirstRowIndices);
    }

    public async Task<MultiTextDiffResult> CompareTextFilesAsync(
        string baselinePath,
        IReadOnlyList<string> filePaths,
        FileCompareOptions? options = null,
        CancellationToken ct = default)
    {
        using var span = ViewerTelemetry.StartSpan("MultiFileCompare.Text", $"Files={filePaths.Count}");

        var ordered = OrderWithBaselineFirst(baselinePath, filePaths);
        var linesMap = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (string path in ordered)
        {
            if (File.Exists(path))
            {
                string[] lines = await File.ReadAllLinesAsync(path, ct);
                linesMap[path] = lines;
            }
            else
            {
                linesMap[path] = [];
            }
        }

        return await Task.Run(() => ComputeAlignedTextDiff(baselinePath, ordered, linesMap, options), ct);
    }

    public async Task<IReadOnlyList<MultiBinaryEntry>> CompareBinaryMetadataAsync(
        string baselinePath,
        IReadOnlyList<string> filePaths,
        IFileTypeDetector fileTypeDetector,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fileTypeDetector);
        using var span = ViewerTelemetry.StartSpan("MultiFileCompare.Binary", $"Files={filePaths.Count}");

        var ordered = OrderWithBaselineFirst(baselinePath, filePaths);
        if (ordered.Count == 0) return [];

        var entries = new List<MultiBinaryEntry>(ordered.Count);
        long baselineSize = 0;
        string baselineHash = string.Empty;

        for (int i = 0; i < ordered.Count; i++)
        {
            string path = ordered[i];
            var info = new FileInfo(path);
            long size = info.Exists ? info.Length : 0;
            DateTime modUtc = info.Exists ? info.LastWriteTimeUtc : DateTime.MinValue;
            string hash = info.Exists ? await ComputeSha256Async(path, ct) : string.Empty;
            bool isBaseline = i == 0;

            if (isBaseline)
            {
                baselineSize = size;
                baselineHash = hash;
            }

            bool identical = isBaseline ||
                             (size == baselineSize &&
                              string.Equals(hash, baselineHash, StringComparison.OrdinalIgnoreCase));

            entries.Add(new MultiBinaryEntry(
                FilePath: path,
                Kind: fileTypeDetector.Detect(path),
                SizeBytes: size,
                ModifiedUtc: modUtc,
                Sha256: hash,
                IsBaseline: isBaseline,
                AreBytesIdenticalToBaseline: identical));
        }

        return entries;
    }

    public static IReadOnlyList<string> OrderWithBaselineFirst(
        string baselinePath,
        IReadOnlyList<string> filePaths)
    {
        var distinct = filePaths
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (distinct.Count == 0) return distinct;

        int baselineIdx = distinct.FindIndex(p => string.Equals(p, baselinePath, StringComparison.OrdinalIgnoreCase));
        if (baselineIdx > 0)
        {
            string baseline = distinct[baselineIdx];
            distinct.RemoveAt(baselineIdx);
            distinct.Insert(0, baseline);
        }

        return distinct;
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexString(hash);
    }
}
