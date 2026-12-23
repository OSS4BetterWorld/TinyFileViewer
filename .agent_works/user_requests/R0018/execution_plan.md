# R0018 Execution Plan - Support SQLite DB File

## Architecture & Design Patterns
- **Clean Architecture**:
  - **Domain**: `FileKind.Sqlite`, immutable records (`SqliteColumnInfo`, `SqliteTableSchema`, `SqliteQueryResult`, `SqliteDatabaseSummary`).
  - **Application**: `ISqliteDatabaseReader` interface and `FileTypeDetector` extension mapping (`.db`, `.sqlite`, `.sqlite3`, `.db3`, `.s3db`).
  - **Infrastructure**: `SqliteDatabaseReader` using `Microsoft.Data.Sqlite` in `SqliteOpenMode.ReadOnly` with OpenTelemetry `ViewerTelemetry.StartSpan` instrumentation.
  - **Presentation**: `SqliteViewerControl` implementing `IDocumentViewerControl`, following `sc_*` style classes and `DynamicResource` theme brushes.
- **Safety**: All connections opened with `SqliteOpenMode.ReadOnly` so inspected databases are never mutated. Identifiers are safely quoted and filter patterns are parameterized.

## Tasks
1. **T0001**: Add `Microsoft.Data.Sqlite` package, `FileKind.Sqlite`, `SqliteModels.cs`, and `ISqliteDatabaseReader`.
2. **T0002**: Implement `SqliteDatabaseReader` and register `.db`/`.sqlite`/`.sqlite3`/`.db3`/`.s3db` in `FileTypeDetector`.
3. **T0003**: Create `SqliteViewerControl.xaml` / `.xaml.cs` and wire `FileKind.Sqlite` + file dialog filter in `MainWindow.xaml.cs`.
4. **T0004**: Add `SqliteDatabaseReaderTests.cs`, `testcases/TC0018/scenario.md`, run `dotnet test`, and commit.
