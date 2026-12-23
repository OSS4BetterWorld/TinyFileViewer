namespace TinyFileViewer.Domain;

/// <summary>
/// Metadata for a single column in a SQLite table or view.
/// </summary>
public sealed record SqliteColumnInfo(
    string Name,
    string Type,
    bool NotNull,
    bool IsPrimaryKey,
    string? DefaultValue);

/// <summary>
/// Schema and row count summary for a SQLite table or view.
/// </summary>
public sealed record SqliteTableSchema(
    string Name,
    string ObjectType,
    long RowCount,
    IReadOnlyList<SqliteColumnInfo> Columns,
    string? CreateSql);

/// <summary>
/// Tabular result returned from reading a SQLite table or executing a read-only query.
/// </summary>
public sealed record SqliteQueryResult(
    IReadOnlyList<string> ColumnNames,
    IReadOnlyList<string[]> Rows,
    long TotalRowsMatched,
    long ElapsedMs,
    bool IsTruncated);

/// <summary>
/// High-level summary of a SQLite database file.
/// </summary>
public sealed record SqliteDatabaseSummary(
    string FilePath,
    long FileSizeBytes,
    IReadOnlyList<SqliteTableSchema> Tables,
    IReadOnlyList<SqliteTableSchema> Views);
