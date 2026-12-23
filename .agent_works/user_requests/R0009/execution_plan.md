# Execution Plan - R0009: Multi-Color Highlighting

## Objective
Allow users to select multiple highlight colors when highlighting CSV cells/rows and Markdown sections, while maintaining backward compatibility with existing saved highlights and adhering to Clean Architecture.

## Architecture & Design
- **Domain**:
  - Reuse `PinnedFileHighlightPalette` (`Presets`, `NormalizeHex`, `GetDisplayName`) as the single source of truth for highlight color presets.
  - Extend `CsvHighlightData` with `HighlightedRowColors` (`Dictionary<int, string>`) and `HighlightedCellColors` (`List<CsvColoredCell>`).
  - Extend `MarkdownHighlightData` with `HighlightedBlockColors` (`Dictionary<int, string>`) and `HighlightedLineColors` (`Dictionary<int, string>`).
  - Keep `HighlightedRows`, `HighlightedCells`, `HighlightedBlocks`, `HighlightedLines` for backward compatibility.
- **Infrastructure**:
  - Update `JsonAppDataStore.GetCsvHighlights` / `SaveCsvHighlights` and `GetMarkdownHighlights` / `SaveMarkdownHighlights` to persist and clone the new color collections.
- **Presentation**:
  - Add a shared `HighlightBrushHelper` (or `CreateTranslucentBrush(string? hex, Brush? fallback)`) in `Presentation/Controls` so `CsvViewerControl` and `MarkdownViewerControl` don't duplicate brush creation logic.
  - Add a color selector `ComboBox` (`sc_combo`) with color swatches to `CsvViewerControl.xaml` and `MarkdownViewerControl.xaml`.
  - Update toggle logic: if target items are unhighlighted or have a different color, apply the selected color; if all have the same selected color, remove the highlight.

## Verification
- Add unit tests in `tests/TinyFileViewer.Tests/AppDataStoreTests.cs` for saving/reloading multi-color CSV and Markdown highlights and backward compatibility.
- Run `dotnet test` and `dotnet build` to verify all tests pass with zero errors.
