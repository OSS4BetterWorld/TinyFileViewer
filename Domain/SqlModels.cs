namespace TinyFileViewer.Domain;

/// <summary>
/// SQL clause from which a field/value pair was extracted.
/// </summary>
public enum SqlClauseKind
{
    Select = 0,
    Where = 1,
    Insert = 2
}

/// <summary>
/// Represents a field/key and its associated value or expression extracted from a SQL SELECT, INSERT, or WHERE clause.
/// </summary>
public sealed record SqlFieldValuePair(
    SqlClauseKind Clause,
    string Key,
    string Value,
    int StatementIndex = 1,
    int LineNumber = 1,
    string? Operator = null)
{
    public string DisplayValue =>
        string.IsNullOrEmpty(Operator) || Operator == "="
            ? Value
            : string.IsNullOrEmpty(Value)
                ? Operator
                : $"{Operator} {Value}";

    public string ClauseLabel => Clause switch
    {
        SqlClauseKind.Select => "SELECT",
        SqlClauseKind.Insert => "INSERT",
        _ => "WHERE"
    };
}

/// <summary>
/// Aggregated SELECT, INSERT, and WHERE key-value insights extracted from a SQL document.
/// </summary>
public sealed record SqlQueryInsights(
    IReadOnlyList<SqlFieldValuePair> SelectPairs,
    IReadOnlyList<SqlFieldValuePair> WherePairs,
    IReadOnlyList<SqlFieldValuePair>? InsertPairs = null,
    bool IsTruncated = false)
{
    public static SqlQueryInsights Empty { get; } = new([], [], [], false);

    public IReadOnlyList<SqlFieldValuePair> InsertPairsList => InsertPairs ?? [];

    public int TotalCount => SelectPairs.Count + InsertPairsList.Count + WherePairs.Count;
}
