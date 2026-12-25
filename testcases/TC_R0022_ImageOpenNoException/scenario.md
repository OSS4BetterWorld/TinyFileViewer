# TC_R0022_ImageOpenNoException

## Requirement
Opening an image file (e.g. `.png`, `.jpg`, `.ico`, etc.) must not throw an exception during viewer initialization or image loading.

## Automated Coverage
- `tests/TinyFileViewer.Tests/ImageViewerControlTests.cs::ImageViewerControl_ConstructAndLoadImage_DoesNotThrow`

## Steps
1. Load application theme and component resource dictionaries on an STA thread.
2. Construct `new ImageViewerControl()`.
3. Load a valid PNG image via `ImageCacheService.LoadImage` and pass it to `ImageViewerControl.LoadImage`.

## Expected Result
- No exception is thrown during `ImageViewerControl` / `ImageEditorPanelControl` construction or `LoadImage`.
- No preview operation is scheduled before the control is loaded.
- `img_viewer_surface.Source` references the loaded `BitmapSource`.
