# Execution Plan — R0007

## Architecture & Design Decisions
1. **Clean Architecture & Zero External Dependencies**:
   - **Domain**: `TextEditingModels.cs` (`LineEndingStyle`, `TextDocumentContent`, `TextReplaceResult`) and `ImageEditingModels.cs` (`RawImageBuffer` BGRA32, `ImageOperationCategory`, `ImageOperationOptions`, `ImageColor`).
   - **Application**: `EditingInterfaces.cs` (`ITextDocumentService`, `IImageOperation`, `IImageOperationRegistry`, `IImageCodecService`) and `ImageEditHistory.cs` (bounded Memento undo/redo stack with dirty tracking).
   - **Infrastructure**:
     - `TextDocumentService` (encoding/BOM & EOL preservation, atomic save, Find & Replace).
     - `WpfImageCodecService` (WIC PNG/JPEG/BMP/GIF/TIFF save, `BitmapSource` <-> `RawImageBuffer`).
     - `ImageOperationRegistry` + 20 pure-C# `IImageOperation` Strategy implementations across Geometry, Background, Tone & Color, Color Effects, and Filters.
     - `LruCache.Remove` & `ImageCacheService.Invalidate`.
   - **Presentation**:
     - `IEditableDocumentControl` interface.
     - `TextFileViewerControl`, `MarkdownViewerControl`, `CsvViewerControl` Edit Mode support.
     - `ImageEditorPanelControl` + `ImageViewerControl` Edit Mode (selection sync, eyedropper, transparency checkerboard, live preview, compare original).
     - `MainWindow` global Edit Mode toggle (`Ctrl+E`), `Ctrl+S`/`Ctrl+Shift+S`, per-tab edit & dirty indicators, Save/Discard/Cancel guards, and source refresh on save.
2. **UI & Theme Compliance**:
   - All new controls declare `x:Name` and `sc_*` styles/tags and adapt dynamically to Dark & Light themes.
3. **Observability**:
   - `ViewerTelemetry.StartSpan(...)` instrumentation on text saves, image operations, and image saves.

## Steps
1. **T0001**: Create Domain models, Application editing interfaces, `ImageEditHistory`, and cache invalidation.
2. **T0002**: Implement `TextDocumentService`, `WpfImageCodecService`, `ImageOperationRegistry`, and all 20 image operations.
3. **T0003**: Add theme styles and implement Edit Mode in `TextFileViewerControl`, `MarkdownViewerControl`, and `CsvViewerControl`.
4. **T0004**: Implement `ImageEditorPanelControl`, upgrade `ImageViewerControl`, and integrate Edit Mode into `MainWindow`.
5. **T0005**: Write comprehensive xUnit tests + testcases (`TC011`, `TC012`), run build/test suite, generate reports & walkthrough, and commit.
