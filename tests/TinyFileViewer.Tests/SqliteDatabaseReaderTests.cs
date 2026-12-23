using System.IO;
using Microsoft.Data.Sqlite;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Tests;

public sealed class SqliteDatabaseReaderTests : IDisposable
{
    private readonly string _tempDir;

    public SqliteDatabaseReaderTests()
    {
        SQLitePCL.Batteries_V2.Init();
        _tempDir = Path.Combine(Path.GetTempPath(), $"TinyFileViewer_SqliteTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("sample.db")]
    [InlineData("sample.sqlite")]
    [InlineData("sample.sqlite3")]
    [InlineData("sample.db3")]
    [InlineData("sample.s3db")]
    [InlineData("SAMPLE.DB")]
    public void FileTypeDetector_DetectsSqliteExtensions(string fileName)
    {
        var detector = new FileTypeDetector();
        Assert.Equal(FileKind.Sqlite, detector.Detect(fileName));
    }

    [Fact]
    public async Task ReadSummaryAsync_ReadsTablesViewsColumnsAndCounts()
    {
        string dbPath = CreateSampleDatabase("summary.db");
        var reader = new SqliteDatabaseReader();

        SqliteDatabaseSummary summary = await reader.ReadSummaryAsync(dbPath);

        Assert.Equal(dbPath, summary.FilePath);
        Assert.True(summary.FileSizeBytes > 0);
        Assert.Single(summary.Tables);
        Assert.Single(summary.Views);

        var users = summary.Tables[0];
        Assert.Equal("users", users.Name);
        Assert.Equal("table", users.ObjectType);
        Assert.Equal(5, users.RowCount);
        Assert.Equal(4, users.Columns.Count);
        Assert.True(users.Columns[0].IsPrimaryKey);
        Assert.Equal("id", users.Columns[0].Name);
        Assert.True(users.Columns[1].NotNull);

        var activeView = summary.Views[0];
        Assert.Equal("active_users", activeView.Name);
        Assert.Equal("view", activeView.ObjectType);
        Assert.Equal(3, activeView.RowCount);
    }

    [Fact]
    public async Task ReadTableRowsAsync_SupportsPaginationFilterNullAndBlob()
    {
        string dbPath = CreateSampleDatabase("rows.db");
        var reader = new SqliteDatabaseReader();

        SqliteQueryResult page1 = await reader.ReadTableRowsAsync(dbPath, "users", offset: 0, limit: 2);
        Assert.Equal(4, page1.ColumnNames.Count);
        Assert.Equal(2, page1.Rows.Count);
        Assert.Equal(5, page1.TotalRowsMatched);
        Assert.True(page1.IsTruncated);
        Assert.Equal("Alice", page1.Rows[0][1]);

        SqliteQueryResult page3 = await reader.ReadTableRowsAsync(dbPath, "users", offset: 4, limit: 2);
        Assert.Single(page3.Rows);
        Assert.False(page3.IsTruncated);
        Assert.Equal("(NULL)", page3.Rows[0][2]);
        Assert.Equal("<BLOB 3 bytes>", page3.Rows[0][3]);

        SqliteQueryResult filtered = await reader.ReadTableRowsAsync(dbPath, "users", offset: 0, limit: 10, filterText: "charlie");
        Assert.Single(filtered.Rows);
        Assert.Equal("Charlie", filtered.Rows[0][1]);
    }

    [Fact]
    public async Task ExecuteReadOnlyQueryAsync_AllowsSelectAndBlocksWrites()
    {
        string dbPath = CreateSampleDatabase("query.db");
        var reader = new SqliteDatabaseReader();

        SqliteQueryResult result = await reader.ExecuteReadOnlyQueryAsync(
            dbPath,
            "SELECT name FROM users WHERE id <= 2 ORDER BY id;",
            limit: 10);

        Assert.Equal(["name"], result.ColumnNames);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("Alice", result.Rows[0][0]);
        Assert.Equal("Bob", result.Rows[1][0]);

        await Assert.ThrowsAsync<SqliteException>(() =>
            reader.ExecuteReadOnlyQueryAsync(dbPath, "DELETE FROM users;"));
    }

    private string CreateSampleDatabase(string fileName)
    {
        string dbPath = Path.Combine(_tempDir, fileName);
        string connStr = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        }.ToString();

        using var conn = new SqliteConnection(connStr);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE users (
                id INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                note TEXT,
                payload BLOB
            );
            INSERT INTO users (id, name, note, payload) VALUES
                (1, 'Alice', 'active', X'0102'),
                (2, 'Bob', 'active', NULL),
                (3, 'Charlie', 'inactive', NULL),
                (4, 'Diana', 'active', NULL),
                (5, 'Eve', NULL, X'AABBCC');
            CREATE VIEW active_users AS
                SELECT id, name FROM users WHERE note = 'active';
            """;
        cmd.ExecuteNonQuery();

        return dbPath;
    }
}
