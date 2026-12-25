# R0028 — Text Viewer AttentionLines

## Request
Update text viewer:
- Allow user to set `AttentionLines`: attention lines will be highlighted automatically and compared between files (with the same name).
- `SHIFT + V`: auto copy attention lines (from source file) and **Paste** (overwrite) to current view file (by source line index).
- `SHIFT + I`: auto copy attention lines (from source file) and **Insert** to current view file (by source line index).

## Scope
- `Domain/TextAttentionModels.cs` & `Domain/AppDataModels.cs`: Models for per-filename `AttentionLines` configuration, comparison status/summary, and apply mode/result.
- `Application/Interfaces/CoreInterfaces.cs` & `Infrastructure/Persistence/JsonAppDataStore.cs`: Persist `TextAttentionConfigs` keyed by file name (case-insensitive) in `appdata.json`.
- `Application/Services/TextAttentionService.cs`: Pure service for parsing/formatting line specs, comparing attention lines against a source file, and applying `Paste`/`Insert` by 1-based source line index.
- `Presentation/Themes/DarkTheme.xaml` & `LightTheme.xaml`: Theme-aware brushes for attention lines (`NoSource`, `Match`, `Different`).
- `Presentation/Controls/TextFileViewerControl.xaml` & `.xaml.cs`: Toolbar/context menu controls, `AttentionLines` dialog/prompt, automatic highlighting & comparison badge, `Shift+V` (Paste) and `Shift+I` (Insert) shortcuts in View Mode (non-TextBox focus).
- `MainWindow.xaml.cs`: Wire `IAppDataStore` and open same-name tab lookup/sync into `TextFileViewerControl`.
- `tests/TinyFileViewer.Tests/TextAttentionServiceTests.cs` & `AppDataStoreTests.cs`: Comprehensive unit tests.
- `testcases/TC_R0028_TextAttentionLines/scenario.md`: Test scenario documentation.
