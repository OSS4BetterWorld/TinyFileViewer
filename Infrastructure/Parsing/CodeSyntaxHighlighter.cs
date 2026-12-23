using System.IO;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Parsing;

/// <summary>
/// Table-driven, single-pass per-line syntax highlighter with multi-line block comment support.
/// </summary>
public sealed class CodeSyntaxHighlighter : ISyntaxHighlighter
{
    private static readonly SyntaxLanguage Plain = new(
        Id: "plain",
        DisplayName: "Plain Text",
        Extensions: [".txt", ".log"],
        LexerMode: SyntaxLexerMode.Standard,
        LineComment: null,
        BlockCommentStart: null,
        BlockCommentEnd: null,
        CaseInsensitive: false,
        SupportPreprocessor: false,
        SupportBacktickString: false,
        SupportSingleQuoteString: false,
        Keywords: new HashSet<string>(),
        TypeKeywords: new HashSet<string>());

    private static readonly IReadOnlyList<SyntaxLanguage> Languages =
    [
        Plain,
        new(
            Id: "csharp",
            DisplayName: "C#",
            Extensions: [".cs"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: true,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "abstract", "as", "async", "await", "base", "break", "case", "catch", "checked",
                "class", "const", "continue", "default", "delegate", "do", "else", "enum", "event",
                "explicit", "extern", "false", "finally", "fixed", "for", "foreach", "goto", "if",
                "implicit", "in", "interface", "internal", "is", "lock", "namespace", "new", "null",
                "operator", "out", "override", "params", "private", "protected", "public", "readonly",
                "record", "ref", "required", "return", "sealed", "sizeof", "stackalloc", "static",
                "struct", "switch", "this", "throw", "true", "try", "typeof", "unchecked", "unsafe",
                "using", "var", "virtual", "volatile", "when", "where", "while", "yield", "init", "with", "get", "set"
            },
            TypeKeywords: new HashSet<string>
            {
                "bool", "byte", "char", "decimal", "double", "dynamic", "float", "int", "long",
                "nint", "nuint", "object", "sbyte", "short", "string", "uint", "ulong", "ushort", "void",
                "Task", "ValueTask", "List", "Dictionary", "HashSet", "IReadOnlyList", "IEnumerable", "CancellationToken"
            }),
        new(
            Id: "python",
            DisplayName: "Python",
            Extensions: [".py"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "#",
            BlockCommentStart: "\"\"\"",
            BlockCommentEnd: "\"\"\"",
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del",
                "elif", "else", "except", "False", "finally", "for", "from", "global", "if", "import",
                "in", "is", "lambda", "None", "nonlocal", "not", "or", "pass", "raise", "return",
                "True", "try", "while", "with", "yield", "match", "case"
            },
            TypeKeywords: new HashSet<string>
            {
                "int", "float", "str", "bool", "list", "dict", "set", "tuple", "bytes", "object", "Any", "Optional", "Self"
            }),
        new(
            Id: "javascript",
            DisplayName: "JavaScript",
            Extensions: [".js", ".jsx"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: true,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "async", "await", "break", "case", "catch", "class", "const", "continue", "debugger",
                "default", "delete", "do", "else", "export", "extends", "false", "finally", "for",
                "function", "if", "import", "in", "instanceof", "let", "new", "null", "of", "return",
                "static", "super", "switch", "this", "throw", "true", "try", "typeof", "undefined",
                "var", "void", "while", "with", "yield"
            },
            TypeKeywords: new HashSet<string> { "Array", "Map", "Set", "Promise", "Object", "String", "Number", "Boolean" }),
        new(
            Id: "typescript",
            DisplayName: "TypeScript",
            Extensions: [".ts", ".tsx"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: true,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "abstract", "as", "async", "await", "break", "case", "catch", "class", "const",
                "continue", "declare", "default", "delete", "do", "else", "enum", "export", "extends",
                "false", "finally", "for", "from", "function", "if", "implements", "import", "in",
                "instanceof", "interface", "is", "keyof", "let", "module", "namespace", "new", "null",
                "of", "private", "protected", "public", "readonly", "return", "static", "super",
                "switch", "this", "throw", "true", "try", "type", "typeof", "undefined", "var",
                "while", "yield"
            },
            TypeKeywords: new HashSet<string>
            {
                "any", "bigint", "boolean", "never", "number", "object", "string", "symbol", "unknown",
                "void", "Array", "Record", "Partial", "Promise", "Map", "Set"
            }),
        new(
            Id: "json",
            DisplayName: "JSON",
            Extensions: [".json"],
            LexerMode: SyntaxLexerMode.Json,
            LineComment: null,
            BlockCommentStart: null,
            BlockCommentEnd: null,
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: false,
            Keywords: new HashSet<string> { "true", "false", "null" },
            TypeKeywords: new HashSet<string>()),
        new(
            Id: "xml",
            DisplayName: "XML / XAML",
            Extensions: [".xml", ".xaml", ".csproj", ".props", ".targets", ".config"],
            LexerMode: SyntaxLexerMode.Markup,
            LineComment: null,
            BlockCommentStart: "<!--",
            BlockCommentEnd: "-->",
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(),
            TypeKeywords: new HashSet<string>()),
        new(
            Id: "html",
            DisplayName: "HTML",
            Extensions: [".html", ".htm", ".xhtml", ".shtml", ".svg"],
            LexerMode: SyntaxLexerMode.Markup,
            LineComment: null,
            BlockCommentStart: "<!--",
            BlockCommentEnd: "-->",
            CaseInsensitive: true,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(),
            TypeKeywords: new HashSet<string>()),
        new(
            Id: "css",
            DisplayName: "CSS / SCSS",
            Extensions: [".css", ".scss"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: true,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "important", "from", "to", "inherit", "initial", "unset", "none", "auto", "solid",
                "flex", "grid", "block", "inline", "relative", "absolute", "fixed", "sticky"
            },
            TypeKeywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "px", "rem", "em", "vh", "vw", "rgb", "rgba", "hsl", "var", "calc"
            }),
        new(
            Id: "sql",
            DisplayName: "SQL",
            Extensions: [".sql"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "--",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: true,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ADD", "ALL", "ALTER", "AND", "AS", "ASC", "BETWEEN", "BY", "CASE", "CHECK",
                "COLUMN", "CONSTRAINT", "CREATE", "DATABASE", "DEFAULT", "DELETE", "DESC", "DISTINCT",
                "DROP", "ELSE", "END", "EXISTS", "FOREIGN", "FROM", "FULL", "GROUP", "HAVING", "IN",
                "INDEX", "INNER", "INSERT", "INTO", "IS", "JOIN", "KEY", "LEFT", "LIKE", "LIMIT",
                "NOT", "NULL", "ON", "OR", "ORDER", "OUTER", "PRIMARY", "RIGHT", "SELECT", "SET",
                "TABLE", "THEN", "TOP", "UNION", "UNIQUE", "UPDATE", "VALUES", "VIEW", "WHEN", "WHERE", "WITH"
            },
            TypeKeywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "INT", "INTEGER", "BIGINT", "SMALLINT", "BIT", "BOOLEAN", "CHAR", "VARCHAR", "NVARCHAR",
                "TEXT", "DATE", "DATETIME", "TIMESTAMP", "DECIMAL", "NUMERIC", "FLOAT", "REAL", "BLOB"
            }),
        new(
            Id: "powershell",
            DisplayName: "PowerShell",
            Extensions: [".ps1"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "#",
            BlockCommentStart: "<#",
            BlockCommentEnd: "#>",
            CaseInsensitive: true,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "begin", "break", "catch", "class", "continue", "data", "do", "dynamicparam", "else",
                "elseif", "end", "enum", "exit", "filter", "finally", "for", "foreach", "from",
                "function", "if", "in", "param", "process", "return", "switch", "throw", "trap",
                "try", "until", "using", "while", "true", "false", "null"
            },
            TypeKeywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "string", "int", "bool", "array", "hashtable", "pscustomobject", "void"
            }),
        new(
            Id: "bash",
            DisplayName: "Shell / Bash",
            Extensions: [".sh", ".bash"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "#",
            BlockCommentStart: null,
            BlockCommentEnd: null,
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: true,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "if", "then", "else", "elif", "fi", "case", "esac", "for", "select", "while",
                "until", "do", "done", "in", "function", "time", "return", "exit", "local", "export",
                "readonly", "unset", "shift", "source", "echo", "printf", "true", "false"
            },
            TypeKeywords: new HashSet<string>()),
        new(
            Id: "yaml",
            DisplayName: "YAML",
            Extensions: [".yaml", ".yml"],
            LexerMode: SyntaxLexerMode.Yaml,
            LineComment: "#",
            BlockCommentStart: null,
            BlockCommentEnd: null,
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "true", "false", "null", "yes", "no", "on", "off" },
            TypeKeywords: new HashSet<string>()),
        new(
            Id: "ini",
            DisplayName: "INI / TOML",
            Extensions: [".ini", ".cfg", ".toml"],
            LexerMode: SyntaxLexerMode.Ini,
            LineComment: "#",
            BlockCommentStart: null,
            BlockCommentEnd: null,
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "true", "false" },
            TypeKeywords: new HashSet<string>()),
        new(
            Id: "go",
            DisplayName: "Go",
            Extensions: [".go"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: true,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "break", "case", "chan", "const", "continue", "default", "defer", "else", "fallthrough",
                "for", "func", "go", "goto", "if", "import", "interface", "map", "package", "range",
                "return", "select", "struct", "switch", "type", "var", "true", "false", "nil", "iota"
            },
            TypeKeywords: new HashSet<string>
            {
                "bool", "byte", "complex64", "complex128", "error", "float32", "float64", "int",
                "int8", "int16", "int32", "int64", "rune", "string", "uint", "uint8", "uint16",
                "uint32", "uint64", "uintptr", "any"
            }),
        new(
            Id: "rust",
            DisplayName: "Rust",
            Extensions: [".rs"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: true,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "as", "async", "await", "break", "const", "continue", "crate", "dyn", "else", "enum",
                "extern", "false", "fn", "for", "if", "impl", "in", "let", "loop", "match", "mod",
                "move", "mut", "pub", "ref", "return", "self", "Self", "static", "struct", "super",
                "trait", "true", "type", "unsafe", "use", "where", "while"
            },
            TypeKeywords: new HashSet<string>
            {
                "bool", "char", "f32", "f64", "i8", "i16", "i32", "i64", "i128", "isize", "str",
                "u8", "u16", "u32", "u64", "u128", "usize", "String", "Vec", "Option", "Result"
            }),
        new(
            Id: "cpp",
            DisplayName: "C / C++",
            Extensions: [".c", ".cpp", ".h", ".hpp"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: true,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "alignas", "alignof", "auto", "break", "case", "catch", "class", "const", "constexpr",
                "continue", "default", "delete", "do", "else", "enum", "explicit", "extern", "false",
                "for", "friend", "goto", "if", "inline", "namespace", "new", "noexcept", "nullptr",
                "operator", "override", "private", "protected", "public", "return", "sizeof", "static",
                "struct", "switch", "template", "this", "throw", "true", "try", "typedef", "typename",
                "union", "using", "virtual", "volatile", "while"
            },
            TypeKeywords: new HashSet<string>
            {
                "bool", "char", "double", "float", "int", "long", "short", "signed", "unsigned", "void",
                "size_t", "uint8_t", "uint16_t", "uint32_t", "uint64_t", "int32_t", "int64_t", "std"
            }),
        new(
            Id: "java",
            DisplayName: "Java / Kotlin",
            Extensions: [".java", ".kt"],
            LexerMode: SyntaxLexerMode.Standard,
            LineComment: "//",
            BlockCommentStart: "/*",
            BlockCommentEnd: "*/",
            CaseInsensitive: false,
            SupportPreprocessor: false,
            SupportBacktickString: false,
            SupportSingleQuoteString: true,
            Keywords: new HashSet<string>
            {
                "abstract", "break", "case", "catch", "class", "continue", "default", "do", "else",
                "enum", "extends", "false", "final", "finally", "for", "fun", "if", "implements",
                "import", "in", "instanceof", "interface", "is", "new", "null", "object", "override",
                "package", "private", "protected", "public", "return", "sealed", "static", "super",
                "switch", "this", "throw", "throws", "true", "try", "val", "var", "when", "while"
            },
            TypeKeywords: new HashSet<string>
            {
                "boolean", "byte", "char", "double", "float", "int", "long", "short", "void",
                "String", "Integer", "Boolean", "List", "Map", "Set", "Int", "Unit"
            })
    ];

    private static readonly Dictionary<string, SyntaxLanguage> ExtensionLookup = BuildExtensionLookup();
    private static readonly Dictionary<string, SyntaxLanguage> IdLookup =
        Languages.ToDictionary(l => l.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<SyntaxLanguage> SupportedLanguages => Languages;
    public SyntaxLanguage PlainLanguage => Plain;

    public SyntaxLanguage DetectLanguage(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return Plain;
        }

        string ext = Path.GetExtension(filePath);
        return ExtensionLookup.TryGetValue(ext, out var lang) ? lang : Plain;
    }

    public SyntaxLanguage? FindLanguageById(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return IdLookup.TryGetValue(id, out var lang) ? lang : null;
    }

    public IReadOnlyList<SyntaxToken> TokenizeLine(
        string line,
        SyntaxLanguage language,
        SyntaxLineState state,
        out SyntaxLineState nextState)
    {
        nextState = state;
        if (string.IsNullOrEmpty(line))
        {
            return [];
        }

        if (language.Id == Plain.Id)
        {
            nextState = SyntaxLineState.Initial;
            return [new SyntaxToken(0, line.Length, SyntaxTokenKind.Plain)];
        }

        var tokens = new List<SyntaxToken>();
        int pos = 0;

        if (state.InBlockComment && !string.IsNullOrEmpty(language.BlockCommentEnd))
        {
            int endIdx = line.IndexOf(language.BlockCommentEnd, pos, StringComparison.Ordinal);
            if (endIdx < 0)
            {
                tokens.Add(new SyntaxToken(0, line.Length, SyntaxTokenKind.Comment));
                nextState = new SyntaxLineState(true);
                return tokens;
            }

            int commentEnd = endIdx + language.BlockCommentEnd.Length;
            tokens.Add(new SyntaxToken(0, commentEnd, SyntaxTokenKind.Comment));
            pos = commentEnd;
            nextState = SyntaxLineState.Initial;
        }

        switch (language.LexerMode)
        {
            case SyntaxLexerMode.Json:
                TokenizeJson(line, pos, tokens);
                break;
            case SyntaxLexerMode.Markup:
                TokenizeMarkup(line, pos, language, tokens, ref nextState);
                break;
            case SyntaxLexerMode.Yaml:
                TokenizeYaml(line, pos, language, tokens);
                break;
            case SyntaxLexerMode.Ini:
                TokenizeIni(line, pos, language, tokens);
                break;
            default:
                TokenizeStandard(line, pos, language, tokens, ref nextState);
                break;
        }

        return tokens;
    }

    private static void TokenizeStandard(
        string line,
        int startPos,
        SyntaxLanguage lang,
        List<SyntaxToken> tokens,
        ref SyntaxLineState nextState)
    {
        int i = startPos;
        int len = line.Length;
        bool atLineStart = startPos == 0;

        while (i < len)
        {
            char c = line[i];

            if (char.IsWhiteSpace(c))
            {
                int wsStart = i;
                while (i < len && char.IsWhiteSpace(line[i])) i++;
                AddToken(tokens, wsStart, i - wsStart, SyntaxTokenKind.Plain);
                continue;
            }

            if (atLineStart && lang.SupportPreprocessor && c == '#')
            {
                AddToken(tokens, i, len - i, SyntaxTokenKind.Preprocessor);
                return;
            }
            atLineStart = false;

            if (!string.IsNullOrEmpty(lang.LineComment) && MatchesAt(line, i, lang.LineComment))
            {
                AddToken(tokens, i, len - i, SyntaxTokenKind.Comment);
                return;
            }

            if (!string.IsNullOrEmpty(lang.BlockCommentStart) && MatchesAt(line, i, lang.BlockCommentStart))
            {
                int searchFrom = i + lang.BlockCommentStart.Length;
                int endIdx = string.IsNullOrEmpty(lang.BlockCommentEnd)
                    ? -1
                    : line.IndexOf(lang.BlockCommentEnd, searchFrom, StringComparison.Ordinal);

                if (endIdx < 0)
                {
                    AddToken(tokens, i, len - i, SyntaxTokenKind.Comment);
                    nextState = new SyntaxLineState(true);
                    return;
                }

                int commentEnd = endIdx + lang.BlockCommentEnd!.Length;
                AddToken(tokens, i, commentEnd - i, SyntaxTokenKind.Comment);
                i = commentEnd;
                continue;
            }

            if (c == '"' ||
                (lang.SupportSingleQuoteString && c == '\'') ||
                (lang.SupportBacktickString && c == '`'))
            {
                int strEnd = ScanQuotedString(line, i, c);
                AddToken(tokens, i, strEnd - i, SyntaxTokenKind.String);
                i = strEnd;
                continue;
            }

            if (char.IsDigit(c))
            {
                int numEnd = ScanNumber(line, i);
                AddToken(tokens, i, numEnd - i, SyntaxTokenKind.Number);
                i = numEnd;
                continue;
            }

            if (IsIdentifierStart(c))
            {
                int idStart = i;
                i++;
                while (i < len && IsIdentifierPart(line[i])) i++;
                string word = line[idStart..i];

                SyntaxTokenKind kind = SyntaxTokenKind.Plain;
                if (lang.Keywords.Contains(word))
                {
                    kind = SyntaxTokenKind.Keyword;
                }
                else if (lang.TypeKeywords.Contains(word))
                {
                    kind = SyntaxTokenKind.Type;
                }
                else if (IsFollowedByOpenParen(line, i))
                {
                    kind = SyntaxTokenKind.Function;
                }

                AddToken(tokens, idStart, i - idStart, kind);
                continue;
            }

            if (IsPunctuation(c))
            {
                AddToken(tokens, i, 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            int opStart = i;
            i++;
            while (i < len && IsOperator(line[i])) i++;
            AddToken(tokens, opStart, i - opStart, SyntaxTokenKind.Operator);
        }
    }

    private static void TokenizeJson(string line, int startPos, List<SyntaxToken> tokens)
    {
        int i = startPos;
        int len = line.Length;

        while (i < len)
        {
            char c = line[i];

            if (char.IsWhiteSpace(c))
            {
                int wsStart = i;
                while (i < len && char.IsWhiteSpace(line[i])) i++;
                AddToken(tokens, wsStart, i - wsStart, SyntaxTokenKind.Plain);
                continue;
            }

            if (c == '"')
            {
                int strEnd = ScanQuotedString(line, i, '"');
                int lookahead = strEnd;
                while (lookahead < len && char.IsWhiteSpace(line[lookahead])) lookahead++;
                SyntaxTokenKind kind = lookahead < len && line[lookahead] == ':'
                    ? SyntaxTokenKind.Key
                    : SyntaxTokenKind.String;
                AddToken(tokens, i, strEnd - i, kind);
                i = strEnd;
                continue;
            }

            if (char.IsDigit(c) || (c == '-' && i + 1 < len && char.IsDigit(line[i + 1])))
            {
                int numStart = i;
                if (c == '-') i++;
                int numEnd = ScanNumber(line, i);
                AddToken(tokens, numStart, numEnd - numStart, SyntaxTokenKind.Number);
                i = numEnd;
                continue;
            }

            if (char.IsLetter(c))
            {
                int idStart = i;
                while (i < len && char.IsLetter(line[i])) i++;
                string word = line[idStart..i];
                var kind = word is "true" or "false" or "null" ? SyntaxTokenKind.Keyword : SyntaxTokenKind.Plain;
                AddToken(tokens, idStart, i - idStart, kind);
                continue;
            }

            AddToken(tokens, i, 1, SyntaxTokenKind.Punctuation);
            i++;
        }
    }

    private static void TokenizeMarkup(
        string line,
        int startPos,
        SyntaxLanguage lang,
        List<SyntaxToken> tokens,
        ref SyntaxLineState nextState)
    {
        int i = startPos;
        int len = line.Length;

        while (i < len)
        {
            if (MatchesAt(line, i, "<!--"))
            {
                int endIdx = line.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (endIdx < 0)
                {
                    AddToken(tokens, i, len - i, SyntaxTokenKind.Comment);
                    nextState = new SyntaxLineState(true);
                    return;
                }

                int commentEnd = endIdx + 3;
                AddToken(tokens, i, commentEnd - i, SyntaxTokenKind.Comment);
                i = commentEnd;
                continue;
            }

            if (line[i] == '<')
            {
                if (MatchesAt(line, i, "<?") || MatchesAt(line, i, "<!"))
                {
                    int close = line.IndexOf('>', i + 2);
                    int end = close < 0 ? len : close + 1;
                    AddToken(tokens, i, end - i, SyntaxTokenKind.Preprocessor);
                    i = end;
                    continue;
                }

                int bracketStart = i;
                i++;
                if (i < len && line[i] == '/') i++;
                AddToken(tokens, bracketStart, i - bracketStart, SyntaxTokenKind.Punctuation);

                int tagStart = i;
                while (i < len && !char.IsWhiteSpace(line[i]) && line[i] != '>' && line[i] != '/') i++;
                if (i > tagStart)
                {
                    AddToken(tokens, tagStart, i - tagStart, SyntaxTokenKind.Tag);
                }

                while (i < len)
                {
                    char c = line[i];
                    if (char.IsWhiteSpace(c))
                    {
                        int wsStart = i;
                        while (i < len && char.IsWhiteSpace(line[i])) i++;
                        AddToken(tokens, wsStart, i - wsStart, SyntaxTokenKind.Plain);
                        continue;
                    }

                    if (c == '>' || (c == '/' && i + 1 < len && line[i + 1] == '>'))
                    {
                        int closeLen = c == '/' ? 2 : 1;
                        AddToken(tokens, i, closeLen, SyntaxTokenKind.Punctuation);
                        i += closeLen;
                        break;
                    }

                    if (c == '"' || c == '\'')
                    {
                        int strEnd = ScanQuotedString(line, i, c);
                        AddToken(tokens, i, strEnd - i, SyntaxTokenKind.String);
                        i = strEnd;
                        continue;
                    }

                    if (c == '=')
                    {
                        AddToken(tokens, i, 1, SyntaxTokenKind.Operator);
                        i++;
                        continue;
                    }

                    int attrStart = i;
                    while (i < len && !char.IsWhiteSpace(line[i]) && line[i] != '=' && line[i] != '>' && line[i] != '/') i++;
                    AddToken(tokens, attrStart, i - attrStart, SyntaxTokenKind.Attribute);
                }
                continue;
            }

            int textStart = i;
            while (i < len && line[i] != '<') i++;
            AddToken(tokens, textStart, i - textStart, SyntaxTokenKind.Plain);
        }
    }

    private static void TokenizeYaml(string line, int startPos, SyntaxLanguage lang, List<SyntaxToken> tokens)
    {
        int i = startPos;
        int len = line.Length;

        while (i < len && char.IsWhiteSpace(line[i])) i++;
        if (i > startPos)
        {
            AddToken(tokens, startPos, i - startPos, SyntaxTokenKind.Plain);
        }

        if (i >= len) return;

        if (line[i] == '#')
        {
            AddToken(tokens, i, len - i, SyntaxTokenKind.Comment);
            return;
        }

        if (line[i] == '-' && (i + 1 >= len || char.IsWhiteSpace(line[i + 1])))
        {
            AddToken(tokens, i, 1, SyntaxTokenKind.Punctuation);
            i++;
            while (i < len && char.IsWhiteSpace(line[i]))
            {
                AddToken(tokens, i, 1, SyntaxTokenKind.Plain);
                i++;
            }
        }

        int colonIdx = line.IndexOf(':', i);
        if (colonIdx > i && !line[i..colonIdx].Contains('#'))
        {
            AddToken(tokens, i, colonIdx - i, SyntaxTokenKind.Key);
            AddToken(tokens, colonIdx, 1, SyntaxTokenKind.Punctuation);
            i = colonIdx + 1;
        }

        if (i < len)
        {
            var discard = SyntaxLineState.Initial;
            TokenizeStandard(line, i, lang, tokens, ref discard);
        }
    }

    private static void TokenizeIni(string line, int startPos, SyntaxLanguage lang, List<SyntaxToken> tokens)
    {
        int i = startPos;
        int len = line.Length;

        while (i < len && char.IsWhiteSpace(line[i])) i++;
        if (i > startPos)
        {
            AddToken(tokens, startPos, i - startPos, SyntaxTokenKind.Plain);
        }

        if (i >= len) return;

        if (line[i] is '#' or ';')
        {
            AddToken(tokens, i, len - i, SyntaxTokenKind.Comment);
            return;
        }

        if (line[i] == '[')
        {
            int close = line.IndexOf(']', i + 1);
            int end = close < 0 ? len : close + 1;
            AddToken(tokens, i, end - i, SyntaxTokenKind.Tag);
            if (end < len) AddToken(tokens, end, len - end, SyntaxTokenKind.Plain);
            return;
        }

        int eqIdx = line.IndexOf('=', i);
        if (eqIdx > i)
        {
            AddToken(tokens, i, eqIdx - i, SyntaxTokenKind.Key);
            AddToken(tokens, eqIdx, 1, SyntaxTokenKind.Operator);
            i = eqIdx + 1;
        }

        if (i < len)
        {
            var discard = SyntaxLineState.Initial;
            TokenizeStandard(line, i, lang, tokens, ref discard);
        }
    }

    private static Dictionary<string, SyntaxLanguage> BuildExtensionLookup()
    {
        var map = new Dictionary<string, SyntaxLanguage>(StringComparer.OrdinalIgnoreCase);
        foreach (var lang in Languages)
        {
            foreach (string ext in lang.Extensions)
            {
                map[ext] = lang;
            }
        }
        return map;
    }

    private static bool MatchesAt(string line, int index, string pattern) =>
        index + pattern.Length <= line.Length &&
        string.CompareOrdinal(line, index, pattern, 0, pattern.Length) == 0;

    private static int ScanQuotedString(string line, int start, char quote)
    {
        int i = start + 1;
        while (i < line.Length)
        {
            if (line[i] == '\\')
            {
                i += 2;
                continue;
            }
            if (line[i] == quote)
            {
                return i + 1;
            }
            i++;
        }
        return line.Length;
    }

    private static int ScanNumber(string line, int start)
    {
        int i = start;
        if (i + 1 < line.Length && line[i] == '0' && line[i + 1] is 'x' or 'X' or 'b' or 'B')
        {
            i += 2;
            while (i < line.Length && (IsHexDigit(line[i]) || line[i] == '_')) i++;
            return i;
        }

        while (i < line.Length && (char.IsDigit(line[i]) || line[i] is '.' or '_')) i++;
        while (i < line.Length && line[i] is 'f' or 'F' or 'd' or 'D' or 'm' or 'M' or 'u' or 'U' or 'l' or 'L') i++;
        return i;
    }

    private static bool IsHexDigit(char c) =>
        char.IsDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');

    private static bool IsIdentifierStart(char c) => char.IsLetter(c) || c == '_';
    private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool IsFollowedByOpenParen(string line, int index)
    {
        int i = index;
        while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
        return i < line.Length && line[i] == '(';
    }

    private static bool IsPunctuation(char c) =>
        c is '(' or ')' or '{' or '}' or '[' or ']' or ';' or ',' or '.' or ':';

    private static bool IsOperator(char c) =>
        !char.IsWhiteSpace(c) && !char.IsLetterOrDigit(c) && c != '_' &&
        !IsPunctuation(c) && c is not ('"' or '\'' or '`');

    private static void AddToken(List<SyntaxToken> tokens, int start, int length, SyntaxTokenKind kind)
    {
        if (length <= 0) return;
        if (tokens.Count > 0)
        {
            var last = tokens[^1];
            if (last.Kind == kind && last.Start + last.Length == start)
            {
                tokens[^1] = new SyntaxToken(last.Start, last.Length + length, kind);
                return;
            }
        }
        tokens.Add(new SyntaxToken(start, length, kind));
    }
}
