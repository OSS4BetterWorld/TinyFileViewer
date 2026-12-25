using System.IO;
using System.Security.Cryptography;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Computes line-by-line text diffs using Myers' O(ND) algorithm with modified-line pairing,
/// as well as SHA-256 metadata comparison for binary files.
/// </summary>
public sealed class FileCompareService : IFileCompareService
{
    private const int MaxMyersEditDistance = 4000;

    private enum EditOpKind
    {
        Equal,
        Delete,
        Insert
    }

    private readonly record struct EditOp(EditOpKind Kind, int LeftIndex, int RightIndex);

    public TextDiffResult ComputeTextDiff(
        IReadOnlyList<string> leftLines,
        IReadOnlyList<string> rightLines,
        FileCompareOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(leftLines);
        ArgumentNullException.ThrowIfNull(rightLines);

        options ??= new FileCompareOptions();
        using var span = ViewerTelemetry.StartSpan(
            "ComputeTextDiff",
            $"Left={leftLines.Count}, Right={rightLines.Count}");

        string[] leftNorm = NormalizeLines(leftLines, options);
        string[] rightNorm = NormalizeLines(rightLines, options);

        List<EditOp> ops = ComputeMyersOps(leftNorm, rightNorm);
        return BuildDiffResult(leftLines, rightLines, ops);
    }

    public async Task<TextDiffResult> CompareTextFilesAsync(
        string leftPath,
        string rightPath,
        FileCompareOptions? options = null,
        CancellationToken ct = default)
    {
        using var span = ViewerTelemetry.StartSpan(
            "CompareTextFiles",
            $"{Path.GetFileName(leftPath)} vs {Path.GetFileName(rightPath)}");

        string[] leftLines = await File.ReadAllLinesAsync(leftPath, ct);
        string[] rightLines = await File.ReadAllLinesAsync(rightPath, ct);

        return await Task.Run(() => ComputeTextDiff(leftLines, rightLines, options), ct);
    }

    public async Task<BinaryCompareMetadata> CompareBinaryMetadataAsync(
        string leftPath,
        string rightPath,
        CancellationToken ct = default)
    {
        using var span = ViewerTelemetry.StartSpan(
            "CompareBinaryMetadata",
            $"{Path.GetFileName(leftPath)} vs {Path.GetFileName(rightPath)}");

        var leftInfo = new FileInfo(leftPath);
        var rightInfo = new FileInfo(rightPath);

        string leftHash = await ComputeSha256Async(leftPath, ct);
        string rightHash = await ComputeSha256Async(rightPath, ct);

        return new BinaryCompareMetadata(
            LeftPath: leftPath,
            RightPath: rightPath,
            LeftSize: leftInfo.Length,
            RightSize: rightInfo.Length,
            LeftModifiedUtc: leftInfo.LastWriteTimeUtc,
            RightModifiedUtc: rightInfo.LastWriteTimeUtc,
            LeftSha256: leftHash,
            RightSha256: rightHash,
            AreBytesIdentical: leftInfo.Length == rightInfo.Length &&
                               string.Equals(leftHash, rightHash, StringComparison.OrdinalIgnoreCase));
    }

    private static string[] NormalizeLines(IReadOnlyList<string> lines, FileCompareOptions options)
    {
        bool hasRange = options.StartOffset.HasValue || options.EndOffset.HasValue;
        var result = new string[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (hasRange)
            {
                line = SliceLine(line, options.StartOffset, options.EndOffset);
            }
            if (options.IgnoreWhitespace)
            {
                line = NormalizeWhitespace(line);
            }
            if (options.IgnoreCase)
            {
                line = line.ToUpperInvariant();
            }
            result[i] = line;
        }
        return result;
    }

    private static string SliceLine(string line, int? startOffset, int? endOffset)
    {
        if (string.IsNullOrEmpty(line)) return string.Empty;

        int start = startOffset.HasValue ? Math.Max(0, startOffset.Value) : 0;
        int end = endOffset.HasValue ? Math.Min(line.Length, Math.Max(0, endOffset.Value)) : line.Length;

        if (start >= line.Length || start >= end)
        {
            return string.Empty;
        }

        return line[start..end];
    }

    private static string NormalizeWhitespace(string line)
    {
        if (string.IsNullOrEmpty(line)) return string.Empty;

        Span<char> buffer = line.Length <= 512
            ? stackalloc char[line.Length]
            : new char[line.Length];

        int pos = 0;
        bool prevSpace = false;
        foreach (char ch in line.Trim())
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!prevSpace)
                {
                    buffer[pos++] = ' ';
                    prevSpace = true;
                }
            }
            else
            {
                buffer[pos++] = ch;
                prevSpace = false;
            }
        }

        return new string(buffer[..pos]);
    }

    private static List<EditOp> ComputeMyersOps(string[] left, string[] right)
    {
        int n = left.Length;
        int m = right.Length;

        if (n == 0 && m == 0) return [];
        if (n == 0)
        {
            var inserts = new List<EditOp>(m);
            for (int j = 0; j < m; j++) inserts.Add(new EditOp(EditOpKind.Insert, -1, j));
            return inserts;
        }
        if (m == 0)
        {
            var deletes = new List<EditOp>(n);
            for (int i = 0; i < n; i++) deletes.Add(new EditOp(EditOpKind.Delete, i, -1));
            return deletes;
        }

        int maxD = n + m;
        int boundD = Math.Min(maxD, MaxMyersEditDistance);
        int offset = boundD + 1;
        int[] v = new int[2 * offset + 2];
        var trace = new List<int[]>(Math.Min(boundD + 1, 256));

        int foundD = -1;
        for (int d = 0; d <= boundD; d++)
        {
            trace.Add((int[])v.Clone());
            for (int k = -d; k <= d; k += 2)
            {
                int x = (k == -d || (k != d && v[offset + k - 1] < v[offset + k + 1]))
                    ? v[offset + k + 1]
                    : v[offset + k - 1] + 1;
                int y = x - k;

                while (x < n && y < m && string.Equals(left[x], right[y], StringComparison.Ordinal))
                {
                    x++;
                    y++;
                }

                v[offset + k] = x;

                if (x >= n && y >= m)
                {
                    foundD = d;
                    break;
                }
            }

            if (foundD >= 0) break;
        }

        if (foundD < 0)
        {
            return ComputeFallbackLinearOps(left, right);
        }

        var opsReversed = new List<EditOp>(n + m);
        int curX = n;
        int curY = m;

        for (int d = foundD; d >= 0; d--)
        {
            int[] vPrev = trace[d];
            int k = curX - curY;

            int prevK = (k == -d || (k != d && vPrev[offset + k - 1] < vPrev[offset + k + 1]))
                ? k + 1
                : k - 1;

            int prevX = d == 0 ? 0 : vPrev[offset + prevK];
            int prevY = d == 0 ? 0 : prevX - prevK;

            while (curX > prevX && curY > prevY)
            {
                curX--;
                curY--;
                opsReversed.Add(new EditOp(EditOpKind.Equal, curX, curY));
            }

            if (d > 0)
            {
                if (curX == prevX)
                {
                    curY--;
                    opsReversed.Add(new EditOp(EditOpKind.Insert, -1, curY));
                }
                else
                {
                    curX--;
                    opsReversed.Add(new EditOp(EditOpKind.Delete, curX, -1));
                }
            }
        }

        opsReversed.Reverse();
        return opsReversed;
    }

    private static List<EditOp> ComputeFallbackLinearOps(string[] left, string[] right)
    {
        int maxLen = Math.Max(left.Length, right.Length);
        var ops = new List<EditOp>(left.Length + right.Length);
        for (int i = 0; i < maxLen; i++)
        {
            bool hasL = i < left.Length;
            bool hasR = i < right.Length;
            if (hasL && hasR && string.Equals(left[i], right[i], StringComparison.Ordinal))
            {
                ops.Add(new EditOp(EditOpKind.Equal, i, i));
            }
            else
            {
                if (hasL) ops.Add(new EditOp(EditOpKind.Delete, i, -1));
                if (hasR) ops.Add(new EditOp(EditOpKind.Insert, -1, i));
            }
        }
        return ops;
    }

    private static TextDiffResult BuildDiffResult(
        IReadOnlyList<string> leftLines,
        IReadOnlyList<string> rightLines,
        List<EditOp> ops)
    {
        var rows = new List<DiffRow>(ops.Count);
        var hunks = new List<DiffHunk>();

        int added = 0;
        int removed = 0;
        int modified = 0;
        int unchanged = 0;
        int currentHunkIndex = -1;

        int idx = 0;
        while (idx < ops.Count)
        {
            if (ops[idx].Kind == EditOpKind.Equal)
            {
                int lIdx = ops[idx].LeftIndex;
                int rIdx = ops[idx].RightIndex;
                rows.Add(new DiffRow(lIdx + 1, leftLines[lIdx], rIdx + 1, rightLines[rIdx], DiffLineKind.Unchanged, -1));
                unchanged++;
                idx++;
                continue;
            }

            // Collect contiguous non-equal operations as one hunk
            currentHunkIndex++;
            int hunkStartRow = rows.Count;
            int hunkAdded = 0;
            int hunkRemoved = 0;
            int hunkModified = 0;

            var deletes = new List<int>();
            var inserts = new List<int>();

            while (idx < ops.Count && ops[idx].Kind != EditOpKind.Equal)
            {
                if (ops[idx].Kind == EditOpKind.Delete)
                {
                    deletes.Add(ops[idx].LeftIndex);
                }
                else
                {
                    inserts.Add(ops[idx].RightIndex);
                }
                idx++;
            }

            int paired = Math.Min(deletes.Count, inserts.Count);
            for (int p = 0; p < paired; p++)
            {
                int lIdx = deletes[p];
                int rIdx = inserts[p];
                rows.Add(new DiffRow(lIdx + 1, leftLines[lIdx], rIdx + 1, rightLines[rIdx], DiffLineKind.Modified, currentHunkIndex));
                modified++;
                hunkModified++;
            }

            for (int p = paired; p < deletes.Count; p++)
            {
                int lIdx = deletes[p];
                rows.Add(new DiffRow(lIdx + 1, leftLines[lIdx], null, null, DiffLineKind.Removed, currentHunkIndex));
                removed++;
                hunkRemoved++;
            }

            for (int p = paired; p < inserts.Count; p++)
            {
                int rIdx = inserts[p];
                rows.Add(new DiffRow(null, null, rIdx + 1, rightLines[rIdx], DiffLineKind.Added, currentHunkIndex));
                added++;
                hunkAdded++;
            }

            hunks.Add(new DiffHunk(
                HunkIndex: currentHunkIndex,
                FirstRowIndex: hunkStartRow,
                RowCount: rows.Count - hunkStartRow,
                AddedCount: hunkAdded,
                RemovedCount: hunkRemoved,
                ModifiedCount: hunkModified));
        }

        return new TextDiffResult(rows, hunks, added, removed, modified, unchanged);
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, useAsync: true);
        byte[] hash = await SHA256.HashDataAsync(stream, ct);
        return Convert.ToHexString(hash);
    }
}
