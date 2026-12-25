namespace TinyFileViewer.Application.Services;

/// <summary>
/// Manages File Explorer-style selection state (single click, Ctrl+Click toggle,
/// Shift+Click range from anchor, and marquee drag selection) for pinned document cards.
/// </summary>
public sealed class PinnedSelectionModel
{
    private readonly HashSet<string> _selected = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _selected.Count;

    public string? AnchorPath { get; private set; }

    public IReadOnlyCollection<string> SelectedPaths => _selected;

    public bool IsSelected(string path)
        => !string.IsNullOrEmpty(path) && _selected.Contains(path);

    public void SelectClick(
        IReadOnlyList<string> visiblePaths,
        string clickedPath,
        bool isShiftHeld,
        bool isCtrlHeld)
    {
        int clickedIndex = IndexOfPath(visiblePaths, clickedPath);
        if (clickedIndex < 0) return;

        if (isShiftHeld && AnchorPath is not null)
        {
            int anchorIndex = IndexOfPath(visiblePaths, AnchorPath);
            if (anchorIndex >= 0)
            {
                if (!isCtrlHeld)
                {
                    _selected.Clear();
                }

                int start = Math.Min(anchorIndex, clickedIndex);
                int end = Math.Max(anchorIndex, clickedIndex);
                for (int i = start; i <= end; i++)
                {
                    _selected.Add(visiblePaths[i]);
                }

                return;
            }
        }

        if (isCtrlHeld)
        {
            if (!_selected.Add(clickedPath))
            {
                _selected.Remove(clickedPath);
            }

            AnchorPath = clickedPath;
            return;
        }

        _selected.Clear();
        _selected.Add(clickedPath);
        AnchorPath = clickedPath;
    }

    public IReadOnlySet<string> SnapshotSelection()
        => new HashSet<string>(_selected, StringComparer.OrdinalIgnoreCase);

    public void ApplyMarqueeSelection(
        IReadOnlyList<string> hitPaths,
        IReadOnlySet<string>? baselineSelection,
        bool isCtrlHeld,
        bool isShiftHeld)
    {
        _selected.Clear();

        if (isCtrlHeld && baselineSelection is not null)
        {
            _selected.UnionWith(baselineSelection);
            foreach (string path in hitPaths)
            {
                if (!_selected.Add(path))
                {
                    _selected.Remove(path);
                }
            }
        }
        else if (isShiftHeld && baselineSelection is not null)
        {
            _selected.UnionWith(baselineSelection);
            _selected.UnionWith(hitPaths);
        }
        else
        {
            _selected.UnionWith(hitPaths);
        }

        if (hitPaths.Count > 0)
        {
            if (AnchorPath is null || !_selected.Contains(AnchorPath))
            {
                AnchorPath = hitPaths[0];
            }
        }
        else if (!isCtrlHeld && !isShiftHeld)
        {
            AnchorPath = null;
        }
    }

    public void SelectAll(IEnumerable<string> paths)
    {
        string? first = null;
        foreach (string path in paths)
        {
            first ??= path;
            _selected.Add(path);
        }

        if (AnchorPath is null && first is not null)
        {
            AnchorPath = first;
        }
    }

    public void DeselectAll(IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            _selected.Remove(path);
        }

        if (AnchorPath is not null && !_selected.Contains(AnchorPath))
        {
            AnchorPath = null;
        }
    }

    public void Clear()
    {
        _selected.Clear();
        AnchorPath = null;
    }

    public bool Remove(string path)
    {
        bool removed = _selected.Remove(path);
        if (AnchorPath is not null && string.Equals(AnchorPath, path, StringComparison.OrdinalIgnoreCase))
        {
            AnchorPath = null;
        }

        return removed;
    }

    public void PruneTo(IEnumerable<string> validPaths)
    {
        var validSet = validPaths as ISet<string> ?? new HashSet<string>(validPaths, StringComparer.OrdinalIgnoreCase);
        _selected.IntersectWith(validSet);
        if (AnchorPath is not null && !validSet.Contains(AnchorPath))
        {
            AnchorPath = null;
        }
    }

    public List<string> GetOrderedSelection(IEnumerable<string> orderedPaths)
        => orderedPaths.Where(p => _selected.Contains(p)).ToList();

    private static int IndexOfPath(IReadOnlyList<string> paths, string target)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            if (string.Equals(paths[i], target, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }
}
