using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.ImageProcessing.Operations;

namespace TinyFileViewer.Infrastructure.ImageProcessing;

/// <summary>
/// Central Strategy Registry hosting all 20 built-in image editing operations.
/// New operations can be registered without modifying existing viewer or editor code.
/// </summary>
public sealed class ImageOperationRegistry : IImageOperationRegistry
{
    private readonly List<IImageOperation> _operations;
    private readonly Dictionary<string, IImageOperation> _byId;

    public IReadOnlyList<IImageOperation> All => _operations;

    public ImageOperationRegistry()
    {
        _operations =
        [
            // Geometry (5)
            new CropOperation(),
            new ResizeOperation(),
            new Rotate90Operation(),
            new RotateFreeOperation(),
            new FlipOperation(),

            // Background & Canvas (3)
            new RemoveBackgroundOperation(),
            new FillBackgroundOperation(),
            new AddBorderOperation(),

            // Tone & Color (7)
            new BrightnessOperation(),
            new ContrastOperation(),
            new SaturationOperation(),
            new HueShiftOperation(),
            new ColorTemperatureOperation(),
            new GammaOperation(),
            new AutoEnhanceOperation(),

            // Color Effects (3)
            new GrayscaleOperation(),
            new SepiaOperation(),
            new InvertColorsOperation(),

            // Filters & Retouch (2)
            new GaussianBlurOperation(),
            new SharpenOperation()
        ];

        _byId = _operations.ToDictionary(op => op.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<IImageOperation> GetByCategory(ImageOperationCategory category) =>
        _operations.Where(op => op.Category == category).ToList();

    public IImageOperation GetRequired(string operationId)
    {
        if (_byId.TryGetValue(operationId, out var op))
        {
            return op;
        }
        throw new KeyNotFoundException($"Image operation '{operationId}' is not registered.");
    }

    public RawImageBuffer Execute(string operationId, RawImageBuffer source, ImageOperationOptions options)
    {
        var op = GetRequired(operationId);
        using var span = ViewerTelemetry.StartSpan("ImageOperation.Apply", $"{op.Id} ({source.Width}x{source.Height})");
        return op.Apply(source, options ?? ImageOperationOptions.Default);
    }
}
