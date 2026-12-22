using System.IO;
using System.Text;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Caching;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Virtualized, LRU-cached text file reader backed by a byte-offset line index.
/// </summary>
public sealed class PagedTextFileSource : ILineIndexedFileSource
{
    private readonly IReadOnlyList<long> _lineOffsets;
    private readonly Encoding _encoding;
    private readonly int _pageSize;
    private readonly IPageCache<int, TextLine[]> _pageCache;
    private readonly object _ioLock = new();
    private bool _disposed;

    public string FilePath { get; }
    public string EncodingName => _encoding.EncodingName;
    public long SizeBytes { get; }
    public int LineCount => _lineOffsets.Count;

    private PagedTextFileSource(
        string filePath,
        LineIndexResult index,
        int pageSize,
        int cacheCapacity)
    {
        FilePath = filePath;
        _lineOffsets = index.LineOffsets;
        _encoding = index.Encoding;
        SizeBytes = index.FileSizeBytes;
        _pageSize = pageSize;
        _pageCache = new LruCache<int, TextLine[]>(cacheCapacity);
    }

    public static async Task<PagedTextFileSource> OpenAsync(
        string filePath,
        int pageSize = 200,
        int cacheCapacity = 64,
        CancellationToken cancellationToken = default)
    {
        if (pageSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        }

        var index = await LineOffsetIndexer.BuildIndexAsync(filePath, cancellationToken).ConfigureAwait(false);
        return new PagedTextFileSource(filePath, index, pageSize, cacheCapacity);
    }

    public TextLine GetLine(int oneBasedLineNumber)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (oneBasedLineNumber < 1 || oneBasedLineNumber > LineCount)
        {
            throw new ArgumentOutOfRangeException(nameof(oneBasedLineNumber));
        }

        int zeroBased = oneBasedLineNumber - 1;
        int pageIndex = zeroBased / _pageSize;
        int offsetInPage = zeroBased % _pageSize;

        var page = GetOrLoadPage(pageIndex);
        return page[offsetInPage];
    }

    public IReadOnlyList<TextLine> GetLines(int startOneBasedLine, int count)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (LineCount == 0 || count <= 0 || startOneBasedLine > LineCount)
        {
            return Array.Empty<TextLine>();
        }

        int clampedStart = Math.Max(1, startOneBasedLine);
        int clampedEnd = Math.Min(LineCount, clampedStart + count - 1);
        var result = new List<TextLine>(clampedEnd - clampedStart + 1);

        for (int line = clampedStart; line <= clampedEnd; line++)
        {
            result.Add(GetLine(line));
        }

        return result;
    }

    public async Task<string> GetFullTextAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var span = ViewerTelemetry.StartSpan("PagedTextFileSource.GetFullText", Path.GetFileName(FilePath));

        await using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 65536, FileOptions.Asynchronous);
        using var reader = new StreamReader(stream, _encoding, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task<string> GetRangeTextAsync(TextSelectionRange range, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var span = ViewerTelemetry.StartSpan("PagedTextFileSource.GetRangeText");

        if (!range.IsValid || LineCount == 0)
        {
            return Task.FromResult(string.Empty);
        }

        var norm = range.Normalize();
        int start = Math.Clamp(norm.StartLine, 1, LineCount);
        int end = Math.Clamp(norm.EndLine, 1, LineCount);

        var sb = new StringBuilder();
        for (int lineNum = start; lineNum <= end; lineNum++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string text = GetLine(lineNum).Text;

            if (start == end && norm.StartColumn.HasValue && norm.EndColumn.HasValue)
            {
                int colStart = Math.Clamp(norm.StartColumn.Value, 0, text.Length);
                int colEnd = Math.Clamp(norm.EndColumn.Value, colStart, text.Length);
                text = text[colStart..colEnd];
            }
            else if (lineNum == start && norm.StartColumn.HasValue)
            {
                int colStart = Math.Clamp(norm.StartColumn.Value, 0, text.Length);
                text = text[colStart..];
            }
            else if (lineNum == end && norm.EndColumn.HasValue)
            {
                int colEnd = Math.Clamp(norm.EndColumn.Value, 0, text.Length);
                text = text[..colEnd];
            }

            if (lineNum > start)
            {
                sb.AppendLine();
            }
            sb.Append(text);
        }

        return Task.FromResult(sb.ToString());
    }

    public CacheStats GetCacheStats() => _pageCache.GetStats();

    private TextLine[] GetOrLoadPage(int pageIndex)
    {
        if (_pageCache.TryGet(pageIndex, out var cached) && cached is not null)
        {
            return cached;
        }

        using var span = ViewerTelemetry.StartSpan("PagedTextFileSource.LoadPage", $"page={pageIndex}");
        int startIdx = pageIndex * _pageSize;
        int endIdx = Math.Min(LineCount, startIdx + _pageSize);
        int count = endIdx - startIdx;
        var page = new TextLine[count];

        lock (_ioLock)
        {
            using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 16384);
            stream.Position = _lineOffsets[startIdx];
            using var reader = new StreamReader(stream, _encoding, detectEncodingFromByteOrderMarks: false);

            for (int i = 0; i < count; i++)
            {
                string lineText = reader.ReadLine() ?? string.Empty;
                page[i] = new TextLine(startIdx + i + 1, lineText, _lineOffsets[startIdx + i]);
            }
        }

        _pageCache.Set(pageIndex, page);
        return page;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pageCache.Clear();
    }
}
