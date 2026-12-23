using System.Text;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Caching;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Virtualized, LRU-cached CSV data source backed by an indexed text file source.
/// </summary>
public sealed class VirtualizedCsvSource : IDisposable
{
    private readonly ILineIndexedFileSource _fileSource;
    private readonly ICsvParser _parser;
    private readonly IPageCache<int, IReadOnlyList<string>> _rowCache;
    private readonly int[] _recordStartLines;

    public string FilePath => _fileSource.FilePath;
    public char Delimiter { get; }
    public IReadOnlyList<string> Headers { get; }
    public int DataRowCount => Math.Max(0, _recordStartLines.Length - 1);
    public int ColumnCount => Headers.Count;
    public long FileSizeBytes => _fileSource.SizeBytes;
    public string EncodingName => _fileSource.EncodingName;

    public VirtualizedCsvSource(
        ILineIndexedFileSource fileSource,
        ICsvParser parser,
        int rowCacheCapacity = 2000)
    {
        _fileSource = fileSource;
        _parser = parser;
        _rowCache = new LruCache<int, IReadOnlyList<string>>(rowCacheCapacity);
        _recordStartLines = BuildRecordStartLines(fileSource);

        if (_recordStartLines.Length > 0)
        {
            string headerRecord = GetRawRecord(0);
            Delimiter = _parser.DetectDelimiter(headerRecord);
            Headers = _parser.ParseLine(headerRecord, Delimiter);
        }
        else
        {
            Delimiter = ',';
            Headers = Array.Empty<string>();
        }
    }

    /// <summary>
    /// Gets a 0-based data row (excluding header).
    /// </summary>
    public IReadOnlyList<string> GetRow(int zeroBasedDataRowIndex)
    {
        if (zeroBasedDataRowIndex < 0 || zeroBasedDataRowIndex >= DataRowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(zeroBasedDataRowIndex));
        }

        if (_rowCache.TryGet(zeroBasedDataRowIndex, out var cached) && cached is not null)
        {
            return cached;
        }

        // Record 0 is header, so data row 0 is record 1
        string raw = GetRawRecord(zeroBasedDataRowIndex + 1);
        var parsed = _parser.ParseLine(raw, Delimiter);
        _rowCache.Set(zeroBasedDataRowIndex, parsed);
        return parsed;
    }

    private string GetRawRecord(int zeroBasedRecordIndex)
    {
        int startLine = _recordStartLines[zeroBasedRecordIndex];
        int endLine = zeroBasedRecordIndex + 1 < _recordStartLines.Length
            ? _recordStartLines[zeroBasedRecordIndex + 1] - 1
            : _fileSource.LineCount;

        if (startLine == endLine)
        {
            return _fileSource.GetLine(startLine).Text;
        }

        var sb = new StringBuilder();
        for (int line = startLine; line <= endLine; line++)
        {
            if (line > startLine)
            {
                sb.Append('\n');
            }
            sb.Append(_fileSource.GetLine(line).Text);
        }

        return sb.ToString();
    }

    private static int[] BuildRecordStartLines(ILineIndexedFileSource fileSource)
    {
        int lineCount = fileSource.LineCount;
        if (lineCount == 0)
        {
            return [];
        }

        var starts = new List<int>(lineCount);
        bool inQuotes = false;

        for (int lineNum = 1; lineNum <= lineCount; lineNum++)
        {
            if (!inQuotes)
            {
                starts.Add(lineNum);
            }

            string text = fileSource.GetLine(lineNum).Text;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '"')
                {
                    inQuotes = !inQuotes;
                }
            }
        }

        return starts.ToArray();
    }

    public string FormatSelection(IEnumerable<int> zeroBasedDataRowIndices, bool includeHeaders = true, char? outputDelimiter = null)
    {
        using var span = ViewerTelemetry.StartSpan("VirtualizedCsvSource.FormatSelection");
        char delim = outputDelimiter ?? Delimiter;
        var rows = new List<IReadOnlyList<string>>();

        if (includeHeaders && Headers.Count > 0)
        {
            rows.Add(Headers);
        }

        foreach (int idx in zeroBasedDataRowIndices.OrderBy(i => i).Distinct())
        {
            if (idx >= 0 && idx < DataRowCount)
            {
                rows.Add(GetRow(idx));
            }
        }

        return _parser.FormatRows(rows, delim);
    }

    public Task<string> GetFullCsvTextAsync(CancellationToken cancellationToken = default) =>
        _fileSource.GetFullTextAsync(cancellationToken);

    public CacheStats GetCacheStats() => _rowCache.GetStats();

    public void Dispose()
    {
        _rowCache.Clear();
        _fileSource.Dispose();
    }
}
