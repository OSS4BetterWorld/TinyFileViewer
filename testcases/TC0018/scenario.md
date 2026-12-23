# TC0018 - SQLite Database File Viewer

## Requirement
Support opening and inspecting SQLite database files (`.db`, `.sqlite`, `.sqlite3`, `.db3`, `.s3db`) in read-only mode.

## Steps
1. Launch TinyFileViewer and open a `.db` or `.sqlite` file (via Open File dialog or double-click/CLI arg).
2. Verify `FileTypeDetector` classifies the file as `FileKind.Sqlite` and opens `SqliteViewerControl`.
3. Verify the left sidebar lists all user tables (`TBL`) and views (`VIEW`) with row counts, and selecting one shows its columns (`PK`, type, `NN`).
4. Verify the DataGrid displays paginated rows, `(NULL)` for null values, `<BLOB N bytes>` for binary blobs, and supports filtering, pagination (`Prev`/`Next`/page size), zoom (`Ctrl+Wheel` / toolbar), and clipboard copy.
5. Toggle **SQL Query**, execute a `SELECT` query (`F5`), and verify results render; attempt a write statement (`DELETE`/`INSERT`) and verify it is rejected by read-only mode.

## Expected Result
Database schema and rows render cleanly without modifying the database file, and all unit tests in `SqliteDatabaseReaderTests` pass.
