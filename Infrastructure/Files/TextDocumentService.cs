using System.IO;
using System.Text;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Full-buffer text document loader and atomic saver that preserves original encoding, BOM, and line endings.
/// </summary>
public sealed class TextDocumentService : ITextDocumentService
{
    public long WarningSizeBytes { get; }
    public long MaxEditableSizeBytes { get; }

    public TextDocumentService(
        long warningSizeBytes = 10 * 1024 * 1024,
        long maxEditableSizeBytes = 50 * 1024 * 1024)
    {
        WarningSizeBytes = warningSizeBytes;
        MaxEditableSizeBytes = maxEditableSizeBytes;
    }

    public async Task<TextDocumentContent> LoadForEditAsync(string filePath, CancellationToken cancellationToken = default)
    {
        string fullPath = Path.GetFullPath(filePath);
        using var span = ViewerTelemetry.StartSpan("TextDocumentService.LoadForEdit", Path.GetFileName(fullPath));

        var fileInfo = new FileInfo(fullPath);
        if (!fileInfo.Exists)
        {
            throw new FileNotFoundException("File not found.", fullPath);
        }

        if (fileInfo.Length > MaxEditableSizeBytes)
        {
            throw new InvalidOperationException(
                $"File is too large for full-buffer editing ({fileInfo.Length / (1024.0 * 1024.0):F1} MB > {MaxEditableSizeBytes / (1024.0 * 1024.0):F0} MB limit).");
        }

        await using var stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite,
            65536,
            FileOptions.Asynchronous);

        var (encoding, hasBom) = DetectEncodingAndBom(stream);
        using var reader = new StreamReader(stream, encoding, detectEncodingFromByteOrderMarks: false);
        string rawText = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        LineEndingStyle lineEnding = DetectLineEnding(rawText);

        // Normalize to Environment.NewLine for WPF TextBox consistency; restored to LineEnding on save
        string editorText = NormalizeLineEndings(rawText, Environment.NewLine);

        return new TextDocumentContent(
            fullPath,
            editorText,
            encoding.WebName,
            hasBom,
            lineEnding,
            fileInfo.Length);
    }

    public async Task SaveAsync(TextDocumentContent document, string targetPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        string fullTarget = Path.GetFullPath(targetPath);
        using var span = ViewerTelemetry.StartSpan("TextDocumentService.Save", Path.GetFileName(fullTarget));

        Encoding encoding = CreateEncoding(document.EncodingWebName, document.HasBom);
        string eol = document.LineEnding switch
        {
            LineEndingStyle.Lf => "\n",
            LineEndingStyle.Cr => "\r",
            _ => "\r\n"
        };

        string contentToWrite = NormalizeLineEndings(document.Text, eol);
        string directory = Path.GetDirectoryName(fullTarget) ?? Environment.CurrentDirectory;
        Directory.CreateDirectory(directory);

        string tempPath = Path.Combine(directory, $".{Path.GetFileName(fullTarget)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.Asynchronous))
            await using (var writer = new StreamWriter(fs, encoding))
            {
                await writer.WriteAsync(contentToWrite.AsMemory(), cancellationToken).ConfigureAwait(false);
                await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            File.Move(tempPath, fullTarget, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { /* ignore cleanup error */ }
            }
            throw;
        }
    }

    public TextReplaceResult ReplaceAll(string source, string find, string replace, bool matchCase)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(find))
        {
            return new TextReplaceResult(source ?? string.Empty, 0);
        }

        StringComparison comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var sb = new StringBuilder(source.Length);
        int index = 0;
        int count = 0;

        while (true)
        {
            int found = source.IndexOf(find, index, comparison);
            if (found < 0)
            {
                sb.Append(source, index, source.Length - index);
                break;
            }

            sb.Append(source, index, found - index);
            sb.Append(replace ?? string.Empty);
            index = found + find.Length;
            count++;
        }

        return new TextReplaceResult(count == 0 ? source : sb.ToString(), count);
    }

    private static (Encoding Encoding, bool HasBom) DetectEncodingAndBom(FileStream stream)
    {
        byte[] bom = new byte[4];
        int read = stream.Read(bom, 0, 4);

        if (read >= 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF)
        {
            stream.Position = 3;
            return (new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), true);
        }
        if (read >= 4 && bom[0] == 0xFF && bom[1] == 0xFE && bom[2] == 0x00 && bom[3] == 0x00)
        {
            stream.Position = 4;
            return (new UTF32Encoding(bigEndian: false, byteOrderMark: true), true);
        }
        if (read >= 2 && bom[0] == 0xFF && bom[1] == 0xFE)
        {
            stream.Position = 2;
            return (new UnicodeEncoding(bigEndian: false, byteOrderMark: true), true);
        }
        if (read >= 2 && bom[0] == 0xFE && bom[1] == 0xFF)
        {
            stream.Position = 2;
            return (new UnicodeEncoding(bigEndian: true, byteOrderMark: true), true);
        }

        stream.Position = 0;
        return (new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), false);
    }

    private static Encoding CreateEncoding(string webName, bool hasBom)
    {
        string lower = (webName ?? "utf-8").ToLowerInvariant();
        return lower switch
        {
            "utf-8" => new UTF8Encoding(encoderShouldEmitUTF8Identifier: hasBom),
            "utf-16" or "utf-16le" => new UnicodeEncoding(bigEndian: false, byteOrderMark: hasBom),
            "utf-16be" => new UnicodeEncoding(bigEndian: true, byteOrderMark: hasBom),
            "utf-32" or "utf-32le" => new UTF32Encoding(bigEndian: false, byteOrderMark: hasBom),
            "utf-32be" => new UTF32Encoding(bigEndian: true, byteOrderMark: hasBom),
            _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: hasBom)
        };
    }

    private static LineEndingStyle DetectLineEnding(string text)
    {
        int crlf = 0;
        int lf = 0;
        int cr = 0;

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r')
            {
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    crlf++;
                    i++;
                }
                else
                {
                    cr++;
                }
            }
            else if (c == '\n')
            {
                lf++;
            }
        }

        if (crlf == 0 && lf == 0 && cr == 0)
        {
            return Environment.NewLine == "\r\n" ? LineEndingStyle.CrLf : LineEndingStyle.Lf;
        }

        if (crlf >= lf && crlf >= cr) return LineEndingStyle.CrLf;
        if (lf >= cr) return LineEndingStyle.Lf;
        return LineEndingStyle.Cr;
    }

    private static string NormalizeLineEndings(string text, string targetEol)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        string lfOnly = text.Replace("\r\n", "\n").Replace("\r", "\n");
        return targetEol == "\n" ? lfOnly : lfOnly.Replace("\n", targetEol);
    }
}
