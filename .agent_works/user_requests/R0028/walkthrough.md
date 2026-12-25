# R0028 Walkthrough — Text Viewer Attention Lines

## Summary
Added `AttentionLines` support to the text viewer so users can mark important 1-based line numbers per **file name** (shared across all files with the same name), automatically highlight & compare them against a source file, and apply them by source line index using `Shift+V` (Paste) or `Shift+I` (Insert).

## Changes Made
- **Domain**:
  - [TextAttentionModels.cs](file:///d:/DEV/vibelab/TinyFileViewer/Domain/TextAttentionModels.cs): Added `TextAttentionConfig`, `AttentionLineComparisonStatus`, `AttentionLineApplyMode`, `AttentionLineCompareSummary`, and `AttentionLineApplyResult`.
  - [AppDataModels.cs](file:///d:/DEV/vibelab/TinyFileViewer/Domain/AppDataModels.cs): Added `TextAttentionConfigs` dictionary keyed by file name (case-insensitive).
- **Persistence**:
  - [CoreInterfaces.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Interfaces/CoreInterfaces.cs): Added `GetTextAttentionConfig` and `SaveTextAttentionConfig` to `IAppDataStore`.
  - [JsonAppDataStore.cs](file:///d:/DEV/vibelab/TinyFileViewer/Infrastructure/Persistence/JsonAppDataStore.cs): Implemented persistence, normalization, snapshot serialization, and rename migration for `SourceFilePath`.
- **Service**:
  - [TextAttentionService.cs](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/TextAttentionService.cs): Pure service with `ParseLineNumbersSpec`, `FormatLineNumbersSpec`, `CompareLines`, and `ApplyAttentionLines` (`Paste` overwrites with blank padding if needed; `Insert` processes indices ascending so each inserted line lands at its exact 1-based source line index; preserves line endings and trailing newline).
- **Themes**:
  - [DarkTheme.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Themes/DarkTheme.xaml) & [LightTheme.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Themes/LightTheme.xaml): Added `AttentionLineBgBrush`, `AttentionLineBorderBrush`, `AttentionLineMatchBgBrush`, `AttentionLineMatchBorderBrush`, `AttentionLineDiffBgBrush`, `AttentionLineDiffBorderBrush`.
- **UI**:
  - [AttentionLinesDialog.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/AttentionLinesDialog.xaml) & [AttentionLinesDialog.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/AttentionLinesDialog.xaml.cs): Dialog to edit line numbers/ranges and select/clear the source file.
  - [TextFileViewerControl.xaml](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TextFileViewerControl.xaml) & [TextFileViewerControl.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TextFileViewerControl.xaml.cs): Added toolbar buttons (`Attention Lines`, status badge, `Paste Attn`, `Insert Attn`), context menu items, automatic line highlighting with left border & tooltips, `Shift+V` (Paste) and `Shift+I` (Insert) shortcuts (guarded so typing uppercase `V`/`I` inside `TextBox` controls is unaffected).
  - [MainWindow.xaml.cs](file:///d:/DEV/vibelab/TinyFileViewer/MainWindow.xaml.cs): Wired `_appDataStore`, open same-name tab source resolution, cross-tab sync on config change / save / rename, and window-level `Shift+V`/`Shift+I` forwarding in View Mode when focus is not inside a `TextBox`.
- **Tests & Docs**:
  - [TextAttentionServiceTests.cs](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/TextAttentionServiceTests.cs): 8 new unit tests covering parsing, formatting, comparison, source self-check, Paste with padding, Insert at exact source indices, CRLF/trailing-newline preservation, and `JsonAppDataStore` persistence.
  - [scenario.md](file:///d:/DEV/vibelab/TinyFileViewer/testcases/TC_R0028_TextAttentionLines/scenario.md): Test scenario documentation.

## Verification
- `dotnet test tests\TinyFileViewer.Tests\TinyFileViewer.Tests.csproj --no-restore`: **Passed 248 / 248** (0 failed, 0 skipped).
