# Walkthrough - R0009: Multi-Color Highlighting

## Summary of Changes
1. **Domain (`Domain/AppDataModels.cs`)**:
   - Added `CsvColoredCell(int RowIndex, int ColumnIndex, string ColorHex)`.
   - Extended `CsvHighlightData` with `HighlightedRowColors` and `HighlightedCellColors`.
   - Extended `MarkdownHighlightData` with `HighlightedLineColors` and `HighlightedBlockColors`.
2. **Persistence (`Infrastructure/Persistence/JsonAppDataStore.cs`)**:
   - Updated `GetCsvHighlights`, `SaveCsvHighlights`, `GetMarkdownHighlights`, and `SaveMarkdownHighlights` to persist and restore per-item highlight colors while preserving backward compatibility.
3. **Presentation**:
   - Created `Presentation/Controls/HighlightBrushHelper.cs` for shared translucent brush creation and color selector `ComboBox` setup using `PinnedFileHighlightPalette.Presets`.
   - Updated `Presentation/Controls/CsvViewerControl.xaml` and `CsvViewerControl.xaml.cs` with `cmb_csv_highlight_color` and multi-color cell/row highlighting.
   - Updated `Presentation/Controls/MarkdownViewerControl.xaml` and `MarkdownViewerControl.xaml.cs` with `cmb_md_highlight_color` and multi-color section highlighting.
4. **Tests (`tests/TinyFileViewer.Tests/AppDataStoreTests.cs`)**:
   - Updated `CsvHighlights_SaveAndReload_PersistsRowsAndCells` and `MarkdownHighlights_SaveAndReload_PersistsLinesAndBlocks` to verify multi-color persistence.
   - Ran `dotnet test` (exit code 0).
