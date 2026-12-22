namespace TinyFileViewer.Domain;

/// <summary>
/// Metadata describing an opened file.
/// </summary>
public sealed record FileMetadata(
    string FilePath,
    string FileName,
    string Extension,
    long SizeBytes,
    string EncodingName,
    FileKind Kind,
    int LineCount,
    DateTime LastModifiedUtc);
