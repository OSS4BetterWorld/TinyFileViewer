# R0028 Execution Plan

## Architecture & Design Patterns
- **Separation of Concerns (Clean Architecture)**: All parsing, comparison, and line-index paste/insert logic lives in `Application/Services/TextAttentionService.cs` with zero WPF dependencies, making it directly unit-testable.
- **Persistence Abstraction**: Extend existing `IAppDataStore` / `JsonAppDataStore` with `GetTextAttentionConfig` and `SaveTextAttentionConfig` keyed by file name (case-insensitive).
- **Observer / Coordinator Pattern**: `TextFileViewerControl` exposes `AttentionConfigChanged` and `RequestResolveAttentionSource` callbacks so `MainWindow` can synchronize all open tabs sharing the same file name without tight coupling.
- **Theme Resource Pattern**: Use `DynamicResource` brushes (`AttentionLineBgBrush`, `AttentionLineMatchBgBrush`, `AttentionLineDiffBgBrush`, `AttentionLineBorderBrush`, `AttentionLineMatchBorderBrush`, `AttentionLineDiffBorderBrush`) defined in both `DarkTheme.xaml` and `LightTheme.xaml`.

## Key Edge Cases
1. `Shift+V` / `Shift+I` must NOT fire when focus is inside a `TextBox` (so typing uppercase `V`/`I` works normally).
2. `Insert` mode processes attention line numbers in **ascending** order so each inserted line lands at its exact 1-based source line index.
3. If the target file has fewer lines than a requested attention line index, pad with blank lines up to the target position.
4. Preserve original encoding, BOM, and line-ending style (`CRLF`/`LF`/`CR`) via `ITextDocumentService`.
5. Ignore source comparison when viewing the source file itself; show a clear `Source` badge instead.
6. Refresh all open same-name tabs whenever attention lines, source file, or file contents change.
