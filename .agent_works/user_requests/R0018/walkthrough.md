# R0018 Walkthrough - Support SQLite DB File

## Summary of Changes
1. **Dependencies (`TinyFileViewer.csproj`)**:
   - Added `Microsoft.Data.Sqlite.Core` (`8.0.8`) and `SQLitePCLRaw.bundle_green` (`2.1.10`) from the local NuGet cache.
2. **Domain (`Domain/FileKind.cs`, `Domain/SqliteModels.cs`)**:
   - Added `FileKind.Sqlite = 10`.
   - Added `SqliteColumnInfo`, `SqliteTableSchema`, `SqliteQueryResult`, and `SqliteDatabaseSummary`.
3. **Application (`Application/Interfaces/CoreInterfaces.cs`, `Application/Services/FileTypeDetector.cs`)**:
   - Added `ISqliteDatabaseReader` interface.
   - Mapped `.db`, `.sqlite`, `.sqlite3`, `.db3`, `.s3db` to `FileKind.Sqlite`.
4. **Infrastructure (`Infrastructure/Files/SqliteDatabaseReader.cs`)**:
   - Implemented `SqliteDatabaseReader` using `SqliteOpenMode.ReadOnly` and `Pooling = false` so inspected databases are never mutated or left locked.
   - Supports schema & row-count inspection, paginated table/view browsing with parameterized cross-column filtering, `(NULL)` and `<BLOB N bytes>` formatting, and read-only SQL query execution (`ExecuteReadOnlyQueryAsync`).
   - Instrumented with `ViewerTelemetry.StartSpan`.
5. **Presentation (`Presentation/Controls/SqliteViewerControl.xaml`, `.xaml.cs`, `MainWindow.xaml.cs`)**:
   - Created `SqliteViewerControl` implementing `IDocumentViewerControl` with `sc_*` styles and `DynamicResource` theme brushes.
   - Features: tables/views sidebar with row counts, columns/schema inspector (PK, type, NOT NULL), paginated virtualized DataGrid, cross-column filter, collapsible read-only SQL query editor (`F5` / `Ctrl+Enter`), zoom (`Ctrl+Wheel` / toolbar), and clipboard copy.
   - Wired `FileKind.Sqlite` and Open File dialog filters in `MainWindow.xaml.cs`.
6. **Tests & Testcase**:
   - Added `tests/TinyFileViewer.Tests/SqliteDatabaseReaderTests.cs` and `testcases/TC0018/scenario.md`.
   - `dotnet test` passed: **151 / 151** tests passed.
