using System.Text;
using TinyFileViewer.Application.Interfaces;

namespace TinyFileViewer.Infrastructure.Parsing;

/// <summary>
/// RFC 4180 compliant CSV parser with delimiter auto-detection and quoting/escaping.
/// </summary>
public sealed class Rfc4180CsvParser : ICsvParser
{
    private static readonly char[] CandidateDelimiters = [',', ';', '\t', '|'];

    public char DetectDelimiter(string sampleLine)
    {
        if (string.IsNullOrEmpty(sampleLine))
        {
            return ',';
        }

        char best = ',';
        int bestCount = 0;

        foreach (char candidate in CandidateDelimiters)
        {
            int count = CountUnquoted(sampleLine, candidate);
            if (count > bestCount)
            {
                bestCount = count;
                best = candidate;
            }
        }

        return best;
    }

    public IReadOnlyList<string> ParseLine(string line, char delimiter)
    {
        if (string.IsNullOrEmpty(line))
        {
            return Array.Empty<string>();
        }

        var fields = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else
            {
                if (c == '"')
                {
                    inQuotes = true;
                }
                else if (c == delimiter)
                {
                    fields.Add(current.ToString());
                    current.Clear();
                }
                else
                {
                    current.Append(c);
                }
            }
        }

        fields.Add(current.ToString());
        return fields;
    }

    public string FormatRows(IEnumerable<IReadOnlyList<string>> rows, char delimiter)
    {
        var sb = new StringBuilder();
        bool firstRow = true;

        foreach (var row in rows)
        {
            if (!firstRow)
            {
                sb.AppendLine();
            }
            firstRow = false;

            for (int i = 0; i < row.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(delimiter);
                }
                sb.Append(EscapeField(row[i], delimiter));
            }
        }

        return sb.ToString();
    }

    private static string EscapeField(string value, char delimiter)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        bool needsQuotes = value.Contains(delimiter) || value.Contains('"') || value.Contains('\n') || value.Contains('\r');
        if (!needsQuotes)
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private static int CountUnquoted(string line, char delimiter)
    {
        bool inQuotes = false;
        int count = 0;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && c == delimiter)
            {
                count++;
            }
        }
        return count;
    }
}
