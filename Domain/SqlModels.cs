namespace TinyFileViewer.Domain;

/// <summary>
/// SQL clause from which a field/value pair was extracted.
/// </summary>
public enum SqlClauseKind
{
    Select = 0,
    Where = 1
}

/// <summary>
/// Represents a field/key and its associated value or expression extracted from a SQL SELECT or WHERE clause.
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

    public string ClauseLabel => Clause == SqlClauseKind.Select ? "SELECT" : "WHERE";
}

/// <summary>
/// Aggregated SELECT and WHERE key-value insights extracted from a SQL document.
/// </summary>
public sealed record SqlQueryInsights(
    IReadOnlyList<SqlFieldValuePair> SelectPairs,
    IReadOnlyList<SqlFieldValuePair> WherePairs)
{
    public static SqlQueryInsights Empty { get; } = new([], []);

    public int TotalCount => SelectPairs.Count + WherePairs.Count;
}
