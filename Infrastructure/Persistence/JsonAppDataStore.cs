using System.IO;
using System.Text.Json;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Persistence;

/// <summary>
/// Persists recent documents, pinned document groups, and per-file highlight settings in AppData.
/// </summary>
public sealed class JsonAppDataStore : IAppDataStore
{
    private const int MaxRecentDocuments = 25;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _storageFilePath;
    private readonly object _sync = new();

    public AppDataState State { get; private set; } = new();

    public JsonAppDataStore(string? storageFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(storageFilePath))
        {
            _storageFilePath = storageFilePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _storageFilePath = Path.Combine(appData, "TinyFileViewer", "appdata.json");
        }
    }

    public void Load()
    {
        using var span = ViewerTelemetry.StartSpan("AppDataStore.Load");
        lock (_sync)
        {
            try
            {
                if (!File.Exists(_storageFilePath))
                {
                    State = EnsureDefaultGroup(new AppDataState());
                    return;
                }

                string json = File.ReadAllText(_storageFilePath);
                var loaded = JsonSerializer.Deserialize<AppDataState>(json, JsonOptions) ?? new AppDataState();

                // Normalize dictionary comparers after deserialization
                loaded.CsvHighlights = new Dictionary<string, CsvHighlightData>(
                    loaded.CsvHighlights ?? [],
                    StringComparer.OrdinalIgnoreCase);
                loaded.MarkdownHighlights = new Dictionary<string, MarkdownHighlightData>(
                    loaded.MarkdownHighlights ?? [],
                    StringComparer.OrdinalIgnoreCase);
                loaded.RecentDocuments ??= [];
                loaded.PinnedGroups ??= [];

                State = EnsureDefaultGroup(loaded);
            }
            catch
            {
                State = EnsureDefaultGroup(new AppDataState());
            }
        }
    }

    public void Save()
    {
        using var span = ViewerTelemetry.StartSpan("AppDataStore.Save");
        lock (_sync)
        {
            string? dir = Path.GetDirectoryName(_storageFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(State, JsonOptions);
            string tempPath = _storageFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, _storageFilePath, overwrite: true);
        }
    }

    public void RecordRecentDocument(string filePath, FileKind kind)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            State.RecentDocuments.RemoveAll(r => string.Equals(r.FilePath, normalized, StringComparison.OrdinalIgnoreCase));
            State.RecentDocuments.Insert(0, new RecentDocumentEntry(normalized, kind, DateTimeOffset.UtcNow));
            if (State.RecentDocuments.Count > MaxRecentDocuments)
            {
                State.RecentDocuments.RemoveRange(MaxRecentDocuments, State.RecentDocuments.Count - MaxRecentDocuments);
            }
        }
        Save();
    }

    public void RemoveRecentDocument(string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            State.RecentDocuments.RemoveAll(r => string.Equals(r.FilePath, normalized, StringComparison.OrdinalIgnoreCase));
        }
        Save();
    }

    public void ClearRecentDocuments()
    {
        lock (_sync)
        {
            State.RecentDocuments.Clear();
        }
        Save();
    }

    public PinnedDocumentGroup CreatePinnedGroup(string name)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? "New Group" : name.Trim();
        var group = new PinnedDocumentGroup { Name = cleanName };
        lock (_sync)
        {
            State.PinnedGroups.Add(group);
        }
        Save();
        return group;
    }

    public void DeletePinnedGroup(string groupId)
    {
        lock (_sync)
        {
            State.PinnedGroups.RemoveAll(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
        }
        Save();
    }

    public void RenamePinnedGroup(string groupId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        bool updated = false;
        lock (_sync)
        {
            var group = State.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is not null)
            {
                group.Name = newName.Trim();
                updated = true;
            }
        }
        if (updated) Save();
    }

    public void PinFileToGroup(string groupId, string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            var group = State.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is null) return;
            if (!group.FilePaths.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                group.FilePaths.Add(normalized);
            }
        }
        Save();
    }

    public void UnpinFileFromGroup(string groupId, string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            var group = State.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            group?.FilePaths.RemoveAll(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase));
        }
        Save();
    }

    public CsvHighlightData GetCsvHighlights(string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            if (State.CsvHighlights.TryGetValue(normalized, out var data))
            {
                return new CsvHighlightData
                {
                    HighlightedRows = [.. data.HighlightedRows],
                    HighlightedCells = [.. data.HighlightedCells]
                };
            }
            return new CsvHighlightData();
        }
    }

    public void SaveCsvHighlights(string filePath, CsvHighlightData data)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            if (data.HighlightedRows.Count == 0 && data.HighlightedCells.Count == 0)
            {
                State.CsvHighlights.Remove(normalized);
            }
            else
            {
                State.CsvHighlights[normalized] = new CsvHighlightData
                {
                    HighlightedRows = [.. data.HighlightedRows.Distinct().Order()],
                    HighlightedCells = [.. data.HighlightedCells.Distinct()]
                };
            }
        }
        Save();
    }

    public MarkdownHighlightData GetMarkdownHighlights(string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            if (State.MarkdownHighlights.TryGetValue(normalized, out var data))
            {
                return new MarkdownHighlightData
                {
                    HighlightedLines = [.. data.HighlightedLines],
                    HighlightedBlocks = [.. data.HighlightedBlocks]
                };
            }
            return new MarkdownHighlightData();
        }
    }

    public void SaveMarkdownHighlights(string filePath, MarkdownHighlightData data)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            if (data.HighlightedLines.Count == 0 && data.HighlightedBlocks.Count == 0)
            {
                State.MarkdownHighlights.Remove(normalized);
            }
            else
            {
                State.MarkdownHighlights[normalized] = new MarkdownHighlightData
                {
                    HighlightedLines = [.. data.HighlightedLines.Distinct().Order()],
                    HighlightedBlocks = [.. data.HighlightedBlocks.Distinct().Order()]
                };
            }
        }
        Save();
    }

    private static AppDataState EnsureDefaultGroup(AppDataState state)
    {
        if (state.PinnedGroups.Count == 0)
        {
            state.PinnedGroups.Add(new PinnedDocumentGroup
            {
                Id = "default",
                Name = "Pinned Workspace",
                FilePaths = []
            });
        }
        return state;
    }

    private static string NormalizePath(string filePath) => Path.GetFullPath(filePath);
}
