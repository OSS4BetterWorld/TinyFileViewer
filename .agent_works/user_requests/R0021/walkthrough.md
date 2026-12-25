# R0021 Walkthrough

## Changes Made
1. **Domain Models (`Domain/MultiFileCompareModels.cs`)**
   - Added `CompareGroupMode` (`All`, `SameType`, `SameName`), `MultiDiffCell`, `MultiDiffRow`, `MultiFileDiffSummary`, `MultiTextDiffResult`, and `MultiBinaryEntry`.
2. **Grouping Selector (`Application/Services/CompareTargetSelector.cs`)**
   - Selects opened files matching `All`, `SameType` (via `IFileTypeDetector.Detect` / `FileKind`), or `SameName` (case-insensitive `Path.GetFileName`).
3. **Multi-File Compare Service (`Application/Services/MultiFileCompareService.cs`)**
   - Composes the existing pairwise `IFileCompareService` to align N text files against a selectable baseline, compute per-file summaries and hunk indices, and compute SHA-256 metadata for binary/mixed/image comparisons.
4. **Multi-File Compare Control (`Presentation/Controls/MultiFileCompareControl.xaml` & `.xaml.cs`)**
   - Theme-aware (Dark & Light) N-column side-by-side virtualized diff viewer with baseline selector, `Ignore Whitespace`, `Ignore Case`, `Only Diffs`, hunk navigation (`Prev`/`Next`, `F7`/`Shift+F7`), summary chips with one-click `2-Way` drill-down, image gallery mode, and binary metadata mode.
5. **Tab Context Menu (`MainWindow.xaml.cs`)**
   - Added `Compare All (N)`, `Compare All Same Type (K)`, and `Compare All Same Name (M)` with dynamic counts, tooltips, and disabled state when fewer than 2 files match.
   - Wired `OpenMultiCompareTab`, `ActivateTab` header text, and `F7`/`Shift+F7` navigation.
6. **Tests & Testcase**
   - Added `tests/TinyFileViewer.Tests/MultiFileCompareTests.cs` and `testcases/TC_R0021_CompareAllContextMenu/scenario.md`.
