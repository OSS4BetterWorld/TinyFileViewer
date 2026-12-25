using TinyFileViewer.Domain;
using TinyFileViewer.Infrastructure.Parsing;
using Xunit;

namespace TinyFileViewer.Tests;

public class SqlQueryAnalyzerTests
{
    private readonly SqlQueryAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_EmptyOrWhitespace_ReturnsEmpty()
    {
        Assert.Empty(_analyzer.Analyze("").SelectPairs);
        Assert.Empty(_analyzer.Analyze("   \r\n  ").WherePairs);
    }

    [Fact]
    public void Analyze_SelectAliasesAndColumns_ExtractsKeyValuePairs()
    {
        const string sql = """
            SELECT
                u.id AS user_id,
                'active' AS status,
                100 AS limit_val,
                COUNT(*) total_count,
                email
            FROM users u
            WHERE u.is_active = 1;
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Equal(5, result.SelectPairs.Count);
        Assert.Equal(("user_id", "u.id"), (result.SelectPairs[0].Key, result.SelectPairs[0].DisplayValue));
        Assert.Equal(("status", "'active'"), (result.SelectPairs[1].Key, result.SelectPairs[1].DisplayValue));
        Assert.Equal(("limit_val", "100"), (result.SelectPairs[2].Key, result.SelectPairs[2].DisplayValue));
        Assert.Equal(("total_count", "COUNT(*)"), (result.SelectPairs[3].Key, result.SelectPairs[3].DisplayValue));
        Assert.Equal(("email", "(column)"), (result.SelectPairs[4].Key, result.SelectPairs[4].DisplayValue));
    }

    [Fact]
    public void Analyze_SelectDistinctTopAndTSqlAssignment_ExtractsCleanly()
    {
        const string sql = """
            SELECT DISTINCT TOP (10)
                user_id = u.id,
                full_name = COALESCE(u.first_name, 'N/A')
            FROM users u;
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Equal(2, result.SelectPairs.Count);
        Assert.Equal(("user_id", "u.id"), (result.SelectPairs[0].Key, result.SelectPairs[0].DisplayValue));
        Assert.Equal(("full_name", "COALESCE(u.first_name, 'N/A')"), (result.SelectPairs[1].Key, result.SelectPairs[1].DisplayValue));
    }

    [Fact]
    public void Analyze_WhereVariousOperators_ExtractsFieldsAndValues()
    {
        const string sql = """
            SELECT id
            FROM orders
            WHERE status = 'paid'
              AND amount >= 250.50
              AND customer_id IN (10, 20, 30)
              AND deleted_at IS NULL
              AND notes LIKE '%urgent%'
              AND created_at BETWEEN '2026-01-01' AND '2026-12-31'
              AND tenant_id = @tenantId;
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Equal(7, result.WherePairs.Count);
        Assert.Equal(("status", "'paid'"), (result.WherePairs[0].Key, result.WherePairs[0].DisplayValue));
        Assert.Equal(("amount", ">= 250.50"), (result.WherePairs[1].Key, result.WherePairs[1].DisplayValue));
        Assert.Equal(("customer_id", "IN (10, 20, 30)"), (result.WherePairs[2].Key, result.WherePairs[2].DisplayValue));
        Assert.Equal(("deleted_at", "IS NULL"), (result.WherePairs[3].Key, result.WherePairs[3].DisplayValue));
        Assert.Equal(("notes", "LIKE '%urgent%'"), (result.WherePairs[4].Key, result.WherePairs[4].DisplayValue));
        Assert.Equal(("created_at", "BETWEEN '2026-01-01' AND '2026-12-31'"), (result.WherePairs[5].Key, result.WherePairs[5].DisplayValue));
        Assert.Equal(("tenant_id", "@tenantId"), (result.WherePairs[6].Key, result.WherePairs[6].DisplayValue));
    }

    [Fact]
    public void Analyze_IgnoresCommentsAndKeywordsInsideStrings()
    {
        const string sql = """
            -- SELECT fake_col FROM fake_table WHERE x = 1
            /*
               WHERE ignored_field = 'nope'
            */
            SELECT 'SELECT a WHERE b = 1' AS note
            FROM logs
            WHERE level = 'ERROR';
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Single(result.SelectPairs);
        Assert.Equal("note", result.SelectPairs[0].Key);
        Assert.Equal("'SELECT a WHERE b = 1'", result.SelectPairs[0].DisplayValue);

        Assert.Single(result.WherePairs);
        Assert.Equal("level", result.WherePairs[0].Key);
        Assert.Equal("'ERROR'", result.WherePairs[0].DisplayValue);
    }

    [Fact]
    public void Analyze_MultipleStatementsAndParenthesizedOr_ExtractsAllPairs()
    {
        const string sql = """
            SELECT id FROM a WHERE (role = 'admin' OR role = 'owner') AND active = 1;
            SELECT name AS item_name FROM b WHERE price <> 0;
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Equal(2, result.SelectPairs.Count);
        Assert.Equal(1, result.SelectPairs[0].StatementIndex);
        Assert.Equal(2, result.SelectPairs[1].StatementIndex);

        Assert.Equal(4, result.WherePairs.Count);
        Assert.Equal("role", result.WherePairs[0].Key);
        Assert.Equal("'admin'", result.WherePairs[0].DisplayValue);
        Assert.Equal("role", result.WherePairs[1].Key);
        Assert.Equal("'owner'", result.WherePairs[1].DisplayValue);
        Assert.Equal("active", result.WherePairs[2].Key);
        Assert.Equal("1", result.WherePairs[2].DisplayValue);
        Assert.Equal("price", result.WherePairs[3].Key);
        Assert.Equal("<> 0", result.WherePairs[3].DisplayValue);
    }

    [Fact]
    public void Analyze_InsertWithColumnsAndMultipleValueTuples_ExtractsPairs()
    {
        const string sql = """
            INSERT INTO dbo.users (id, username, status, created_at)
            VALUES
                (1, 'alice', 'active', NOW()),
                (2, 'bob', 'pending', '2026-12-25');
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Equal(8, result.InsertPairsList.Count);
        Assert.Equal(SqlClauseKind.Insert, result.InsertPairsList[0].Clause);
        Assert.Equal(("id", "1"), (result.InsertPairsList[0].Key, result.InsertPairsList[0].DisplayValue));
        Assert.Equal(("username", "'alice'"), (result.InsertPairsList[1].Key, result.InsertPairsList[1].DisplayValue));
        Assert.Equal(("status", "'active'"), (result.InsertPairsList[2].Key, result.InsertPairsList[2].DisplayValue));
        Assert.Equal(("created_at", "NOW()"), (result.InsertPairsList[3].Key, result.InsertPairsList[3].DisplayValue));
        Assert.Equal(("id", "2"), (result.InsertPairsList[4].Key, result.InsertPairsList[4].DisplayValue));
        Assert.Equal(("username", "'bob'"), (result.InsertPairsList[5].Key, result.InsertPairsList[5].DisplayValue));
        Assert.Equal(("status", "'pending'"), (result.InsertPairsList[6].Key, result.InsertPairsList[6].DisplayValue));
        Assert.Equal(("created_at", "'2026-12-25'"), (result.InsertPairsList[7].Key, result.InsertPairsList[7].DisplayValue));
    }

    [Fact]
    public void Analyze_InsertWithoutColumnsAndSetSyntaxAndInsertSelect_ExtractsCleanly()
    {
        const string sql = """
            INSERT INTO items VALUES (10, 'widget');
            INSERT INTO settings SET k = 'theme', v = 'dark';
            INSERT INTO archive (id, name)
            SELECT u.id, u.name AS user_name
            FROM users u
            WHERE u.archived = 1;
            """;

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.Equal(4, result.InsertPairsList.Count);
        Assert.Equal(("col_1", "10"), (result.InsertPairsList[0].Key, result.InsertPairsList[0].DisplayValue));
        Assert.Equal(("col_2", "'widget'"), (result.InsertPairsList[1].Key, result.InsertPairsList[1].DisplayValue));
        Assert.Equal(("k", "'theme'"), (result.InsertPairsList[2].Key, result.InsertPairsList[2].DisplayValue));
        Assert.Equal(("v", "'dark'"), (result.InsertPairsList[3].Key, result.InsertPairsList[3].DisplayValue));

        Assert.Equal(2, result.SelectPairs.Count);
        Assert.Single(result.WherePairs);
        Assert.Equal(("u.archived", "1"), (result.WherePairs[0].Key, result.WherePairs[0].DisplayValue));
    }

    [Fact]
    public void Analyze_BulkInsert_CapsPairsPerClauseAndMarksTruncated()
    {
        var tuples = string.Join(",\n", Enumerable.Range(1, 300).Select(i => $"({i}, 'user_{i}', 'active')"));
        string sql = $"INSERT INTO users (id, name, status) VALUES\n{tuples};";

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.True(result.IsTruncated);
        Assert.Equal(SqlQueryAnalyzer.MaxPairsPerClause, result.InsertPairsList.Count);
    }

    [Fact]
    public void Analyze_HugeStringValue_TruncatesFormattedValue()
    {
        string bigLiteral = new('x', SqlQueryAnalyzer.MaxFormattedValueLength * 4);
        string sql = $"INSERT INTO docs (id, body) VALUES (1, '{bigLiteral}');";

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.True(result.IsTruncated);
        Assert.Equal(2, result.InsertPairsList.Count);
        Assert.Equal(SqlQueryAnalyzer.MaxFormattedValueLength + 1, result.InsertPairsList[1].DisplayValue.Length);
        Assert.EndsWith("…", result.InsertPairsList[1].DisplayValue);
    }

    [Fact]
    public void Analyze_InputExceedingMaxChars_StopsEarlyAndMarksTruncated()
    {
        string padding = new(' ', SqlQueryAnalyzer.MaxInputChars + 1000);
        string sql = $"SELECT id FROM users;{padding}SELECT hidden FROM other;";

        SqlQueryInsights result = _analyzer.Analyze(sql);

        Assert.True(result.IsTruncated);
        Assert.Single(result.SelectPairs);
        Assert.Equal("id", result.SelectPairs[0].Key);
    }
}
