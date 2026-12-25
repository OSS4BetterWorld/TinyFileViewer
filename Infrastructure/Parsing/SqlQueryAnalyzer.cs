using System.Text;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Parsing;

/// <summary>
/// Extracts key-value pairs for mentioned fields and their values from SQL SELECT and WHERE clauses.
/// </summary>
public sealed class SqlQueryAnalyzer : ISqlQueryAnalyzer
{
    public const int MaxInputChars = 512_000;
    public const int MaxTokens = 50_000;
    public const int MaxPairsPerClause = 500;
    public const int MaxFormattedValueLength = 500;

    private enum TokenKind
    {
        Word,
        String,
        QuotedIdentifier,
        Number,
        Operator,
        OpenParen,
        CloseParen,
        Comma,
        Dot,
        Semicolon
    }

    private readonly record struct SqlToken(TokenKind Kind, string Text, int Line);

    private static readonly HashSet<string> SelectTerminators = new(StringComparer.OrdinalIgnoreCase)
    {
        "FROM", "INTO", "WHERE", "GROUP", "HAVING", "ORDER", "UNION", "INTERSECT", "EXCEPT",
        "LIMIT", "OFFSET", "FETCH", "FOR", "WINDOW"
    };

    private static readonly HashSet<string> WhereTerminators = new(StringComparer.OrdinalIgnoreCase)
    {
        "GROUP", "HAVING", "ORDER", "UNION", "INTERSECT", "EXCEPT",
        "LIMIT", "OFFSET", "FETCH", "FOR", "WINDOW"
    };

    private static readonly HashSet<string> BinaryComparisonOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "=", "!=", "<>", ">=", "<=", ">", "<", "LIKE", "ILIKE", "SIMILAR", "REGEXP", "RLIKE", "~", "~*"
    };

    public SqlQueryInsights Analyze(string sqlText)
    {
        using var span = ViewerTelemetry.StartSpan("Sql.Analyze", $"len={sqlText?.Length ?? 0}");
        if (string.IsNullOrWhiteSpace(sqlText))
        {
            return SqlQueryInsights.Empty;
        }

        List<SqlToken> tokens = Tokenize(sqlText, out bool isTruncated);
        if (tokens.Count == 0)
        {
            return SqlQueryInsights.Empty;
        }

        var selectPairs = new List<SqlFieldValuePair>();
        var insertPairs = new List<SqlFieldValuePair>();
        var wherePairs = new List<SqlFieldValuePair>();

        int statementIndex = 1;
        int i = 0;
        int depth = 0;

        while (i < tokens.Count)
        {
            if (selectPairs.Count >= MaxPairsPerClause &&
                insertPairs.Count >= MaxPairsPerClause &&
                wherePairs.Count >= MaxPairsPerClause)
            {
                isTruncated = true;
                break;
            }

            SqlToken tok = tokens[i];

            if (tok.Kind == TokenKind.OpenParen)
            {
                depth++;
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.CloseParen)
            {
                if (depth > 0) depth--;
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.Semicolon && depth == 0)
            {
                statementIndex++;
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.Word && tok.Text.Equals("SELECT", StringComparison.OrdinalIgnoreCase))
            {
                if (selectPairs.Count < MaxPairsPerClause)
                {
                    i = ParseSelectClause(tokens, i + 1, depth, statementIndex, selectPairs, ref isTruncated);
                    continue;
                }
                isTruncated = true;
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.Word && tok.Text.Equals("INSERT", StringComparison.OrdinalIgnoreCase))
            {
                if (insertPairs.Count < MaxPairsPerClause)
                {
                    i = ParseInsertClause(tokens, i + 1, depth, statementIndex, insertPairs, ref isTruncated);
                    continue;
                }
                isTruncated = true;
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.Word && tok.Text.Equals("WHERE", StringComparison.OrdinalIgnoreCase))
            {
                if (wherePairs.Count < MaxPairsPerClause)
                {
                    i = ParseWhereClause(tokens, i + 1, depth, statementIndex, wherePairs, ref isTruncated);
                    continue;
                }
                isTruncated = true;
                i++;
                continue;
            }

            i++;
        }

        return new SqlQueryInsights(selectPairs, wherePairs, insertPairs, isTruncated);
    }

    private static int ParseSelectClause(
        List<SqlToken> tokens,
        int startIndex,
        int baseDepth,
        int statementIndex,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        int i = startIndex;
        int depth = baseDepth;

        // Skip optional DISTINCT / ALL
        while (i < tokens.Count && tokens[i].Kind == TokenKind.Word &&
               (tokens[i].Text.Equals("DISTINCT", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("ALL", StringComparison.OrdinalIgnoreCase)))
        {
            i++;
        }

        // Skip optional TOP N or TOP (N)
        if (i < tokens.Count && tokens[i].Kind == TokenKind.Word &&
            tokens[i].Text.Equals("TOP", StringComparison.OrdinalIgnoreCase))
        {
            i++;
            if (i < tokens.Count && tokens[i].Kind == TokenKind.OpenParen)
            {
                int topDepth = 1;
                i++;
                while (i < tokens.Count && topDepth > 0)
                {
                    if (tokens[i].Kind == TokenKind.OpenParen) topDepth++;
                    else if (tokens[i].Kind == TokenKind.CloseParen) topDepth--;
                    i++;
                }
            }
            else if (i < tokens.Count && tokens[i].Kind == TokenKind.Number)
            {
                i++;
            }

            if (i < tokens.Count && tokens[i].Kind == TokenKind.Word &&
                tokens[i].Text.Equals("PERCENT", StringComparison.OrdinalIgnoreCase))
            {
                i++;
            }
        }

        var currentItem = new List<SqlToken>();

        while (i < tokens.Count)
        {
            SqlToken tok = tokens[i];

            if (tok.Kind == TokenKind.OpenParen)
            {
                depth++;
                currentItem.Add(tok);
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.CloseParen)
            {
                if (depth == baseDepth)
                {
                    break;
                }
                depth--;
                currentItem.Add(tok);
                i++;
                continue;
            }

            if (depth == baseDepth)
            {
                if (tok.Kind == TokenKind.Semicolon)
                {
                    break;
                }

                if (tok.Kind == TokenKind.Word && SelectTerminators.Contains(tok.Text))
                {
                    break;
                }

                if (tok.Kind == TokenKind.Comma)
                {
                    if (!AddSelectItem(currentItem, statementIndex, output, ref isTruncated))
                    {
                        return i + 1;
                    }
                    currentItem.Clear();
                    i++;
                    continue;
                }
            }

            currentItem.Add(tok);
            i++;
        }

        AddSelectItem(currentItem, statementIndex, output, ref isTruncated);
        return i;
    }

    private static int ParseInsertClause(
        List<SqlToken> tokens,
        int startIndex,
        int baseDepth,
        int statementIndex,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        int i = startIndex;

        // Skip optional modifiers (OR IGNORE / OR REPLACE / IGNORE / LOW_PRIORITY / DELAYED / HIGH_PRIORITY / INTO)
        while (i < tokens.Count && tokens[i].Kind == TokenKind.Word &&
               (tokens[i].Text.Equals("INTO", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("IGNORE", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("OR", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("REPLACE", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("ABORT", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("FAIL", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("ROLLBACK", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("LOW_PRIORITY", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("HIGH_PRIORITY", StringComparison.OrdinalIgnoreCase) ||
                tokens[i].Text.Equals("DELAYED", StringComparison.OrdinalIgnoreCase)))
        {
            i++;
        }

        // Consume table name (e.g. schema.table)
        if (i < tokens.Count && (tokens[i].Kind == TokenKind.Word || tokens[i].Kind == TokenKind.QuotedIdentifier))
        {
            i++;
            while (i + 1 < tokens.Count && tokens[i].Kind == TokenKind.Dot &&
                   (tokens[i + 1].Kind == TokenKind.Word || tokens[i + 1].Kind == TokenKind.QuotedIdentifier))
            {
                i += 2;
            }
        }

        // Optional column list: (col1, col2, ...)
        var columns = new List<string>();
        if (i < tokens.Count && tokens[i].Kind == TokenKind.OpenParen)
        {
            int colStart = i + 1;
            int colEnd = FindMatchingCloseParen(tokens, i);
            if (colEnd > colStart)
            {
                List<List<SqlToken>> colItems = SplitTopLevelCommaItems(tokens, colStart, colEnd);
                foreach (var colTokens in colItems)
                {
                    if (colTokens.Count > 0)
                    {
                        columns.Add(StripIdentifierQuotes(FormatTokens(colTokens)));
                    }
                }
                i = colEnd + 1;
            }
        }

        // Case 1: VALUES / VALUE (v1, v2, ...), (...)
        if (i < tokens.Count && tokens[i].Kind == TokenKind.Word &&
            (tokens[i].Text.Equals("VALUES", StringComparison.OrdinalIgnoreCase) ||
             tokens[i].Text.Equals("VALUE", StringComparison.OrdinalIgnoreCase)))
        {
            i++;
            while (i < tokens.Count)
            {
                if (tokens[i].Kind == TokenKind.OpenParen)
                {
                    int tupleStart = i + 1;
                    int tupleEnd = FindMatchingCloseParen(tokens, i);
                    if (tupleEnd < 0) break;

                    List<List<SqlToken>> values = SplitTopLevelCommaItems(tokens, tupleStart, tupleEnd);
                    for (int idx = 0; idx < values.Count; idx++)
                    {
                        if (output.Count >= MaxPairsPerClause)
                        {
                            isTruncated = true;
                            return tupleEnd + 1;
                        }

                        List<SqlToken> valTokens = values[idx];
                        if (valTokens.Count == 0) continue;

                        string key = idx < columns.Count ? columns[idx] : $"col_{idx + 1}";
                        string val = FormatTokens(valTokens, ref isTruncated);
                        output.Add(new SqlFieldValuePair(SqlClauseKind.Insert, key, val, statementIndex, valTokens[0].Line));
                    }

                    i = tupleEnd + 1;
                    if (output.Count >= MaxPairsPerClause)
                    {
                        if (i < tokens.Count && tokens[i].Kind == TokenKind.Comma)
                        {
                            isTruncated = true;
                        }
                        break;
                    }
                    if (i < tokens.Count && tokens[i].Kind == TokenKind.Comma)
                    {
                        i++;
                        continue;
                    }
                    break;
                }
                break;
            }
            return i;
        }

        // Case 2: MySQL-style INSERT INTO table SET col1 = val1, col2 = val2
        if (i < tokens.Count && tokens[i].Kind == TokenKind.Word &&
            tokens[i].Text.Equals("SET", StringComparison.OrdinalIgnoreCase))
        {
            i++;
            int depth = baseDepth;
            var currentItem = new List<SqlToken>();

            while (i < tokens.Count)
            {
                SqlToken tok = tokens[i];
                if (tok.Kind == TokenKind.OpenParen) { depth++; currentItem.Add(tok); i++; continue; }
                if (tok.Kind == TokenKind.CloseParen)
                {
                    if (depth == baseDepth) break;
                    depth--;
                    currentItem.Add(tok);
                    i++;
                    continue;
                }

                if (depth == baseDepth)
                {
                    if (tok.Kind == TokenKind.Semicolon) break;
                    if (tok.Kind == TokenKind.Word &&
                        (tok.Text.Equals("WHERE", StringComparison.OrdinalIgnoreCase) ||
                         tok.Text.Equals("ON", StringComparison.OrdinalIgnoreCase) ||
                         tok.Text.Equals("RETURNING", StringComparison.OrdinalIgnoreCase)))
                    {
                        break;
                    }
                    if (tok.Kind == TokenKind.Comma)
                    {
                        if (!AddInsertAssignmentItem(currentItem, statementIndex, output, ref isTruncated))
                        {
                            return i + 1;
                        }
                        currentItem.Clear();
                        i++;
                        continue;
                    }
                }

                currentItem.Add(tok);
                i++;
            }

            AddInsertAssignmentItem(currentItem, statementIndex, output, ref isTruncated);
            return i;
        }

        // Case 3: INSERT INTO table [(cols)] SELECT ... -> leave SELECT for the main loop
        return i;
    }

    private static bool AddInsertAssignmentItem(
        List<SqlToken> itemTokens,
        int statementIndex,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        if (itemTokens.Count == 0) return true;
        if (output.Count >= MaxPairsPerClause)
        {
            isTruncated = true;
            return false;
        }

        int eqIndex = FindTopLevelOperator(itemTokens, "=");
        if (eqIndex > 0 && eqIndex < itemTokens.Count - 1)
        {
            string key = StripIdentifierQuotes(FormatTokens(itemTokens.Take(eqIndex), ref isTruncated));
            string val = FormatTokens(itemTokens.Skip(eqIndex + 1), ref isTruncated);
            output.Add(new SqlFieldValuePair(SqlClauseKind.Insert, key, val, statementIndex, itemTokens[0].Line, "="));
        }

        return true;
    }

    private static int FindMatchingCloseParen(List<SqlToken> tokens, int openParenIndex)
    {
        int depth = 0;
        for (int i = openParenIndex; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == TokenKind.OpenParen) depth++;
            else if (tokens[i].Kind == TokenKind.CloseParen)
            {
                depth--;
                if (depth == 0) return i;
            }
        }
        return -1;
    }

    private static List<List<SqlToken>> SplitTopLevelCommaItems(List<SqlToken> tokens, int startInclusive, int endExclusive)
    {
        var items = new List<List<SqlToken>>();
        var current = new List<SqlToken>();
        int depth = 0;

        for (int i = startInclusive; i < endExclusive; i++)
        {
            SqlToken tok = tokens[i];
            if (tok.Kind == TokenKind.OpenParen) { depth++; current.Add(tok); continue; }
            if (tok.Kind == TokenKind.CloseParen) { if (depth > 0) depth--; current.Add(tok); continue; }

            if (depth == 0 && tok.Kind == TokenKind.Comma)
            {
                items.Add(current);
                current = new List<SqlToken>();
                continue;
            }

            current.Add(tok);
        }

        if (current.Count > 0)
        {
            items.Add(current);
        }

        return items;
    }

    private static bool AddSelectItem(
        List<SqlToken> itemTokens,
        int statementIndex,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        if (itemTokens.Count == 0) return true;
        if (output.Count >= MaxPairsPerClause)
        {
            isTruncated = true;
            return false;
        }

        int line = itemTokens[0].Line;

        // 1. Explicit AS alias at depth 0
        int asIndex = FindTopLevelKeyword(itemTokens, "AS");
        if (asIndex > 0 && asIndex < itemTokens.Count - 1)
        {
            string value = FormatTokens(itemTokens.Take(asIndex), ref isTruncated);
            string key = StripIdentifierQuotes(FormatTokens(itemTokens.Skip(asIndex + 1), ref isTruncated));
            output.Add(new SqlFieldValuePair(SqlClauseKind.Select, key, value, statementIndex, line));
            return true;
        }

        // 2. T-SQL style: alias = expression
        int eqIndex = FindTopLevelOperator(itemTokens, "=");
        if (eqIndex > 0 && eqIndex < itemTokens.Count - 1)
        {
            string key = StripIdentifierQuotes(FormatTokens(itemTokens.Take(eqIndex), ref isTruncated));
            string value = FormatTokens(itemTokens.Skip(eqIndex + 1), ref isTruncated);
            output.Add(new SqlFieldValuePair(SqlClauseKind.Select, key, value, statementIndex, line));
            return true;
        }

        // 3. Implicit alias: <expr> <alias>
        if (itemTokens.Count >= 2 && IsImplicitAlias(itemTokens))
        {
            string key = StripIdentifierQuotes(itemTokens[^1].Text);
            string value = FormatTokens(itemTokens.Take(itemTokens.Count - 1), ref isTruncated);
            output.Add(new SqlFieldValuePair(SqlClauseKind.Select, key, value, statementIndex, line));
            return true;
        }

        // 4. Unaliased expression or column
        string expr = FormatTokens(itemTokens, ref isTruncated);
        if (itemTokens.Count == 1 && (itemTokens[0].Kind == TokenKind.String || itemTokens[0].Kind == TokenKind.Number))
        {
            output.Add(new SqlFieldValuePair(SqlClauseKind.Select, "(expr)", expr, statementIndex, line));
            return true;
        }

        string cleanKey = StripIdentifierQuotes(expr);
        output.Add(new SqlFieldValuePair(SqlClauseKind.Select, cleanKey, "(column)", statementIndex, line));
        return true;
    }

    private static bool IsImplicitAlias(List<SqlToken> tokens)
    {
        SqlToken last = tokens[^1];
        if (last.Kind != TokenKind.Word && last.Kind != TokenKind.QuotedIdentifier)
        {
            return false;
        }

        if (last.Kind == TokenKind.Word &&
            (last.Text.Equals("END", StringComparison.OrdinalIgnoreCase) ||
             last.Text.Equals("NULL", StringComparison.OrdinalIgnoreCase) ||
             last.Text.Equals("TRUE", StringComparison.OrdinalIgnoreCase) ||
             last.Text.Equals("FALSE", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        SqlToken prev = tokens[^2];
        return prev.Kind is TokenKind.CloseParen or TokenKind.String or TokenKind.Number or TokenKind.Word or TokenKind.QuotedIdentifier;
    }

    private static int ParseWhereClause(
        List<SqlToken> tokens,
        int startIndex,
        int baseDepth,
        int statementIndex,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        int i = startIndex;
        int depth = baseDepth;
        var whereTokens = new List<SqlToken>();

        while (i < tokens.Count)
        {
            SqlToken tok = tokens[i];

            if (tok.Kind == TokenKind.OpenParen)
            {
                depth++;
                whereTokens.Add(tok);
                i++;
                continue;
            }

            if (tok.Kind == TokenKind.CloseParen)
            {
                if (depth == baseDepth)
                {
                    break;
                }
                depth--;
                whereTokens.Add(tok);
                i++;
                continue;
            }

            if (depth == baseDepth)
            {
                if (tok.Kind == TokenKind.Semicolon)
                {
                    break;
                }

                if (tok.Kind == TokenKind.Word && WhereTerminators.Contains(tok.Text))
                {
                    break;
                }
            }

            whereTokens.Add(tok);
            i++;
        }

        ExtractWherePredicates(whereTokens, statementIndex, output, ref isTruncated);
        return i;
    }

    private static void ExtractWherePredicates(
        List<SqlToken> tokens,
        int statementIndex,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        if (tokens.Count == 0) return;
        if (output.Count >= MaxPairsPerClause)
        {
            isTruncated = true;
            return;
        }

        // Unwrap redundant outer parentheses: e.g. (a = 1 AND b = 2)
        while (HasWrappingParentheses(tokens))
        {
            tokens = tokens.GetRange(1, tokens.Count - 2);
        }

        if (tokens.Count == 0) return;

        List<List<SqlToken>> segments = SplitTopLevelConjunctions(tokens);
        if (segments.Count > 1)
        {
            foreach (var segment in segments)
            {
                if (output.Count >= MaxPairsPerClause)
                {
                    isTruncated = true;
                    break;
                }
                ExtractWherePredicates(segment, statementIndex, output, ref isTruncated);
            }
            return;
        }

        List<SqlToken> pred = segments[0];
        if (pred.Count == 0) return;

        int line = pred[0].Line;

        // Check for NOT (...) wrapper
        if (pred.Count >= 4 &&
            pred[0].Kind == TokenKind.Word && pred[0].Text.Equals("NOT", StringComparison.OrdinalIgnoreCase) &&
            pred[1].Kind == TokenKind.OpenParen &&
            HasWrappingParentheses(pred.GetRange(1, pred.Count - 1)))
        {
            ExtractWherePredicates(pred.GetRange(2, pred.Count - 3), statementIndex, output, ref isTruncated);
            return;
        }

        // Try binary/keyword predicates at depth 0
        if (TryExtractComparisonPredicate(pred, statementIndex, line, output, ref isTruncated))
        {
            return;
        }

        // Fallback: standalone boolean or EXISTS(...)
        string expr = FormatTokens(pred, ref isTruncated);
        output.Add(new SqlFieldValuePair(SqlClauseKind.Where, StripIdentifierQuotes(expr), "(condition)", statementIndex, line));
    }

    private static bool TryExtractComparisonPredicate(
        List<SqlToken> pred,
        int statementIndex,
        int line,
        List<SqlFieldValuePair> output,
        ref bool isTruncated)
    {
        int depth = 0;
        for (int i = 0; i < pred.Count; i++)
        {
            SqlToken tok = pred[i];
            if (tok.Kind == TokenKind.OpenParen) { depth++; continue; }
            if (tok.Kind == TokenKind.CloseParen) { if (depth > 0) depth--; continue; }
            if (depth != 0) continue;

            // IS [NOT] NULL / TRUE / FALSE
            if (tok.Kind == TokenKind.Word && tok.Text.Equals("IS", StringComparison.OrdinalIgnoreCase) && i > 0 && i < pred.Count - 1)
            {
                string key = StripIdentifierQuotes(FormatTokens(pred.Take(i), ref isTruncated));
                string val = FormatTokens(pred.Skip(i + 1), ref isTruncated);
                output.Add(new SqlFieldValuePair(SqlClauseKind.Where, key, val, statementIndex, line, "IS"));
                return true;
            }

            // [NOT] IN (...)
            if (tok.Kind == TokenKind.Word && tok.Text.Equals("IN", StringComparison.OrdinalIgnoreCase) && i > 0 && i < pred.Count - 1)
            {
                bool isNot = i >= 2 && pred[i - 1].Kind == TokenKind.Word && pred[i - 1].Text.Equals("NOT", StringComparison.OrdinalIgnoreCase);
                int keyEnd = isNot ? i - 1 : i;
                if (keyEnd > 0)
                {
                    string key = StripIdentifierQuotes(FormatTokens(pred.Take(keyEnd), ref isTruncated));
                    string val = FormatTokens(pred.Skip(i + 1), ref isTruncated);
                    string op = isNot ? "NOT IN" : "IN";
                    output.Add(new SqlFieldValuePair(SqlClauseKind.Where, key, val, statementIndex, line, op));
                    return true;
                }
            }

            // [NOT] BETWEEN a AND b
            if (tok.Kind == TokenKind.Word && tok.Text.Equals("BETWEEN", StringComparison.OrdinalIgnoreCase) && i > 0 && i < pred.Count - 1)
            {
                bool isNot = i >= 2 && pred[i - 1].Kind == TokenKind.Word && pred[i - 1].Text.Equals("NOT", StringComparison.OrdinalIgnoreCase);
                int keyEnd = isNot ? i - 1 : i;
                if (keyEnd > 0)
                {
                    string key = StripIdentifierQuotes(FormatTokens(pred.Take(keyEnd), ref isTruncated));
                    string val = FormatTokens(pred.Skip(i + 1), ref isTruncated);
                    string op = isNot ? "NOT BETWEEN" : "BETWEEN";
                    output.Add(new SqlFieldValuePair(SqlClauseKind.Where, key, val, statementIndex, line, op));
                    return true;
                }
            }

            // [NOT] LIKE / ILIKE
            if (tok.Kind == TokenKind.Word &&
                (tok.Text.Equals("LIKE", StringComparison.OrdinalIgnoreCase) || tok.Text.Equals("ILIKE", StringComparison.OrdinalIgnoreCase)) &&
                i > 0 && i < pred.Count - 1)
            {
                bool isNot = i >= 2 && pred[i - 1].Kind == TokenKind.Word && pred[i - 1].Text.Equals("NOT", StringComparison.OrdinalIgnoreCase);
                int keyEnd = isNot ? i - 1 : i;
                if (keyEnd > 0)
                {
                    string key = StripIdentifierQuotes(FormatTokens(pred.Take(keyEnd), ref isTruncated));
                    string val = FormatTokens(pred.Skip(i + 1), ref isTruncated);
                    string op = isNot ? $"NOT {tok.Text.ToUpperInvariant()}" : tok.Text.ToUpperInvariant();
                    output.Add(new SqlFieldValuePair(SqlClauseKind.Where, key, val, statementIndex, line, op));
                    return true;
                }
            }

            // Standard operators: =, !=, <>, >=, <=, >, <, etc.
            if ((tok.Kind == TokenKind.Operator || tok.Kind == TokenKind.Word) &&
                BinaryComparisonOperators.Contains(tok.Text) &&
                i > 0 && i < pred.Count - 1)
            {
                string key = StripIdentifierQuotes(FormatTokens(pred.Take(i), ref isTruncated));
                string val = FormatTokens(pred.Skip(i + 1), ref isTruncated);
                output.Add(new SqlFieldValuePair(SqlClauseKind.Where, key, val, statementIndex, line, tok.Text));
                return true;
            }
        }

        return false;
    }

    private static List<List<SqlToken>> SplitTopLevelConjunctions(List<SqlToken> tokens)
    {
        var result = new List<List<SqlToken>>();
        var current = new List<SqlToken>();
        int depth = 0;
        bool inBetween = false;

        for (int i = 0; i < tokens.Count; i++)
        {
            SqlToken tok = tokens[i];

            if (tok.Kind == TokenKind.OpenParen)
            {
                depth++;
                current.Add(tok);
                continue;
            }

            if (tok.Kind == TokenKind.CloseParen)
            {
                if (depth > 0) depth--;
                current.Add(tok);
                continue;
            }

            if (depth == 0 && tok.Kind == TokenKind.Word)
            {
                if (tok.Text.Equals("BETWEEN", StringComparison.OrdinalIgnoreCase))
                {
                    inBetween = true;
                    current.Add(tok);
                    continue;
                }

                if (tok.Text.Equals("AND", StringComparison.OrdinalIgnoreCase))
                {
                    if (inBetween)
                    {
                        inBetween = false;
                        current.Add(tok);
                        continue;
                    }

                    if (current.Count > 0)
                    {
                        result.Add(current);
                        current = new List<SqlToken>();
                    }
                    continue;
                }

                if (tok.Text.Equals("OR", StringComparison.OrdinalIgnoreCase))
                {
                    inBetween = false;
                    if (current.Count > 0)
                    {
                        result.Add(current);
                        current = new List<SqlToken>();
                    }
                    continue;
                }
            }

            current.Add(tok);
        }

        if (current.Count > 0)
        {
            result.Add(current);
        }

        return result.Count == 0 ? [tokens] : result;
    }

    private static bool HasWrappingParentheses(List<SqlToken> tokens)
    {
        if (tokens.Count < 2 || tokens[0].Kind != TokenKind.OpenParen || tokens[^1].Kind != TokenKind.CloseParen)
        {
            return false;
        }

        int depth = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == TokenKind.OpenParen) depth++;
            else if (tokens[i].Kind == TokenKind.CloseParen) depth--;

            if (depth == 0 && i < tokens.Count - 1)
            {
                return false;
            }
        }

        return depth == 0;
    }

    private static int FindTopLevelKeyword(List<SqlToken> tokens, string keyword)
    {
        int depth = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == TokenKind.OpenParen) depth++;
            else if (tokens[i].Kind == TokenKind.CloseParen) { if (depth > 0) depth--; }
            else if (depth == 0 && tokens[i].Kind == TokenKind.Word &&
                     tokens[i].Text.Equals(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
        return -1;
    }

    private static int FindTopLevelOperator(List<SqlToken> tokens, string op)
    {
        int depth = 0;
        for (int i = 0; i < tokens.Count; i++)
        {
            if (tokens[i].Kind == TokenKind.OpenParen) depth++;
            else if (tokens[i].Kind == TokenKind.CloseParen) { if (depth > 0) depth--; }
            else if (depth == 0 && tokens[i].Kind == TokenKind.Operator && tokens[i].Text == op)
            {
                return i;
            }
        }
        return -1;
    }

    private static string StripIdentifierQuotes(string text)
    {
        if (text.Length >= 2)
        {
            if ((text[0] == '"' && text[^1] == '"') ||
                (text[0] == '`' && text[^1] == '`') ||
                (text[0] == '[' && text[^1] == ']'))
            {
                return text[1..^1];
            }
        }
        return text;
    }

    private static string FormatTokens(IEnumerable<SqlToken> tokens)
    {
        bool ignored = false;
        return FormatTokens(tokens, ref ignored);
    }

    private static string FormatTokens(IEnumerable<SqlToken> tokens, ref bool isTruncated)
    {
        var sb = new StringBuilder();
        SqlToken? prev = null;

        foreach (SqlToken tok in tokens)
        {
            if (prev is SqlToken p)
            {
                bool noSpace =
                    tok.Kind == TokenKind.Dot ||
                    p.Kind == TokenKind.Dot ||
                    tok.Kind == TokenKind.Comma ||
                    tok.Kind == TokenKind.CloseParen ||
                    tok.Kind == TokenKind.Semicolon ||
                    p.Kind == TokenKind.OpenParen ||
                    (tok.Kind == TokenKind.OpenParen && p.Kind == TokenKind.Word && !IsKeywordRequiringSpaceBeforeParen(p.Text));

                if (!noSpace)
                {
                    if (sb.Length >= MaxFormattedValueLength)
                    {
                        isTruncated = true;
                        sb.Append('…');
                        return sb.ToString();
                    }
                    sb.Append(' ');
                }
            }

            int remaining = MaxFormattedValueLength - sb.Length;
            if (remaining <= 0)
            {
                isTruncated = true;
                sb.Append('…');
                return sb.ToString();
            }

            if (tok.Text.Length > remaining)
            {
                sb.Append(tok.Text, 0, remaining);
                sb.Append('…');
                isTruncated = true;
                return sb.ToString();
            }

            sb.Append(tok.Text);
            prev = tok;
        }

        return sb.ToString();
    }

    private static bool IsKeywordRequiringSpaceBeforeParen(string word) =>
        word.Equals("IN", StringComparison.OrdinalIgnoreCase) ||
        word.Equals("AND", StringComparison.OrdinalIgnoreCase) ||
        word.Equals("OR", StringComparison.OrdinalIgnoreCase) ||
        word.Equals("NOT", StringComparison.OrdinalIgnoreCase) ||
        word.Equals("EXISTS", StringComparison.OrdinalIgnoreCase) ||
        word.Equals("AS", StringComparison.OrdinalIgnoreCase) ||
        word.Equals("ON", StringComparison.OrdinalIgnoreCase);

    private static List<SqlToken> Tokenize(string sql, out bool isTruncated)
    {
        isTruncated = false;
        int len = sql.Length;
        if (len > MaxInputChars)
        {
            len = MaxInputChars;
            isTruncated = true;
        }

        var tokens = new List<SqlToken>();
        int i = 0;
        int line = 1;

        while (i < len)
        {
            if (tokens.Count >= MaxTokens)
            {
                isTruncated = true;
                break;
            }

            char c = sql[i];

            if (c == '\n')
            {
                line++;
                i++;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                i++;
                continue;
            }

            // Line comment: --
            if (c == '-' && i + 1 < len && sql[i + 1] == '-')
            {
                i += 2;
                while (i < len && sql[i] != '\n') i++;
                continue;
            }

            // Block comment: /* ... */
            if (c == '/' && i + 1 < len && sql[i + 1] == '*')
            {
                i += 2;
                while (i < len)
                {
                    if (sql[i] == '\n') line++;
                    if (sql[i] == '*' && i + 1 < len && sql[i + 1] == '/')
                    {
                        i += 2;
                        break;
                    }
                    i++;
                }
                continue;
            }

            // Single-quoted string literal '...'
            if (c == '\'')
            {
                int startLine = line;
                int start = i++;
                while (i < len)
                {
                    if (sql[i] == '\n') line++;
                    if (sql[i] == '\'')
                    {
                        if (i + 1 < len && sql[i + 1] == '\'')
                        {
                            i += 2;
                            continue;
                        }
                        i++;
                        break;
                    }
                    i++;
                }
                tokens.Add(new SqlToken(TokenKind.String, sql[start..i], startLine));
                continue;
            }

            // Quoted identifiers: "...", `...`, [...]
            if (c is '"' or '`' or '[')
            {
                char close = c == '[' ? ']' : c;
                int startLine = line;
                int start = i++;
                while (i < len)
                {
                    if (sql[i] == '\n') line++;
                    if (sql[i] == close)
                    {
                        i++;
                        break;
                    }
                    i++;
                }
                tokens.Add(new SqlToken(TokenKind.QuotedIdentifier, sql[start..i], startLine));
                continue;
            }

            // Punctuation
            if (c == '(') { tokens.Add(new SqlToken(TokenKind.OpenParen, "(", line)); i++; continue; }
            if (c == ')') { tokens.Add(new SqlToken(TokenKind.CloseParen, ")", line)); i++; continue; }
            if (c == ',') { tokens.Add(new SqlToken(TokenKind.Comma, ",", line)); i++; continue; }
            if (c == '.') { tokens.Add(new SqlToken(TokenKind.Dot, ".", line)); i++; continue; }
            if (c == ';') { tokens.Add(new SqlToken(TokenKind.Semicolon, ";", line)); i++; continue; }

            // Multi-char operators
            if (i + 1 < len)
            {
                string two = sql.Substring(i, 2);
                if (two is "!=" or "<>" or ">=" or "<=" or "||" or "::" or "~*")
                {
                    tokens.Add(new SqlToken(TokenKind.Operator, two, line));
                    i += 2;
                    continue;
                }
            }

            // Single-char operators
            if (c is '=' or '>' or '<' or '+' or '-' or '*' or '/' or '%' or '~')
            {
                tokens.Add(new SqlToken(TokenKind.Operator, c.ToString(), line));
                i++;
                continue;
            }

            // Number
            if (char.IsDigit(c))
            {
                int start = i;
                while (i < len && (char.IsDigit(sql[i]) || sql[i] == '.'))
                {
                    if (sql[i] == '.' && (i + 1 >= len || !char.IsDigit(sql[i + 1]))) break;
                    i++;
                }
                tokens.Add(new SqlToken(TokenKind.Number, sql[start..i], line));
                continue;
            }

            // Word / identifier / parameter (@p, :p, $1, ?)
            if (char.IsLetter(c) || c is '_' or '@' or ':' or '$' or '?')
            {
                int start = i++;
                while (i < len && (char.IsLetterOrDigit(sql[i]) || sql[i] is '_' or '$'))
                {
                    i++;
                }
                tokens.Add(new SqlToken(TokenKind.Word, sql[start..i], line));
                continue;
            }

            i++;
        }

        return tokens;
    }
}
