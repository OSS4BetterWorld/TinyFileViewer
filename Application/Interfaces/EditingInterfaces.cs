using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Interfaces;

/// <summary>
/// Loads and saves full text documents while preserving encoding, BOM, and line-ending style.
/// </summary>
public interface ITextDocumentService
{
    long WarningSizeBytes { get; }
    long MaxEditableSizeBytes { get; }

    Task<TextDocumentContent> LoadForEditAsync(string filePath, CancellationToken cancellationToken = default);
    Task SaveAsync(TextDocumentContent document, string targetPath, CancellationToken cancellationToken = default);
    TextReplaceResult ReplaceAll(string source, string find, string replace, bool matchCase);
}

/// <summary>
/// Strategy interface for a single pure-pixel image editing operation.
/// </summary>
public interface IImageOperation
{
    string Id { get; }
    string DisplayName { get; }
    ImageOperationCategory Category { get; }
    string Description { get; }
    RawImageBuffer Apply(RawImageBuffer source, ImageOperationOptions options);
}

/// <summary>
/// Registry/Factory for discovering and invoking registered image operations by ID or category.
/// </summary>
public interface IImageOperationRegistry
{
    IReadOnlyList<IImageOperation> All { get; }
    IReadOnlyList<IImageOperation> GetByCategory(ImageOperationCategory category);
    IImageOperation GetRequired(string operationId);
    RawImageBuffer Execute(string operationId, RawImageBuffer source, ImageOperationOptions options);
}

/// <summary>
/// Converts between UI bitmap representations and pure <see cref="RawImageBuffer"/>, and persists images to disk.
/// </summary>
public interface IImageCodecService
{
    RawImageBuffer FromBitmapSource(object bitmapSource);
    object ToBitmapSource(RawImageBuffer buffer);
    void SaveToFile(RawImageBuffer buffer, string filePath, int jpegQuality = 92);
    bool FormatSupportsAlpha(string filePath);
}
