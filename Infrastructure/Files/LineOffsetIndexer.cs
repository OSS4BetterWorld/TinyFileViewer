using System.IO;
using System.Text;
using TinyFileViewer.Application.Telemetry;

namespace TinyFileViewer.Infrastructure.Files;

public sealed record LineIndexResult(
    IReadOnlyList<long> LineOffsets,
    Encoding Encoding,
    long FileSizeBytes);

/// <summary>
/// Builds a byte-offset index for every line in a file without loading the file into memory.
/// </summary>
public static class LineOffsetIndexer
{
    private const int BufferSize = 65536;

    public static async Task<LineIndexResult> BuildIndexAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        using var span = ViewerTelemetry.StartSpan("LineOffsetIndexer.BuildIndex", Path.GetFileName(filePath));

        await using var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite,
            BufferSize,
            FileOptions.SequentialScan | FileOptions.Asynchronous);

        long fileSize = stream.Length;
        var (encoding, preambleLen) = DetectEncodingAndPreamble(stream);

        if (fileSize <= preambleLen)
        {
            return new LineIndexResult(Array.Empty<long>(), encoding, fileSize);
        }

        // Fast byte-scan for single-byte / UTF-8 encodings
        if (encoding.CodePage == Encoding.UTF8.CodePage || encoding.IsSingleByte)
        {
            var offsets = await ScanUtf8OffsetsAsync(stream, preambleLen, cancellationToken).ConfigureAwait(false);
            span?.SetTag("lineCount", offsets.Count);
            return new LineIndexResult(offsets, encoding, fileSize);
        }

        // Fallback for UTF-16 / UTF-32
        var multiByteOffsets = ScanMultiByteOffsets(filePath, encoding, preambleLen, cancellationToken);
        span?.SetTag("lineCount", multiByteOffsets.Count);
        return new LineIndexResult(multiByteOffsets, encoding, fileSize);
    }

    private static (Encoding Encoding, int PreambleLength) DetectEncodingAndPreamble(FileStream stream)
    {
        byte[] bom = new byte[4];
        int read = stream.Read(bom, 0, 4);
        stream.Position = 0;

        if (read >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
        {
            return (new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), 3);
        }
        if (read >= 2 && bom[0] == 0xFF && bom[1] == 0xFE)
        {
            if (read >= 4 && bom[2] == 0x00 && bom[3] == 0x00)
            {
                return (Encoding.UTF32, 4);
            }
            return (Encoding.Unicode, 2);
        }
        if (read >= 2 && bom[0] == 0xFE && bom[1] == 0xFF)
        {
            return (Encoding.BigEndianUnicode, 2);
        }

        return (new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), 0);
    }

    private static async Task<List<long>> ScanUtf8OffsetsAsync(
        FileStream stream,
        int preambleLen,
        CancellationToken cancellationToken)
    {
        var offsets = new List<long>(1024) { preambleLen };
        stream.Position = preambleLen;

        byte[] buffer = new byte[BufferSize];
        long position = preambleLen;
        int bytesRead;

        while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken).ConfigureAwait(false)) > 0)
        {
            for (int i = 0; i < bytesRead; i++)
            {
                if (buffer[i] == (byte)'\n')
                {
                    long nextOffset = position + i + 1;
                    if (nextOffset < stream.Length)
                    {
                        offsets.Add(nextOffset);
                    }
                }
            }
            position += bytesRead;
        }

        return offsets;
    }

    private static List<long> ScanMultiByteOffsets(
        string filePath,
        Encoding encoding,
        int preambleLen,
        CancellationToken cancellationToken)
    {
        var offsets = new List<long>(256);
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        stream.Position = preambleLen;
        using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: false);

        // For multi-byte encodings, track approximate offsets or line count via StreamReader
        long currentOffset = preambleLen;
        while (!reader.EndOfStream)
        {
            cancellationToken.ThrowIfCancellationRequested();
            offsets.Add(currentOffset);
            string? line = reader.ReadLine();
            if (line is null)
            {
                break;
            }
            currentOffset += encoding.GetByteCount(line) + encoding.GetByteCount(Environment.NewLine);
        }

        return offsets;
    }
}
