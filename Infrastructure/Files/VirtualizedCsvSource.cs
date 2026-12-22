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

    public string FilePath => _fileSource.FilePath;
    public char Delimiter { get; }
    public IReadOnlyList<string> Headers { get; }
    public int DataRowCount => Math.Max(0, _fileSource.LineCount - 1);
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

        if (_fileSource.LineCount > 0)
        {
            string headerLine = _fileSource.GetLine(1).Text;
            Delimiter = _parser.DetectDelimiter(headerLine);
            Headers = _parser.ParseLine(headerLine, Delimiter);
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

        // Line 1 is header, so data row 0 is line 2
        string raw = _fileSource.GetLine(zeroBasedDataRowIndex + 2).Text;
        var parsed = _parser.ParseLine(raw, Delimiter);
        _rowCache.Set(zeroBasedDataRowIndex, parsed);
        return parsed;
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
