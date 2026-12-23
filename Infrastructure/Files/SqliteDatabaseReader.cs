using System.Diagnostics;
using System.Globalization;
using System.IO;
using Microsoft.Data.Sqlite;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Files;

/// <summary>
/// Reads SQLite database schemas, table/view rows, and read-only queries using Microsoft.Data.Sqlite.
/// </summary>
public sealed class SqliteDatabaseReader : ISqliteDatabaseReader
{
    static SqliteDatabaseReader()
    {
        SQLitePCL.Batteries_V2.Init();
    }

    public Task<SqliteDatabaseSummary> ReadSummaryAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);
        return Task.Run(() => ReadSummary(filePath, cancellationToken), cancellationToken);
    }

    public Task<SqliteQueryResult> ReadTableRowsAsync(
        string filePath,
        string tableName,
        int offset = 0,
        int limit = 500,
        string? filterText = null,
        CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);
        if (string.IsNullOrWhiteSpace(tableName))
        {
            throw new ArgumentException("Table name cannot be empty.", nameof(tableName));
        }

        int safeOffset = Math.Max(0, offset);
        int safeLimit = Math.Clamp(limit, 1, 5000);
        return Task.Run(() => ReadTableRows(filePath, tableName, safeOffset, safeLimit, filterText, cancellationToken), cancellationToken);
    }

    public Task<SqliteQueryResult> ExecuteReadOnlyQueryAsync(
        string filePath,
        string sql,
        int limit = 1000,
        CancellationToken cancellationToken = default)
    {
        ValidateFilePath(filePath);
        if (string.IsNullOrWhiteSpace(sql))
        {
            throw new ArgumentException("SQL query cannot be empty.", nameof(sql));
        }

        int safeLimit = Math.Clamp(limit, 1, 10000);
        return Task.Run(() => ExecuteReadOnlyQuery(filePath, sql, safeLimit, cancellationToken), cancellationToken);
    }

    private static void ValidateFilePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be empty.", nameof(filePath));
        }
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("SQLite database file not found.", filePath);
        }
    }

    private static SqliteConnection OpenReadOnlyConnection(string filePath)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = filePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        return connection;
    }

    private static string QuoteIdentifier(string identifier)
        => $"\"{identifier.Replace("\"", "\"\"")}\"";

    private static SqliteDatabaseSummary ReadSummary(string filePath, CancellationToken cancellationToken)
    {
        using var span = ViewerTelemetry.StartSpan("SqliteDatabaseReader.ReadSummary", Path.GetFileName(filePath));
        var fileInfo = new FileInfo(filePath);
        using var connection = OpenReadOnlyConnection(filePath);

        var objects = new List<(string Name, string Type, string? Sql)>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT name, type, sql
                FROM sqlite_master
                WHERE type IN ('table', 'view')
                  AND name NOT LIKE 'sqlite_%'
                ORDER BY CASE type WHEN 'table' THEN 0 ELSE 1 END, name COLLATE NOCASE;
                """;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();
                objects.Add((
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetString(2)));
            }
        }

        var tables = new List<SqliteTableSchema>();
        var views = new List<SqliteTableSchema>();

        foreach (var (name, type, sql) in objects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var columns = ReadColumns(connection, name);
            long rowCount = TryCountRows(connection, name);
            var schema = new SqliteTableSchema(name, type, rowCount, columns, sql);
            if (string.Equals(type, "view", StringComparison.OrdinalIgnoreCase))
            {
                views.Add(schema);
            }
            else
            {
                tables.Add(schema);
            }
        }

        return new SqliteDatabaseSummary(filePath, fileInfo.Length, tables, views);
    }

    private static IReadOnlyList<SqliteColumnInfo> ReadColumns(SqliteConnection connection, string tableName)
    {
        var columns = new List<SqliteColumnInfo>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"PRAGMA table_info({QuoteIdentifier(tableName)});";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
            string type = reader.IsDBNull(2) ? string.Empty : reader.GetString(2);
            bool notNull = !reader.IsDBNull(3) && reader.GetInt64(3) != 0;
            string? defaultValue = reader.IsDBNull(4) ? null : Convert.ToString(reader.GetValue(4), CultureInfo.InvariantCulture);
            bool isPk = !reader.IsDBNull(5) && reader.GetInt64(5) > 0;
            columns.Add(new SqliteColumnInfo(name, type, notNull, isPk, defaultValue));
        }
        return columns;
    }

    private static long TryCountRows(SqliteConnection connection, string objectName)
    {
        try
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT COUNT(*) FROM {QuoteIdentifier(objectName)};";
            object? result = cmd.ExecuteScalar();
            return result is null || result is DBNull ? 0 : Convert.ToInt64(result, CultureInfo.InvariantCulture);
        }
        catch (SqliteException)
        {
            return -1;
        }
    }

    private static SqliteQueryResult ReadTableRows(
        string filePath,
        string tableName,
        int offset,
        int limit,
        string? filterText,
        CancellationToken cancellationToken)
    {
        using var span = ViewerTelemetry.StartSpan("SqliteDatabaseReader.ReadTableRows", tableName);
        var sw = Stopwatch.StartNew();
        using var connection = OpenReadOnlyConnection(filePath);

        if (!ObjectExists(connection, tableName))
        {
            throw new InvalidOperationException($"Table or view '{tableName}' does not exist in this database.");
        }

        var columns = ReadColumns(connection, tableName);
        string quotedTable = QuoteIdentifier(tableName);

        string whereClause = string.Empty;
        string? pattern = null;
        if (!string.IsNullOrWhiteSpace(filterText) && columns.Count > 0)
        {
            pattern = $"%{filterText.Trim()}%";
            var predicates = columns.Select(c => $"CAST({QuoteIdentifier(c.Name)} AS TEXT) LIKE @pattern");
            whereClause = " WHERE " + string.Join(" OR ", predicates);
        }

        long totalMatched;
        using (var countCmd = connection.CreateCommand())
        {
            countCmd.CommandText = $"SELECT COUNT(*) FROM {quotedTable}{whereClause};";
            if (pattern is not null)
            {
                countCmd.Parameters.AddWithValue("@pattern", pattern);
            }
            object? scalar = countCmd.ExecuteScalar();
            totalMatched = scalar is null || scalar is DBNull ? 0 : Convert.ToInt64(scalar, CultureInfo.InvariantCulture);
        }

        using var dataCmd = connection.CreateCommand();
        dataCmd.CommandText = $"SELECT * FROM {quotedTable}{whereClause} LIMIT @limit OFFSET @offset;";
        if (pattern is not null)
        {
            dataCmd.Parameters.AddWithValue("@pattern", pattern);
        }
        dataCmd.Parameters.AddWithValue("@limit", limit);
        dataCmd.Parameters.AddWithValue("@offset", offset);

        var (colNames, rows, _) = ReadResultSet(dataCmd, limit, cancellationToken);
        if (colNames.Count == 0 && columns.Count > 0)
        {
            colNames = columns.Select(c => c.Name).ToList();
        }

        sw.Stop();
        bool isTruncated = offset + rows.Count < totalMatched;
        return new SqliteQueryResult(colNames, rows, totalMatched, sw.ElapsedMilliseconds, isTruncated);
    }

    private static SqliteQueryResult ExecuteReadOnlyQuery(
        string filePath,
        string sql,
        int limit,
        CancellationToken cancellationToken)
    {
        using var span = ViewerTelemetry.StartSpan("SqliteDatabaseReader.ExecuteQuery", Path.GetFileName(filePath));
        var sw = Stopwatch.StartNew();
        using var connection = OpenReadOnlyConnection(filePath);

        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;

        var (colNames, rows, hasMore) = ReadResultSet(cmd, limit, cancellationToken);
        sw.Stop();

        return new SqliteQueryResult(colNames, rows, rows.Count, sw.ElapsedMilliseconds, hasMore);
    }

    private static bool ObjectExists(SqliteConnection connection, string name)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type IN ('table', 'view') AND name = @name LIMIT 1;";
        cmd.Parameters.AddWithValue("@name", name);
        return cmd.ExecuteScalar() is not null;
    }

    private static (IReadOnlyList<string> ColumnNames, IReadOnlyList<string[]> Rows, bool HasMore) ReadResultSet(
        SqliteCommand command,
        int maxRows,
        CancellationToken cancellationToken)
    {
        using var reader = command.ExecuteReader();
        int fieldCount = reader.FieldCount;
        var colNames = new List<string>(fieldCount);
        for (int i = 0; i < fieldCount; i++)
        {
            colNames.Add(reader.GetName(i));
        }

        var rows = new List<string[]>();
        bool hasMore = false;
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (rows.Count >= maxRows)
            {
                hasMore = true;
                break;
            }

            var values = new string[fieldCount];
            for (int i = 0; i < fieldCount; i++)
            {
                values[i] = FormatCellValue(reader, i);
            }
            rows.Add(values);
        }

        return (colNames, rows, hasMore);
    }

    private static string FormatCellValue(SqliteDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return "(NULL)";
        }

        object val = reader.GetValue(ordinal);
        if (val is byte[] bytes)
        {
            return $"<BLOB {bytes.Length:N0} bytes>";
        }

        return Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty;
    }
}
