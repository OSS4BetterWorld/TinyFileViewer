# R0025: Column Visibility Toggle & Per-File Display Range (CSV, XLSX)

## User Request
> in XLSX, CSV:
> - allow user to toggle column visible
> - allow user to config display range ( rows, columns ) for each file

## Scope
- `Domain/AppDataModels.cs`: Add `TabularViewConfig` and `CsvViewConfigs` / `XlsxViewConfigs` dictionaries on `AppDataState`.
- `Application/Interfaces/CoreInterfaces.cs`: Add `Get/SaveCsvViewConfig` and `Get/SaveXlsxViewConfig`.
- `Infrastructure/Persistence/JsonAppDataStore.cs`: Implement persistence + snapshot serialization.
- `Application/Services/TabularDisplayRangeService.cs`: Pure-C# row range slicing, column visibility evaluation, and config normalization.
- `Presentation/Controls/TabularRangeDialog.xaml` & `.xaml.cs`: Compact theme-aware dialog for configuring 1-based inclusive row/column display ranges with Reset.
- `Presentation/Controls/CsvViewerControl.xaml` & `.xaml.cs`: Add `Columns ▾` checkable dropdown, `Range…` button, and `Hide Column(s)` context menu item.
- `Presentation/Controls/XlsxViewerControl.xaml` & `.xaml.cs`: Add `Columns ▾` checkable dropdown, `Range…` button, and `Hide Column(s)` context menu item (persisted per file + sheet).
- `tests/TinyFileViewer.Tests/TabularDisplayRangeServiceTests.cs` & `AppDataStoreTests.cs`: Unit tests for range slicing, column visibility, and persistence.
- `testcases/TC_R0025_TabularColumnsAndRange/scenario.md`: Manual UI verification scenario.
