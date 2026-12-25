# R0022 Walkthrough

## Root Cause
When opening any image file, `MainWindow.OpenFileAsync` instantiates `new ImageViewerControl()`, which creates `ImageEditorPanelControl` via XAML.

In `ImageEditorPanelControl`'s constructor (`Presentation/Controls/ImageEditorPanelControl.xaml.cs`):
- `InitializeComponent()` ran **before** `_previewTimer` was constructed.
- During `InitializeComponent()`, setting `Minimum="0.2"` on `sld_gamma` (`ImageEditorPanelControl.xaml:290`) coerced the default `Value` from `0.0` to `0.2`, raising `ValueChanged` -> `OnGammaSliderChanged`.
- Because `lbl_tone_gamma` was already instantiated, the null guard passed and `OnGammaSliderChanged` called `SchedulePreview(...)` unconditionally while `_previewTimer` was still `null`, throwing `NullReferenceException` (wrapped in `TargetInvocationException` / `XamlParseException`).

## Fix
- Moved `_previewTimer` initialization before `InitializeComponent()` in `ImageEditorPanelControl()`.
- Added `if (IsLoaded)` guards before `SchedulePreview(...)` in `OnRotateAngleSliderChanged`, `OnBrightnessSliderChanged`, `OnContrastSliderChanged`, `OnSaturationSliderChanged`, `OnHueSliderChanged`, `OnTempSliderChanged`, and `OnGammaSliderChanged` (matching the existing pattern in the other slider handlers).

## Verification
- Added STA regression test `ImageViewerControlTests.ImageViewerControl_ConstructAndLoadImage_DoesNotThrow` in `tests/TinyFileViewer.Tests/ImageViewerControlTests.cs`.
- All 177 tests pass (`dotnet test`).
- Runtime probe verified `MainWindow` creation, `ImageViewerControl` construction, `ImageCacheService.LoadImage` (`512x512` PNG), and `ImageViewerControl.LoadImage` succeed with no exceptions (note: the probe's reflection lookup for `OpenFileAsync` did not match the private method name, so `SetEditModeAsync` and `.ico` loading were not reached in that run).
