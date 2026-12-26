using TinyFileViewer.Domain;
using TinyFileViewer.Presentation.Virtualization;
using Xunit;

namespace TinyFileViewer.Tests;

public class VirtualizingSqlFieldListTests
{
    [Fact]
    public void EmptyLists_ReturnsZeroCount()
    {
        var list = new VirtualizingSqlFieldList([], [], []);

        Assert.Equal(0, list.Count);
        Assert.Equal(0, list.PairCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => list[0]);
    }

    [Fact]
    public void AllThreeSections_ExposesHeadersAndPairsInOrder()
    {
        var select = new[] { new SqlFieldValuePair(SqlClauseKind.Select, "id", "u.id", 1, 5) };
        var insert = new[]
        {
            new SqlFieldValuePair(SqlClauseKind.Insert, "name", "'alice'", 1, 5),
            new SqlFieldValuePair(SqlClauseKind.Insert, "role", "'admin'", 1, 5)
        };
        var where = new[] { new SqlFieldValuePair(SqlClauseKind.Where, "active", "1", 1, 5) };

        var list = new VirtualizingSqlFieldList(select, insert, where);

        Assert.Equal(7, list.Count);
        Assert.Equal(4, list.PairCount);

        Assert.True(list[0].IsHeader);
        Assert.Equal("SELECT (1)", list[0].HeaderText);
        Assert.Equal("id", list[1].Key);
        Assert.Equal(SqlClauseKind.Select, list[1].Clause);

        Assert.True(list[2].IsHeader);
        Assert.Equal("INSERT (2)", list[2].HeaderText);
        Assert.Equal("name", list[3].Key);
        Assert.Equal("role", list[4].Key);

        Assert.True(list[5].IsHeader);
        Assert.Equal("WHERE (1)", list[5].HeaderText);
        Assert.Equal("active", list[6].Key);
        Assert.Equal(5, list[6].LineNumber);
    }

    [Fact]
    public void OnlyInsertSection_OmitsEmptyHeaders()
    {
        var insert = Enumerable.Range(1, 500)
            .Select(i => new SqlFieldValuePair(SqlClauseKind.Insert, $"col_{i}", i.ToString(), 1, 10))
            .ToList();

        var list = new VirtualizingSqlFieldList([], insert, []);

        Assert.Equal(501, list.Count);
        Assert.Equal(500, list.PairCount);
        Assert.True(list[0].IsHeader);
        Assert.Equal("INSERT (500)", list[0].HeaderText);
        Assert.Equal("col_1", list[1].Key);
        Assert.Equal("col_500", list[500].Key);
    }
}
