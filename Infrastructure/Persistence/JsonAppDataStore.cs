using System.IO;
using System.Text.Json;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Application.Services;
using TinyFileViewer.Application.Telemetry;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Persistence;

/// <summary>
/// Persists recent documents, pinned document groups, and per-file highlight settings in AppData.
/// </summary>
public sealed partial class JsonAppDataStore : IAppDataStore, IChecklistStore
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
                loaded.TextAttentionConfigs = new Dictionary<string, TextAttentionConfig>(
                    loaded.TextAttentionConfigs ?? [],
                    StringComparer.OrdinalIgnoreCase);
                loaded.RecentDocuments ??= [];
                loaded.Workspaces ??= [];
                loaded.PinnedGroups ??= [];
                loaded.SharedGroups ??= [];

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

            var snapshot = BuildSerializationSnapshot();
            string json = JsonSerializer.Serialize(snapshot, JsonOptions);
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

    public void UpdateFilePath(string oldFilePath, string newFilePath)
    {
        if (string.IsNullOrWhiteSpace(oldFilePath) || string.IsNullOrWhiteSpace(newFilePath))
        {
            return;
        }

        string normalizedOld = NormalizePath(oldFilePath);
        string normalizedNew = NormalizePath(newFilePath);
        if (string.Equals(normalizedOld, normalizedNew, StringComparison.Ordinal))
        {
            return;
        }

        bool updated = false;
        lock (_sync)
        {
            // 1. Update recent documents (preserving order & timestamp)
            for (int i = 0; i < State.RecentDocuments.Count; i++)
            {
                var entry = State.RecentDocuments[i];
                if (string.Equals(entry.FilePath, normalizedOld, StringComparison.OrdinalIgnoreCase))
                {
                    State.RecentDocuments[i] = entry with { FilePath = normalizedNew };
                    updated = true;
                }
            }

            // 2. Update all pinned groups across all workspaces, shared groups, and legacy groups
            var visitedGroups = new HashSet<PinnedDocumentGroup>(ReferenceEqualityComparer.Instance);
            void UpdateGroup(PinnedDocumentGroup group)
            {
                if (!visitedGroups.Add(group)) return;
                for (int i = 0; i < group.FilePaths.Count; i++)
                {
                    if (string.Equals(group.FilePaths[i], normalizedOld, StringComparison.OrdinalIgnoreCase))
                    {
                        group.FilePaths[i] = normalizedNew;
                        updated = true;
                    }
                }

                if (group.FileHighlightColors.TryGetValue(normalizedOld, out string? colorHex))
                {
                    group.FileHighlightColors.Remove(normalizedOld);
                    group.FileHighlightColors[normalizedNew] = colorHex;
                    updated = true;
                }
            }

            foreach (var g in State.PinnedGroups) UpdateGroup(g);
            foreach (var g in State.SharedGroups) UpdateGroup(g);
            foreach (var ws in State.Workspaces)
            {
                foreach (var g in ws.PinnedGroups) UpdateGroup(g);
            }

            // 3. Migrate per-file highlights
            if (State.CsvHighlights.TryGetValue(normalizedOld, out var csvData))
            {
                State.CsvHighlights.Remove(normalizedOld);
                State.CsvHighlights[normalizedNew] = csvData;
                updated = true;
            }

            if (State.XlsxHighlights.TryGetValue(normalizedOld, out var xlsxData))
            {
                State.XlsxHighlights.Remove(normalizedOld);
                State.XlsxHighlights[normalizedNew] = xlsxData;
                updated = true;
            }

            if (State.MarkdownHighlights.TryGetValue(normalizedOld, out var mdData))
            {
                State.MarkdownHighlights.Remove(normalizedOld);
                State.MarkdownHighlights[normalizedNew] = mdData;
                updated = true;
            }

            // 4. Update AttentionLines source file path references if renamed/moved
            foreach (var cfg in State.TextAttentionConfigs.Values)
            {
                if (!string.IsNullOrWhiteSpace(cfg.SourceFilePath) &&
                    string.Equals(NormalizePath(cfg.SourceFilePath), normalizedOld, StringComparison.OrdinalIgnoreCase))
                {
                    cfg.SourceFilePath = normalizedNew;
                    updated = true;
                }
            }
        }

        if (updated)
        {
            Save();
        }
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

            foreach (var group in State.SharedGroups)
            {
                if (!group.IsPublic) continue;
                AttachSharedGroupReference(created, group);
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
            ChecklistService.ApplyDefaultChecklistToGroup(ws, group);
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
            bool removedGroup = ws.PinnedGroups.RemoveAll(g => string.Equals(g.Id, groupId, StringComparison.Ordinal)) > 0;
            bool removedRef = ws.SharedGroupIds.RemoveAll(id => string.Equals(id, groupId, StringComparison.Ordinal)) > 0;
            removed = removedGroup || removedRef;
            if (removed && !State.Workspaces.Any(w =>
                    w.SharedGroupIds.Any(id => string.Equals(id, groupId, StringComparison.Ordinal)) ||
                    w.PinnedGroups.Any(g => string.Equals(g.Id, groupId, StringComparison.Ordinal))))
            {
                State.SharedGroups.RemoveAll(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            }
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

            sharedGroup = EnsureCanonicalSharedGroup(sourceWs, sourceGroup);
            AttachSharedGroupReference(targetWs, sharedGroup);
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

            var canonical = EnsureCanonicalSharedGroup(sourceWs, sourceGroup);
            canonical.IsPublic = true;
            foreach (var targetWs in State.Workspaces)
            {
                if (string.Equals(targetWs.Id, sourceWorkspaceId, StringComparison.Ordinal)) continue;
                AttachSharedGroupReference(targetWs, canonical);
                sharedCount++;
            }
        }

        Save();
        return sharedCount;
    }

    private PinnedDocumentGroup EnsureCanonicalSharedGroup(Workspace sourceWs, PinnedDocumentGroup group)
    {
        var existing = State.SharedGroups.FirstOrDefault(g => string.Equals(g.Id, group.Id, StringComparison.Ordinal));
        if (existing is null)
        {
            group.SharedFromGroupId = null;
            State.SharedGroups.Add(group);
            existing = group;
        }

        AttachSharedGroupReference(sourceWs, existing);
        return existing;
    }

    private static void AttachSharedGroupReference(Workspace workspace, PinnedDocumentGroup canonicalGroup)
    {
        if (!workspace.SharedGroupIds.Any(id => string.Equals(id, canonicalGroup.Id, StringComparison.Ordinal)))
        {
            workspace.SharedGroupIds.Add(canonicalGroup.Id);
        }

        int existingIndex = workspace.PinnedGroups.FindIndex(g =>
            string.Equals(g.Id, canonicalGroup.Id, StringComparison.Ordinal));
        if (existingIndex >= 0)
        {
            workspace.PinnedGroups[existingIndex] = canonicalGroup;
        }
        else
        {
            workspace.PinnedGroups.Add(canonicalGroup);
        }
    }

    private AppDataState BuildSerializationSnapshot()
    {
        var sharedIdSet = new HashSet<string>(
            State.SharedGroups.Select(g => g.Id),
            StringComparer.Ordinal);

        return new AppDataState
        {
            RecentDocuments = State.RecentDocuments,
            ActiveWorkspaceId = State.ActiveWorkspaceId,
            PinnedGroups = State.PinnedGroups,
            SharedGroups = State.SharedGroups,
            CsvHighlights = State.CsvHighlights,
            XlsxHighlights = State.XlsxHighlights,
            MarkdownHighlights = State.MarkdownHighlights,
            CsvViewConfigs = State.CsvViewConfigs,
            XlsxViewConfigs = State.XlsxViewConfigs,
            TextAttentionConfigs = State.TextAttentionConfigs,
            Workspaces = State.Workspaces.Select(ws => new Workspace
            {
                Id = ws.Id,
                Name = ws.Name,
                SharedGroupIds = ws.SharedGroupIds
                    .Where(id => sharedIdSet.Contains(id))
                    .Distinct(StringComparer.Ordinal)
                    .ToList(),
                PinnedGroups = ws.PinnedGroups
                    .Where(g => !sharedIdSet.Contains(g.Id))
                    .ToList(),
                ColorPalette = PinnedFileHighlightPalette.NormalizePalette(ws.ColorPalette),
                Checklists = ws.Checklists ?? [],
                DefaultChecklistId = ws.DefaultChecklistId
            }).ToList()
        };
    }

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

    public int MovePinnedFilesToGroup(string sourceGroupId, string targetGroupId, IEnumerable<string> filePaths)
        => MovePinnedFilesToGroup(GetActiveWorkspace().Id, sourceGroupId, targetGroupId, filePaths);

    public int MovePinnedFilesToGroup(string workspaceId, string sourceGroupId, string targetGroupId, IEnumerable<string> filePaths)
    {
        if (string.IsNullOrWhiteSpace(sourceGroupId) ||
            string.IsNullOrWhiteSpace(targetGroupId) ||
            string.Equals(sourceGroupId, targetGroupId, StringComparison.Ordinal))
        {
            return 0;
        }

        int movedCount = 0;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var sourceGroup = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, sourceGroupId, StringComparison.Ordinal));
            var targetGroup = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, targetGroupId, StringComparison.Ordinal));
            if (sourceGroup is null || targetGroup is null) return 0;

            foreach (string rawPath in filePaths)
            {
                if (string.IsNullOrWhiteSpace(rawPath)) continue;
                string normalized = NormalizePath(rawPath);

                int removed = sourceGroup.FilePaths.RemoveAll(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase));
                if (removed == 0) continue;

                if (sourceGroup.FileHighlightColors.TryGetValue(normalized, out string? hex))
                {
                    sourceGroup.FileHighlightColors.Remove(normalized);
                    if (!string.IsNullOrWhiteSpace(hex) && !targetGroup.FileHighlightColors.ContainsKey(normalized))
                    {
                        targetGroup.FileHighlightColors[normalized] = hex;
                    }
                }

                if (!targetGroup.FilePaths.Any(p => string.Equals(p, normalized, StringComparison.OrdinalIgnoreCase)))
                {
                    targetGroup.FilePaths.Add(normalized);
                }

                movedCount++;
            }
        }

        if (movedCount > 0) Save();
        return movedCount;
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

    public IReadOnlyList<HighlightColorPreset> GetEffectiveColorPalette(string workspaceId, string? groupId = null)
    {
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = string.IsNullOrWhiteSpace(groupId)
                ? null
                : ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            return PinnedFileHighlightPalette.ResolvePalette(group?.CustomColorPalette, ws?.ColorPalette);
        }
    }

    public void SetWorkspaceColorPalette(string workspaceId, IReadOnlyList<HighlightColorPreset>? palette)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            if (ws is null) return;
            ws.ColorPalette = PinnedFileHighlightPalette.NormalizePalette(palette);
            updated = true;
        }
        if (updated) Save();
    }

    public void SetPinnedGroupColorPalette(string workspaceId, string groupId, IReadOnlyList<HighlightColorPreset>? palette)
    {
        bool updated = false;
        lock (_sync)
        {
            var ws = State.Workspaces.FirstOrDefault(w => string.Equals(w.Id, workspaceId, StringComparison.Ordinal));
            var group = ws?.PinnedGroups.FirstOrDefault(g => string.Equals(g.Id, groupId, StringComparison.Ordinal));
            if (group is null) return;
            group.CustomColorPalette = PinnedFileHighlightPalette.NormalizePalette(palette);
            updated = true;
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
        (data.HighlightedColumns is null || data.HighlightedColumns.Count == 0) &&
        data.HighlightedCells.Count == 0 &&
        data.HighlightedRowColors.Count == 0 &&
        (data.HighlightedColumnColors is null || data.HighlightedColumnColors.Count == 0) &&
        data.HighlightedCellColors.Count == 0;

    private static CsvHighlightData CloneCsvHighlightData(CsvHighlightData data) => new()
    {
        HighlightedRows = [.. data.HighlightedRows],
        HighlightedColumns = [.. data.HighlightedColumns ?? []],
        HighlightedCells = [.. data.HighlightedCells],
        HighlightedRowColors = new Dictionary<int, string>(data.HighlightedRowColors ?? []),
        HighlightedColumnColors = new Dictionary<int, string>(data.HighlightedColumnColors ?? []),
        HighlightedCellColors = [.. data.HighlightedCellColors ?? []]
    };

    private static CsvHighlightData NormalizeCsvHighlightData(CsvHighlightData data) => new()
    {
        HighlightedRows = [.. data.HighlightedRows.Distinct().Order()],
        HighlightedColumns = [.. (data.HighlightedColumns ?? []).Where(i => i >= 0).Distinct().Order()],
        HighlightedCells = [.. data.HighlightedCells.Distinct()],
        HighlightedRowColors = new Dictionary<int, string>(data.HighlightedRowColors),
        HighlightedColumnColors = new Dictionary<int, string>(data.HighlightedColumnColors ?? []),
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

    public TabularViewConfig GetCsvViewConfig(string filePath)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            return State.CsvViewConfigs.TryGetValue(normalized, out var cfg)
                ? CloneTabularViewConfig(cfg)
                : new TabularViewConfig();
        }
    }

    public void SaveCsvViewConfig(string filePath, TabularViewConfig config)
    {
        string normalized = NormalizePath(filePath);
        lock (_sync)
        {
            if (IsTabularViewConfigEmpty(config))
            {
                State.CsvViewConfigs.Remove(normalized);
            }
            else
            {
                State.CsvViewConfigs[normalized] = NormalizeTabularViewConfig(config);
            }
        }
        Save();
    }

    public TabularViewConfig GetXlsxViewConfig(string filePath, string sheetName)
    {
        string normalized = NormalizePath(filePath);
        string sheetKey = sheetName ?? string.Empty;
        lock (_sync)
        {
            if (State.XlsxViewConfigs.TryGetValue(normalized, out var sheets) &&
                sheets.TryGetValue(sheetKey, out var cfg))
            {
                return CloneTabularViewConfig(cfg);
            }
            return new TabularViewConfig();
        }
    }

    public void SaveXlsxViewConfig(string filePath, string sheetName, TabularViewConfig config)
    {
        string normalized = NormalizePath(filePath);
        string sheetKey = sheetName ?? string.Empty;
        lock (_sync)
        {
            if (IsTabularViewConfigEmpty(config))
            {
                if (State.XlsxViewConfigs.TryGetValue(normalized, out var sheets))
                {
                    sheets.Remove(sheetKey);
                    if (sheets.Count == 0)
                    {
                        State.XlsxViewConfigs.Remove(normalized);
                    }
                }
            }
            else
            {
                if (!State.XlsxViewConfigs.TryGetValue(normalized, out var sheets))
                {
                    sheets = new Dictionary<string, TabularViewConfig>(StringComparer.OrdinalIgnoreCase);
                    State.XlsxViewConfigs[normalized] = sheets;
                }
                sheets[sheetKey] = NormalizeTabularViewConfig(config);
            }
        }
        Save();
    }

    private static bool IsTabularViewConfigEmpty(TabularViewConfig config) =>
        (config.HiddenColumns is null || config.HiddenColumns.Count == 0) &&
        (config.ExcludedColumns is null || config.ExcludedColumns.Count == 0) &&
        (config.HiddenSheets is null || config.HiddenSheets.Count == 0) &&
        (config.ExcludedSheets is null || config.ExcludedSheets.Count == 0) &&
        config.AutoHideEmptyColumns &&
        config.StartRow is null &&
        config.EndRow is null &&
        config.StartColumn is null &&
        config.EndColumn is null;

    private static TabularViewConfig CloneTabularViewConfig(TabularViewConfig config) => new()
    {
        HiddenColumns = [.. config.HiddenColumns ?? []],
        ExcludedColumns = [.. config.ExcludedColumns ?? []],
        HiddenSheets = [.. config.HiddenSheets ?? []],
        ExcludedSheets = [.. config.ExcludedSheets ?? []],
        AutoHideEmptyColumns = config.AutoHideEmptyColumns,
        StartRow = config.StartRow,
        EndRow = config.EndRow,
        StartColumn = config.StartColumn,
        EndColumn = config.EndColumn
    };

    private static TabularViewConfig NormalizeTabularViewConfig(TabularViewConfig config) => new()
    {
        HiddenColumns = [.. (config.HiddenColumns ?? []).Where(i => i >= 0).Distinct().Order()],
        ExcludedColumns = [.. (config.ExcludedColumns ?? []).Where(i => i >= 0).Distinct().Order()],
        HiddenSheets = [.. (config.HiddenSheets ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase)],
        ExcludedSheets = [.. (config.ExcludedSheets ?? []).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase)],
        AutoHideEmptyColumns = config.AutoHideEmptyColumns,
        StartRow = config.StartRow is > 0 ? config.StartRow : null,
        EndRow = config.EndRow is > 0 ? config.EndRow : null,
        StartColumn = config.StartColumn is > 0 ? config.StartColumn : null,
        EndColumn = config.EndColumn is > 0 ? config.EndColumn : null
    };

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

    public TextAttentionConfig GetTextAttentionConfig(string fileName)
    {
        string key = NormalizeFileNameKey(fileName);
        if (string.IsNullOrEmpty(key))
        {
            return new TextAttentionConfig();
        }

        lock (_sync)
        {
            State.TextAttentionConfigs ??= new Dictionary<string, TextAttentionConfig>(StringComparer.OrdinalIgnoreCase);
            if (State.TextAttentionConfigs.TryGetValue(key, out var config))
            {
                return new TextAttentionConfig
                {
                    AttentionLines = [.. (config.AttentionLines ?? []).Where(n => n > 0).Distinct().Order()],
                    SourceFilePath = config.SourceFilePath
                };
            }
            return new TextAttentionConfig();
        }
    }

    public void SaveTextAttentionConfig(string fileName, TextAttentionConfig config)
    {
        string key = NormalizeFileNameKey(fileName);
        if (string.IsNullOrEmpty(key)) return;

        var normalizedLines = (config.AttentionLines ?? [])
            .Where(n => n > 0)
            .Distinct()
            .Order()
            .ToList();
        string? normalizedSource = string.IsNullOrWhiteSpace(config.SourceFilePath)
            ? null
            : NormalizePath(config.SourceFilePath);

        lock (_sync)
        {
            State.TextAttentionConfigs ??= new Dictionary<string, TextAttentionConfig>(StringComparer.OrdinalIgnoreCase);
            if (normalizedLines.Count == 0 && normalizedSource is null)
            {
                State.TextAttentionConfigs.Remove(key);
            }
            else
            {
                State.TextAttentionConfigs[key] = new TextAttentionConfig
                {
                    AttentionLines = normalizedLines,
                    SourceFilePath = normalizedSource
                };
            }
        }
        Save();
    }

    private static string NormalizeFileNameKey(string fileNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(fileNameOrPath)) return string.Empty;
        return Path.GetFileName(fileNameOrPath.Trim());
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

        state.SharedGroups ??= [];
        foreach (var g in state.SharedGroups)
        {
            NormalizeGroup(g);
        }

        foreach (var ws in state.Workspaces)
        {
            ws.PinnedGroups ??= [];
            ws.SharedGroupIds ??= [];
            ws.ColorPalette = PinnedFileHighlightPalette.NormalizePalette(ws.ColorPalette);
            ws.Checklists ??= [];
            foreach (var checklist in ws.Checklists)
            {
                ChecklistService.NormalizeChecklist(checklist);
            }
            if (!string.IsNullOrWhiteSpace(ws.DefaultChecklistId) &&
                !ws.Checklists.Any(c => string.Equals(c.Id, ws.DefaultChecklistId, StringComparison.Ordinal)))
            {
                ws.DefaultChecklistId = null;
            }
            foreach (var g in ws.PinnedGroups)
            {
                NormalizeGroup(g);
            }
        }

        MigrateAndHydrateSharedGroups(state);

        foreach (var ws in state.Workspaces)
        {
            EnsureDefaultGroup(ws);
        }

        if (!state.Workspaces.Any(w => string.Equals(w.Id, state.ActiveWorkspaceId, StringComparison.Ordinal)))
        {
            state.ActiveWorkspaceId = state.Workspaces[0].Id;
        }

        return state;
    }

    private static void NormalizeGroup(PinnedDocumentGroup g)
    {
        g.FilePaths ??= [];
        g.FileHighlightColors = new Dictionary<string, string>(
            g.FileHighlightColors ?? [],
            StringComparer.OrdinalIgnoreCase);
        g.CustomColorPalette = PinnedFileHighlightPalette.NormalizePalette(g.CustomColorPalette);
        g.Checklists ??= [];
        foreach (var checklist in g.Checklists)
        {
            ChecklistService.NormalizeChecklist(checklist);
        }
    }

    private static void MigrateAndHydrateSharedGroups(AppDataState state)
    {
        var allGroupsById = new Dictionary<string, PinnedDocumentGroup>(StringComparer.Ordinal);
        foreach (var g in state.SharedGroups)
        {
            allGroupsById.TryAdd(g.Id, g);
        }
        foreach (var ws in state.Workspaces)
        {
            foreach (var g in ws.PinnedGroups)
            {
                allGroupsById.TryAdd(g.Id, g);
            }
        }

        string ResolveRootId(PinnedDocumentGroup group)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { group.Id };
            string currentId = group.Id;
            PinnedDocumentGroup current = group;

            while (!string.IsNullOrWhiteSpace(current.SharedFromGroupId))
            {
                string parentId = current.SharedFromGroupId;
                if (!visited.Add(parentId)) break;
                if (!allGroupsById.TryGetValue(parentId, out var parent))
                {
                    currentId = parentId;
                    break;
                }

                currentId = parent.Id;
                current = parent;
            }

            return currentId;
        }

        var sharedRootIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in state.SharedGroups)
        {
            sharedRootIds.Add(ResolveRootId(g));
        }
        foreach (var ws in state.Workspaces)
        {
            foreach (var g in ws.PinnedGroups)
            {
                if (g.IsPublic || !string.IsNullOrWhiteSpace(g.SharedFromGroupId))
                {
                    sharedRootIds.Add(ResolveRootId(g));
                }
            }
        }

        var canonicalByRootId = new Dictionary<string, PinnedDocumentGroup>(StringComparer.Ordinal);
        var idRedirect = new Dictionary<string, string>(StringComparer.Ordinal);

        // Prefer groups already stored in State.SharedGroups as canonical instances.
        foreach (var g in state.SharedGroups)
        {
            string rootId = ResolveRootId(g);
            if (!canonicalByRootId.TryGetValue(rootId, out var canonical))
            {
                g.SharedFromGroupId = null;
                canonicalByRootId[rootId] = g;
                canonical = g;
            }
            else if (g.IsPublic)
            {
                canonical.IsPublic = true;
            }
            idRedirect[g.Id] = canonical.Id;
        }

        // Promote root groups (and fallback clones) from workspaces into canonical shared groups.
        foreach (var rootId in sharedRootIds)
        {
            if (canonicalByRootId.ContainsKey(rootId)) continue;
            if (allGroupsById.TryGetValue(rootId, out var rootGroup))
            {
                rootGroup.SharedFromGroupId = null;
                canonicalByRootId[rootId] = rootGroup;
                idRedirect[rootGroup.Id] = rootGroup.Id;
            }
        }

        foreach (var ws in state.Workspaces)
        {
            foreach (var g in ws.PinnedGroups)
            {
                string rootId = ResolveRootId(g);
                if (!sharedRootIds.Contains(rootId)) continue;

                if (!canonicalByRootId.TryGetValue(rootId, out var canonical))
                {
                    g.SharedFromGroupId = null;
                    canonicalByRootId[rootId] = g;
                    canonical = g;
                }
                else if (g.IsPublic)
                {
                    canonical.IsPublic = true;
                }

                idRedirect[g.Id] = canonical.Id;
            }
        }

        var canonicalById = canonicalByRootId.Values
            .GroupBy(g => g.Id, StringComparer.Ordinal)
            .ToDictionary(grp => grp.Key, grp => grp.First(), StringComparer.Ordinal);
        state.SharedGroups = [.. canonicalById.Values];

        foreach (var ws in state.Workspaces)
        {
            var hydratedGroups = new List<PinnedDocumentGroup>();
            var hydratedSharedIds = new List<string>();
            var seenIds = new HashSet<string>(StringComparer.Ordinal);

            foreach (var g in ws.PinnedGroups)
            {
                if (idRedirect.TryGetValue(g.Id, out string? canonicalId) &&
                    canonicalById.TryGetValue(canonicalId, out var canonical))
                {
                    if (seenIds.Add(canonical.Id))
                    {
                        hydratedGroups.Add(canonical);
                        hydratedSharedIds.Add(canonical.Id);
                    }
                }
                else if (seenIds.Add(g.Id))
                {
                    hydratedGroups.Add(g);
                }
            }

            foreach (var refId in ws.SharedGroupIds)
            {
                string mappedId = idRedirect.TryGetValue(refId, out string? redirected) ? redirected : refId;
                if (canonicalById.TryGetValue(mappedId, out var canonical) && seenIds.Add(canonical.Id))
                {
                    hydratedGroups.Add(canonical);
                    hydratedSharedIds.Add(canonical.Id);
                }
            }

            ws.PinnedGroups = hydratedGroups;
            ws.SharedGroupIds = hydratedSharedIds;
        }

        // Ensure every Public shared group is referenced once in every workspace.
        foreach (var publicGroup in state.SharedGroups)
        {
            if (!publicGroup.IsPublic) continue;
            foreach (var ws in state.Workspaces)
            {
                AttachSharedGroupReference(ws, publicGroup);
            }
        }
    }

    private static void EnsureDefaultGroup(Workspace workspace)
    {
        if (workspace.PinnedGroups.Count == 0)
        {
            var group = new PinnedDocumentGroup
            {
                Id = workspace.Id == "default" ? "default" : Guid.NewGuid().ToString("N"),
                Name = "Pinned Group",
                FilePaths = []
            };
            ChecklistService.ApplyDefaultChecklistToGroup(workspace, group);
            workspace.PinnedGroups.Add(group);
        }
    }

    private static string NormalizePath(string filePath) => Path.GetFullPath(filePath);
}
