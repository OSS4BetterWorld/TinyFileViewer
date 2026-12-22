# Walkthrough — R0007: Edit Mode (Text Editing & 20 Image Operations)

## Summary of Changes

### 1. Global Edit Mode Toggle & Unsaved-Changes Lifecycle
- Added `ToggleButton x:Name="btn_edit_mode"` (`Edit Mode: OFF` / `Edit Mode: ON`) in `MainWindow.xaml` with keyboard shortcuts:
  - `Ctrl+E` — Toggle Edit Mode for the active tab
  - `Ctrl+S` — Save changes atomically
  - `Ctrl+Shift+S` — Save As
- Added `IEditableDocumentControl` (`Presentation/Controls/IEditableDocumentControl.cs`) implemented by all 4 document viewers (`TextFileViewerControl`, `MarkdownViewerControl`, `CsvViewerControl`, `ImageViewerControl`).
- Per-tab edit state & dirty indicators (`● filename` on tab pill, `* filename` on window title) with Save / Discard / Cancel prompts when exiting Edit Mode, closing a dirty tab, or closing the window.
- Saving a file automatically refreshes the underlying `PagedTextFileSource`, `VirtualizedCsvSource`, or `ImageCacheService` entry so View Mode immediately reflects saved edits.

### 2. Text Editing Mode (Text, Code, Markdown, CSV)
- **Domain & Infrastructure**: `TextEditingModels.cs` and `TextDocumentService.cs` preserve original encoding (`UTF-8`, `UTF-8 BOM`, `UTF-16 LE/BE`, `UTF-32`), detect dominant line endings (`CRLF`, `LF`, `CR`), enforce large-file safety guards (10 MB warning / 50 MB max), and perform atomic temp-file writes.
- **`TextFileViewerControl`**: Switches seamlessly between virtualized `ListBox` (View Mode) and themed `TextBox` (`sc_text_editor`) with synced line-number gutter, Word Wrap toggle, Undo/Redo, Revert, and inline Find & Replace (`Replace`, `Replace All`, `Match Case`).
- **`MarkdownViewerControl`**: Adds a `Split Preview` toggle in Edit Mode with a 250 ms debounced live rendered `FlowDocumentScrollViewer` pane beside the editor.
- **`CsvViewerControl`**: Switches to raw CSV text editing in Edit Mode and re-indexes `VirtualizedCsvSource` into the virtualized `DataGrid` upon saving.

### 3. Image Editing Mode — 20 Pure-C# Operations
- **Architecture**:
  - `RawImageBuffer` (pure BGRA32 domain model, WPF-independent for headless unit testing).
  - `IImageOperation` Strategy interface + `ImageOperationRegistry` (open for extension without modifying viewer code) + `ViewerTelemetry` OpenTelemetry spans.
  - `ImageEditHistory` bounded Memento stack (25 snapshots) with accurate `IsDirty` revision tracking.
  - `WpfImageCodecService` for WIC encoding (`PNG`, `JPEG`, `BMP`, `GIF`, `TIFF`) and `ImageCacheService.Invalidate` (+ `BitmapCreateOptions.IgnoreImageCache` fix).
- **20 Implemented Operations**:
  - *Geometry (5)*: Crop, Resize, Rotate 90°/180°, Rotate Angle (-180°..180°), Flip H/V.
  - *Background & Canvas (3)*: Remove Background (Edge Flood-Fill & Global Color Key + Eyedropper + Tolerance + Edge Feathering), Fill Background, Add Border.
  - *Tone & Color (7)*: Brightness, Contrast, Saturation, Hue Shift, Color Temperature, Gamma/Exposure, Auto Enhance (1%–99% histogram stretch).
  - *Color Effects (3)*: Grayscale (Rec. 709), Sepia (intensity slider), Invert Colors.
  - *Filters & Retouch (2)*: Gaussian Blur (full image or selected region), Sharpen / Unsharp Mask (full image or selected region).
- **UI (`ImageEditorPanelControl` + `ImageViewerControl`)**: Collapsible 310 px right-hand sidebar (`sc_editor_panel`) with Dark/Light theme support, transparency checkerboard canvas, debounced live slider previews, press-and-hold Compare Original, canvas selection sync, Eyedropper pixel picking, `Ctrl+Z`/`Ctrl+Y` Undo/Redo, and PNG alpha-preservation prompt when saving transparent edits to `.jpg`/`.bmp`.

## Verification
- **Automated Tests**: `dotnet test tests/TinyFileViewer.Tests/TinyFileViewer.Tests.csproj --no-restore` — **92/92 passed** (62 existing + 30 new editing tests covering `TextDocumentService`, all 20 image operations, `ImageEditHistory`, and `WpfImageCodecService` / `ImageCacheService`).
- **Release Build**: `dotnet build TinyFileViewer.csproj -c Release --no-restore` — succeeded with 0 errors.
- **Test Scenarios**: Added `testcases/TC011/scenario.md` and `testcases/TC012/scenario.md`.
