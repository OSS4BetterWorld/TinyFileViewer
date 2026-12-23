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
                    State = EnsureDefaultWorkspace(new AppDataState());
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
                loaded.Workspaces ??= [];
                loaded.PinnedGroups ??= [];

                State = EnsureDefaultWorkspace(loaded);
            }
            catch
            {
                State = EnsureDefaultWorkspace(new AppDataState());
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

    public Workspace GetActiveWorkspace()
    {
        lock (_sync)
        {
            EnsureDefaultWorkspace(State);
            return GetActiveWorkspaceUnsafe();
        }
    }

    public void SetActiveWorkspace(string workspaceId)
    {
        bool changed = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            if (ws is not null && !string.Equals(State.ActiveWorkspaceId, ws.Id, StringComparison.Ordinal))
            {
                State.ActiveWorkspaceId = ws.Id;
                changed = true;
            }
        }
        if (changed) Save();
    }

    public Workspace CreateWorkspace(string name)
    {
        Workspace created;
        lock (_sync)
        {
            EnsureDefaultWorkspace(State);
            string cleanName = string.IsNullOrWhiteSpace(name)
                ? $"Workspace {State.Workspaces.Count + 1}"
                : name.Trim();

            created = new Workspace
            {
                Name = cleanName,
                PinnedGroups =
                [
                    new PinnedDocumentGroup
                    {
                        Name = "Pinned Group",
                        FilePaths = []
                    }
                ]
            };

            var seenPublicGroupIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var existingWs in State.Workspaces)
            {
                foreach (var group in existingWs.PinnedGroups)
                {
                    if (!group.IsPublic) continue;
                    string originId = string.IsNullOrWhiteSpace(group.SharedFromGroupId) ? group.Id : group.SharedFromGroupId;
                    if (!seenPublicGroupIds.Add(originId)) continue;

                    created.PinnedGroups.Add(CloneSharedGroup(group, originId));
                }
            }

            State.Workspaces.Add(created);
            State.ActiveWorkspaceId = created.Id;
        }
        Save();
        return created;
    }

    public void RenameWorkspace(string workspaceId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            if (ws is not null)
            {
                ws.Name = newName.Trim();
                updated = true;
            }
        }
        if (updated) Save();
    }

    public void DeleteWorkspace(string workspaceId)
    {
        bool removed = false;
        lock (_sync)
        {
            if (State.Workspaces.Count <= 1) return;
            int count = State.Workspaces.RemoveAll(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            if (count > 0)
            {
                removed = true;
                if (!State.Workspaces.Any(w => string.Equals(w.Id, State.ActiveWorkspaceId, StringComparison.Ordinal)))
                {
                    State.ActiveWorkspaceId = State.Workspaces[0].Id;
                }
            }
        }
        if (removed) Save();
    }

    public PinnedDocumentGroup CreatePinnedGroup(string name)
        => CreatePinnedGroup(GetActiveWorkspace().Id, name);

    public PinnedDocumentGroup CreatePinnedGroup(string workspaceId, string name)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? "New Group" : name.Trim();
        var group = new PinnedDocumentGroup { Name = cleanName };
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal))
                ?? throw new ArgumentException($"Workspace '{workspaceId}' not found.", nameof(workspaceId));
            ws.PinnedGroups.Add(group);
        }
        Save();
        return group;
    }

    public void DeletePinnedGroup(string groupId)
        => DeletePinnedGroup(GetActiveWorkspace().Id, groupId);

    public void DeletePinnedGroup(string workspaceId, string groupId)
    {
        bool removed = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            if (ws is null || ws.PinnedGroups.Count <= 1) return;
            removed = ws.PinnedGroups.RemoveAll(g => string.Equals(g.Id, groupId, StringComparison.Ordinal)) > 0;
        }
        if (removed) Save();
    }

    public void RenamePinnedGroup(string groupId, string newName)
        => RenamePinnedGroup(GetActiveWorkspace().Id, groupId, newName);

    public void RenamePinnedGroup(string workspaceId, string groupId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return;
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is not null)
            {
                group.Name = newName.Trim();
                updated = true;
            }
        }
        if (updated) Save();
    }

    public void SetPinnedGroupSortMode(string groupId, PinnedSortMode sortMode)
        => SetPinnedGroupSortMode(GetActiveWorkspace().Id, groupId, sortMode);

    public void SetPinnedGroupSortMode(string workspaceId, string groupId, PinnedSortMode sortMode)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is not null && group.SortMode != sortMode)
            {
                group.SortMode = sortMode;
                updated = true;
            }
        }
        if (updated) Save();
    }

    public PinnedDocumentGroup? SharePinnedGroup(string sourceWorkspaceId, string groupId, string targetWorkspaceId)
    {
        if (string.IsNullOrWhiteSpace(sourceWorkspaceId) ||
            string.IsNullOrWhiteSpace(groupId) ||
            string.IsNullOrWhiteSpace(targetWorkspaceId) ||
            string.Equals(sourceWorkspaceId, targetWorkspaceId, StringComparison.Ordinal))
        {
            return null;
        }

        PinnedDocumentGroup? sharedGroup = null;
        lock (_sync)
        {
            var sourceWs = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, sourceWorkspaceId, StringComparison.Ordinal));
            var targetWs = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, targetWorkspaceId, StringComparison.Ordinal));
            var sourceGroup = sourceWs?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (sourceWs is null || targetWs is null || sourceGroup is null)
            {
                return null;
            }

            sharedGroup = UpsertSharedGroup(targetWs, sourceGroup);
        }

        Save();
        return sharedGroup;
    }

    public int SharePinnedGroupToAll(string sourceWorkspaceId, string groupId)
    {
        if (string.IsNullOrWhiteSpace(sourceWorkspaceId) || string.IsNullOrWhiteSpace(groupId))
        {
            return 0;
        }

        int sharedCount = 0;
        lock (_sync)
        {
            var sourceWs = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, sourceWorkspaceId, StringComparison.Ordinal));
            var sourceGroup = sourceWs?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (sourceWs is null || sourceGroup is null)
            {
                return 0;
            }

            sourceGroup.IsPublic = true;
            foreach (var targetWs in State.Workspaces)
            {
                if (string.Equals(targetWs.Id, sourceWorkspaceId, StringComparison.Ordinal)) continue;
                UpsertSharedGroup(targetWs, sourceGroup);
                sharedCount++;
            }
        }

        Save();
        return sharedCount;
    }

    private static PinnedDocumentGroup UpsertSharedGroup(Workspace targetWs, PinnedDocumentGroup sourceGroup)
    {
        var existing = targetWs.PinnedGroups.FirstOrDefault(g =>
            string.Equals(g.SharedFromGroupId, sourceGroup.Id, StringComparison.Ordinal));
        if (existing is not null)
        {
            existing.Name = sourceGroup.Name;
            existing.FilePaths = [.. sourceGroup.FilePaths];
            existing.FileHighlightColors = new Dictionary<string, string>(sourceGroup.FileHighlightColors, StringComparer.OrdinalIgnoreCase);
            return existing;
        }

        var cloned = CloneSharedGroup(sourceGroup, sourceGroup.Id);
        targetWs.PinnedGroups.Add(cloned);
        return cloned;
    }

    private static PinnedDocumentGroup CloneSharedGroup(PinnedDocumentGroup sourceGroup, string sourceGroupId)
        => new()
        {
            Name = sourceGroup.Name,
            FilePaths = [.. sourceGroup.FilePaths],
            FileHighlightColors = new Dictionary<string, string>(sourceGroup.FileHighlightColors, StringComparer.OrdinalIgnoreCase),
            SharedFromGroupId = sourceGroupId
        };

    public void PinFileToGroup(string groupId, string filePath)
        => PinFileToGroup(GetActiveWorkspace().Id, groupId, filePath);

    public void PinFileToGroup(string workspaceId, string groupId, string filePath)
    {
        string normalized = NormalizePath(filePath);
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is null) return;
            if (!group.FilePaths.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                group.FilePaths.Add(normalized);
                updated = true;
            }
        }
        if (updated) Save();
    }

    public void UnpinFileFromGroup(string groupId, string filePath)
        => UnpinFileFromGroup(GetActiveWorkspace().Id, groupId, filePath);

    public void UnpinFileFromGroup(string workspaceId, string groupId, string filePath)
    {
        string normalized = NormalizePath(filePath);
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is not null)
            {
                bool removedPath = group.FilePaths.RemoveAll(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)) > 0;
                bool removedColor = group.FileHighlightColors.Remove(normalized);
                updated = removedPath || removedColor;
            }
        }
        if (updated) Save();
    }

    public string? GetPinnedFileHighlightColor(string groupId, string filePath)
        => GetPinnedFileHighlightColor(GetActiveWorkspace().Id, groupId, filePath);

    public string? GetPinnedFileHighlightColor(string workspaceId, string groupId, string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is null) return null;
            return group.FileHighlightColors.TryGetValue(normalized, out string? hex) ? hex : null;
        }
    }

    public string? GetFileHighlightColor(string filePath, string? preferredGroupId = null)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            var ws = GetActiveWorkspace();
            if (!string.IsNullOrWhiteSpace(preferredGroupId))
            {
                var preferred = ws.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, preferredGroupId, StringComparison.Ordinal));
                if (preferred is not null &&
                    preferred.FilePaths.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)) &&
                    preferred.FileHighlightColors.TryGetValue(normalized, out string? preferredHex) &&
                    !string.IsNullOrWhiteSpace(preferredHex))
                {
                    return preferredHex;
                }
            }

            foreach (var group in ws.PinnedGroups)
            {
                if (group.FilePaths.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)) &&
                    group.FileHighlightColors.TryGetValue(normalized, out string? hex) &&
                    !string.IsNullOrWhiteSpace(hex))
                {
                    return hex;
                }
            }

            return null;
        }
    }

    public void SetPinnedFileHighlightColor(string groupId, string filePath, string? colorHex)
        => SetPinnedFileHighlightColor(GetActiveWorkspace().Id, groupId, filePath, colorHex);

    public void SetPinnedFileHighlightColor(string workspaceId, string groupId, string filePath, string? colorHex)
    {
        string normalized = NormalizePath(filePath);
        bool clearRequested = string.IsNullOrWhiteSpace(colorHex);
        string? canonicalHex = clearRequested ? null : PinnedFileHighlightPalette.NormalizeHex(colorHex);
        if (!clearRequested && canonicalHex is null) return;

        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is null) return;

            if (clearRequested)
            {
                updated = group.FileHighlightColors.Remove(normalized);
            }
            else if (group.FilePaths.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)))
            {
                if (!group.FileHighlightColors.TryGetValue(normalized, out string? existing) ||
                    !string.Equals(existing, canonicalHex, StringComparison.OrdinalIgnoreCase))
                {
                    group.FileHighlightColors[normalized] = canonicalHex!;
                    updated = true;
                }
            }
        }
        if (updated) Save();
    }

    public CsvHighlightData GetCsvHighlights(string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            return State.CsvHighlights.TryGetValue(normalized, out var data)
                ? CloneCsvHighlightData(data)
                : new CsvHighlightData();
        }
    }

    public void SaveCsvHighlights(string filePath, CsvHighlightData data)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            if (IsCsvHighlightDataEmpty(data))
            {
                State.CsvHighlights.Remove(normalized);
            }
            else
            {
                State.CsvHighlights[normalized] = NormalizeCsvHighlightData(data);
            }
        }
        Save();
    }

    public CsvHighlightData GetXlsxHighlights(string filePath, string sheetName)
    {
        string normalized = NormalizePath(filePath);
        string sheetKey = sheetName ?? string.Empty;
        lock (_sync)
        {
            if (State.XlsxHighlights.TryGetValue(normalized, out var sheets) &&
                sheets.TryGetValue(sheetKey, out var data))
            {
                return CloneCsvHighlightData(data);
            }
            return new CsvHighlightData();
        }
    }

    public void SaveXlsxHighlights(string filePath, string sheetName, CsvHighlightData data)
    {
        string normalized = NormalizePath(filePath);
        string sheetKey = sheetName ?? string.Empty;
        lock (_sync)
        {
            if (IsCsvHighlightDataEmpty(data))
            {
                if (State.XlsxHighlights.TryGetValue(normalized, out var sheets))
                {
                    sheets.Remove(sheetKey);
                    if (sheets.Count == 0)
                    {
                        State.XlsxHighlights.Remove(normalized);
                    }
                }
            }
            else
            {
                if (!State.XlsxHighlights.TryGetValue(normalized, out var sheets))
                {
                    sheets = new Dictionary<string, CsvHighlightData>(StringComparer.OrdinalIgnoreCase);
                    State.XlsxHighlights[normalized] = sheets;
                }
                sheets[sheetKey] = NormalizeCsvHighlightData(data);
            }
        }
        Save();
    }

    private static bool IsCsvHighlightDataEmpty(CsvHighlightData data) =>
        data.HighlightedRows.Count == 0 &&
        data.HighlightedCells.Count == 0 &&
        data.HighlightedRowColors.Count == 0 &&
        data.HighlightedCellColors.Count == 0;

    private static CsvHighlightData CloneCsvHighlightData(CsvHighlightData data) => new()
    {
        HighlightedRows = [.. data.HighlightedRows],
        HighlightedCells = [.. data.HighlightedCells],
        HighlightedRowColors = new Dictionary<int, string>(data.HighlightedRowColors ?? []),
        HighlightedCellColors = [.. data.HighlightedCellColors ?? []]
    };

    private static CsvHighlightData NormalizeCsvHighlightData(CsvHighlightData data) => new()
    {
        HighlightedRows = [.. data.HighlightedRows.Distinct().Order()],
        HighlightedCells = [.. data.HighlightedCells.Distinct()],
        HighlightedRowColors = new Dictionary<int, string>(data.HighlightedRowColors),
        HighlightedCellColors = [.. data.HighlightedCellColors.Distinct()]
    };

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
                    HighlightedBlocks = [.. data.HighlightedBlocks],
                    HighlightedLineColors = new Dictionary<int, string>(data.HighlightedLineColors ?? []),
                    HighlightedBlockColors = new Dictionary<int, string>(data.HighlightedBlockColors ?? [])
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
            if (data.HighlightedLines.Count == 0 &&
                data.HighlightedBlocks.Count == 0 &&
                data.HighlightedLineColors.Count == 0 &&
                data.HighlightedBlockColors.Count == 0)
            {
                State.MarkdownHighlights.Remove(normalized);
            }
            else
            {
                State.MarkdownHighlights[normalized] = new MarkdownHighlightData
                {
                    HighlightedLines = [.. data.HighlightedLines.Distinct().Order()],
                    HighlightedBlocks = [.. data.HighlightedBlocks.Distinct().Order()],
                    HighlightedLineColors = new Dictionary<int, string>(data.HighlightedLineColors),
                    HighlightedBlockColors = new Dictionary<int, string>(data.HighlightedBlockColors)
                };
            }
        }
        Save();
    }

    private Workspace GetActiveWorkspaceUnsafe()
    {
        return State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, State.ActiveWorkspaceId, StringComparison.Ordinal))
            ?? State.Workspaces[0];
    }

    private static AppDataState EnsureDefaultWorkspace(AppDataState state)
    {
        if (state.Workspaces.Count == 0)
        {
            var migratedGroups = state.PinnedGroups.Count > 0
                ? [.. state.PinnedGroups]
                : new List<PinnedDocumentGroup>();
            state.PinnedGroups.Clear();

            state.Workspaces.Add(new Workspace
            {
                Id = "default",
                Name = "Default Workspace",
                PinnedGroups = migratedGroups
            });
        }

        foreach (var ws in state.Workspaces)
        {
            ws.PinnedGroups ??= [];
            foreach (var g in ws.PinnedGroups)
            {
                g.FilePaths ??= [];
                g.FileHighlightColors = new Dictionary<string, string>(
                    g.FileHighlightColors ?? [],
                    StringComparer.OrdinalIgnoreCase);
            }
            EnsureDefaultGroup(ws);
        }

        if (!state.Workspaces.Any(w => string.Equals(w.Id, state.ActiveWorkspaceId, StringComparison.Ordinal)))
        {
            state.ActiveWorkspaceId = state.Workspaces[0].Id;
        }

        return state;
    }

    private static void EnsureDefaultGroup(Workspace workspace)
    {
        if (workspace.PinnedGroups.Count == 0)
        {
            workspace.PinnedGroups.Add(new PinnedDocumentGroup
            {
                Id = workspace.Id == "default" ? "default" : Guid.NewGuid().ToString("N"),
                Name = "Pinned Group",
                FilePaths = []
            });
        }
    }

    private static string NormalizePath(string filePath) => Path.GetFullPath(filePath);
}
