# R0025 Walkthrough: Column Visibility Toggle & Per-File Display Range (CSV, XLSX)

## Changes Summary

### 1. Per-File Persistence
- Added `TabularViewConfig` (`HiddenColumns`, `StartRow`, `EndRow`, `StartColumn`, `EndColumn`) and `CsvViewConfigs` / `XlsxViewConfigs` to [`Domain/AppDataModels.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Domain/AppDataModels.cs).
- Added `GetCsvViewConfig` / `SaveCsvViewConfig` and `GetXlsxViewConfig` / `SaveXlsxViewConfig` to [`Application/Interfaces/CoreInterfaces.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Application/Interfaces/CoreInterfaces.cs) and [`Infrastructure/Persistence/JsonAppDataStore.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Infrastructure/Persistence/JsonAppDataStore.cs) (included in `BuildSerializationSnapshot()`).

### 2. Range & Column Visibility Engine
- Added [`Application/Services/TabularDisplayRangeService.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Application/Services/TabularDisplayRangeService.cs):
  - `ApplyRowRange` composes 1-based inclusive row ranges with optional search filter indices.
  - `IsColumnVisible` combines column range, manually hidden columns, and optional column search filters.
  - `TryParseOptionalRange` validates dialog inputs cleanly.
  - `FormatConfigSummary` formats active settings (e.g., `Rows 1–50 | Cols 2–end | 2 hidden`) for the viewer info badge.

### 3. Display Range Dialog
- Added theme-aware [`Presentation/Controls/TabularRangeDialog.xaml`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TabularRangeDialog.xaml) and [`.xaml.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/TabularRangeDialog.xaml.cs) with 1-based inclusive Start/End Row & Column fields, inline validation, and **Reset to All**.

### 4. CSV & XLSX Viewer Integration
- Updated [`CsvViewerControl.xaml`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/CsvViewerControl.xaml) / [`.xaml.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/CsvViewerControl.xaml.cs) and [`XlsxViewerControl.xaml`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/XlsxViewerControl.xaml) / [`.xaml.cs`](file:///d:/DEV/vibelab/TinyFileViewer/Presentation/Controls/XlsxViewerControl.xaml.cs):
  - Added **Columns ▾** toolbar button (`btn_csv_columns`, `btn_xlsx_columns`) opening a checkable column list with **Show All Columns** / **Hide All Columns**.
  - Added **Range…** toolbar button (`btn_csv_range`, `btn_xlsx_range`) opening `TabularRangeDialog`.
  - Added **Hide Selected Column(s)** and **Show All Columns** to each grid's context menu.
  - Settings persist automatically per file (CSV) or per file + sheet (XLSX).
  - R0024 selection copy/save exports automatically respect the active visible rows and columns.

### 5. Verification
- Added [`tests/TinyFileViewer.Tests/TabularDisplayRangeServiceTests.cs`](file:///d:/DEV/vibelab/TinyFileViewer/tests/TinyFileViewer.Tests/TabularDisplayRangeServiceTests.cs) covering row range slicing, filter intersection, column visibility composition, input validation, summary formatting, and `JsonAppDataStore` persistence round-trip.
- Added manual UI scenario [`testcases/TC_R0025_TabularColumnsAndRange/scenario.md`](file:///d:/DEV/vibelab/TinyFileViewer/testcases/TC_R0025_TabularColumnsAndRange/scenario.md).
- `dotnet test --filter "FullyQualifiedName~Tabular"`: **32 passed, 0 failed**.
