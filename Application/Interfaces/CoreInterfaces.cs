using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Interfaces;

public interface IPageCache<TKey, TValue> where TKey : notnull
{
    bool TryGet(TKey key, out TValue? value);
    void Set(TKey key, TValue value);
    void Clear();
    CacheStats GetStats();
}

public interface ILineIndexedFileSource : IDisposable
{
    string FilePath { get; }
    string EncodingName { get; }
    long SizeBytes { get; }
    int LineCount { get; }

    TextLine GetLine(int oneBasedLineNumber);
    IReadOnlyList<TextLine> GetLines(int startOneBasedLine, int count);
    Task<string> GetFullTextAsync(CancellationToken cancellationToken = default);
    Task<string> GetRangeTextAsync(TextSelectionRange range, CancellationToken cancellationToken = default);
    CacheStats GetCacheStats();
}

public interface ICsvParser
{
    char DetectDelimiter(string sampleLine);
    IReadOnlyList<string> ParseLine(string line, char delimiter);
    string FormatRows(IEnumerable<IReadOnlyList<string>> rows, char delimiter);
}

public interface IXlsxWorkbookReader
{
    Task<XlsxWorkbookData> ReadAsync(string filePath, CancellationToken cancellationToken = default);
}

public interface IDocxDocumentReader
{
    Task<DocxDocumentData> ReadAsync(string filePath, CancellationToken cancellationToken = default);
}

public interface ISqliteDatabaseReader
{
    Task<SqliteDatabaseSummary> ReadSummaryAsync(string filePath, CancellationToken cancellationToken = default);
    Task<SqliteQueryResult> ReadTableRowsAsync(
        string filePath,
        string tableName,
        int offset = 0,
        int limit = 500,
        string? filterText = null,
        CancellationToken cancellationToken = default);
    Task<SqliteQueryResult> ExecuteReadOnlyQueryAsync(
        string filePath,
        string sql,
        int limit = 1000,
        CancellationToken cancellationToken = default);
}

public interface IMarkdownParser
{
    MarkdownDocument Parse(string markdown);
}

public interface IFileTypeDetector
{
    FileKind Detect(string filePath);
}

public interface ISyntaxHighlighter
{
    IReadOnlyList<SyntaxLanguage> SupportedLanguages { get; }
    SyntaxLanguage PlainLanguage { get; }
    SyntaxLanguage DetectLanguage(string filePath);
    SyntaxLanguage? FindLanguageById(string id);
    IReadOnlyList<SyntaxToken> TokenizeLine(
        string line,
        SyntaxLanguage language,
        SyntaxLineState state,
        out SyntaxLineState nextState);
}

public interface IClipboardService
{
    void SetText(string text);
    void SetImage(object bitmapSource);
}

public interface IThemeManager
{
    IReadOnlyList<ThemeInfo> AvailableThemes { get; }
    ThemeInfo CurrentTheme { get; }
    event EventHandler<ThemeInfo>? ThemeChanged;
    void ApplyTheme(string themeName);
    ThemeInfo RegisterCustomTheme(string name, string displayName, string xamlFilePath);
}

public interface IAppDataStore
{
    AppDataState State { get; }
    void Load();
    void Save();
    void RecordRecentDocument(string filePath, FileKind kind);
    void RemoveRecentDocument(string filePath);
    void ClearRecentDocuments();
    void UpdateFilePath(string oldFilePath, string newFilePath);

    Workspace GetActiveWorkspace();
    void SetActiveWorkspace(string workspaceId);
    Workspace CreateWorkspace(string name);
    void RenameWorkspace(string workspaceId, string newName);
    void DeleteWorkspace(string workspaceId);

    PinnedDocumentGroup CreatePinnedGroup(string name);
    PinnedDocumentGroup CreatePinnedGroup(string workspaceId, string name);
    void DeletePinnedGroup(string groupId);
    void DeletePinnedGroup(string workspaceId, string groupId);
    void RenamePinnedGroup(string groupId, string newName);
    void RenamePinnedGroup(string workspaceId, string groupId, string newName);
    void SetPinnedGroupSortMode(string groupId, PinnedSortMode sortMode);
    void SetPinnedGroupSortMode(string workspaceId, string groupId, PinnedSortMode sortMode);
    PinnedDocumentGroup? SharePinnedGroup(string sourceWorkspaceId, string groupId, string targetWorkspaceId);
    int SharePinnedGroupToAll(string sourceWorkspaceId, string groupId);
    void PinFileToGroup(string groupId, string filePath);
    void PinFileToGroup(string workspaceId, string groupId, string filePath);
    void UnpinFileFromGroup(string groupId, string filePath);
    void UnpinFileFromGroup(string workspaceId, string groupId, string filePath);
    int MovePinnedFilesToGroup(string sourceGroupId, string targetGroupId, IEnumerable<string> filePaths);
    int MovePinnedFilesToGroup(string workspaceId, string sourceGroupId, string targetGroupId, IEnumerable<string> filePaths);
    string? GetPinnedFileHighlightColor(string groupId, string filePath);
    string? GetPinnedFileHighlightColor(string workspaceId, string groupId, string filePath);
    string? GetFileHighlightColor(string filePath, string? preferredGroupId = null);
    void SetPinnedFileHighlightColor(string groupId, string filePath, string? colorHex);
    void SetPinnedFileHighlightColor(string workspaceId, string groupId, string filePath, string? colorHex);
    IReadOnlyList<HighlightColorPreset> GetEffectiveColorPalette(string workspaceId, string? groupId = null);
    void SetWorkspaceColorPalette(string workspaceId, IReadOnlyList<HighlightColorPreset>? palette);
    void SetPinnedGroupColorPalette(string workspaceId, string groupId, IReadOnlyList<HighlightColorPreset>? palette);

    CsvHighlightData GetCsvHighlights(string filePath);
    void SaveCsvHighlights(string filePath, CsvHighlightData data);

    CsvHighlightData GetXlsxHighlights(string filePath, string sheetName);
    void SaveXlsxHighlights(string filePath, string sheetName, CsvHighlightData data);

    MarkdownHighlightData GetMarkdownHighlights(string filePath);
    void SaveMarkdownHighlights(string filePath, MarkdownHighlightData data);

    TabularViewConfig GetCsvViewConfig(string filePath);
    void SaveCsvViewConfig(string filePath, TabularViewConfig config);

    TabularViewConfig GetXlsxViewConfig(string filePath, string sheetName);
    void SaveXlsxViewConfig(string filePath, string sheetName, TabularViewConfig config);

    TextAttentionConfig GetTextAttentionConfig(string fileName);
    void SaveTextAttentionConfig(string fileName, TextAttentionConfig config);
}

public interface IFileCompareService
{
    TextDiffResult ComputeTextDiff(
        IReadOnlyList<string> leftLines,
        IReadOnlyList<string> rightLines,
        FileCompareOptions? options = null);

    Task<TextDiffResult> CompareTextFilesAsync(
        string leftPath,
        string rightPath,
        FileCompareOptions? options = null,
        CancellationToken ct = default);

    Task<BinaryCompareMetadata> CompareBinaryMetadataAsync(
        string leftPath,
        string rightPath,
        CancellationToken ct = default);
}

public interface ISqlQueryAnalyzer
{
    SqlQueryInsights Analyze(string sqlText);
}
