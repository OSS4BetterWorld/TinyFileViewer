# R0018 - Support SQLite DB File

## User Request
> support SQLite db file

## Classification
- **Intent**: Feature addition — add built-in viewing and read-only querying support for SQLite database files (`.db`, `.sqlite`, `.sqlite3`, `.db3`, `.s3db`).
- **Working Scope**:
  - `Domain/` (`FileKind.cs`, `SqliteModels.cs`)
  - `Application/` (`CoreInterfaces.cs`, `FileTypeDetector.cs`)
  - `Infrastructure/` (`SqliteDatabaseReader.cs`)
  - `Presentation/` (`SqliteViewerControl.xaml`, `SqliteViewerControl.xaml.cs`)
  - `MainWindow.xaml.cs` (file open dialog filter & `FileKind.Sqlite` viewer wiring)
  - `TinyFileViewer.csproj` (`Microsoft.Data.Sqlite` package)
  - `tests/TinyFileViewer.Tests/SqliteDatabaseReaderTests.cs`
  - `testcases/TC0018/scenario.md`
