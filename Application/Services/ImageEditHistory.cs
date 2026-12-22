using TinyFileViewer.Domain;

namespace TinyFileViewer.Application.Services;

/// <summary>
/// Bounded Memento-pattern Undo/Redo history manager for image editing sessions.
/// Tracks dirty state accurately relative to the last saved revision.
/// </summary>
public sealed class ImageEditHistory
{
    private sealed record Snapshot(long RevisionId, RawImageBuffer Image, string Label);

    private readonly int _maxEntries;
    private readonly List<Snapshot> _snapshots = [];
    private RawImageBuffer? _original;
    private int _currentIndex = -1;
    private long _nextRevisionId = 1;
    private long _savedRevisionId;

    public ImageEditHistory(int maxEntries = 25)
    {
        if (maxEntries < 2)
        {
            throw new ArgumentOutOfRangeException(nameof(maxEntries), "History capacity must be at least 2.");
        }
        _maxEntries = maxEntries;
    }

    public bool IsInitialized => _original is not null && _currentIndex >= 0;
    public RawImageBuffer Original => _original ?? throw new InvalidOperationException("Image edit history is not initialized.");
    public RawImageBuffer Current => _currentIndex >= 0 ? _snapshots[_currentIndex].Image : throw new InvalidOperationException("Image edit history is not initialized.");
    public string CurrentLabel => _currentIndex >= 0 ? _snapshots[_currentIndex].Label : string.Empty;

    public bool CanUndo => _currentIndex > 0;
    public bool CanRedo => _currentIndex >= 0 && _currentIndex < _snapshots.Count - 1;
    public bool IsDirty => _currentIndex >= 0 && _snapshots[_currentIndex].RevisionId != _savedRevisionId;
    public int UndoCount => Math.Max(0, _currentIndex);
    public int RedoCount => _currentIndex >= 0 ? Math.Max(0, _snapshots.Count - 1 - _currentIndex) : 0;

    public IReadOnlyList<string> AppliedOperations =>
        _currentIndex <= 0
            ? Array.Empty<string>()
            : _snapshots.Skip(1).Take(_currentIndex).Select(s => s.Label).ToList();

    public void Initialize(RawImageBuffer original)
    {
        ArgumentNullException.ThrowIfNull(original);
        _original = original.Clone();
        _snapshots.Clear();
        long rev = _nextRevisionId++;
        _snapshots.Add(new Snapshot(rev, _original.Clone(), "Original"));
        _currentIndex = 0;
        _savedRevisionId = rev;
    }

    public void Push(RawImageBuffer nextImage, string operationLabel)
    {
        if (!IsInitialized)
        {
            throw new InvalidOperationException("Call Initialize before Push.");
        }
        ArgumentNullException.ThrowIfNull(nextImage);

        // Truncate any redo branch
        if (_currentIndex < _snapshots.Count - 1)
        {
            _snapshots.RemoveRange(_currentIndex + 1, _snapshots.Count - _currentIndex - 1);
        }

        long rev = _nextRevisionId++;
        _snapshots.Add(new Snapshot(rev, nextImage.Clone(), string.IsNullOrWhiteSpace(operationLabel) ? "Edit" : operationLabel));
        _currentIndex = _snapshots.Count - 1;

        // Enforce bounded memory by dropping oldest snapshots beyond capacity
        while (_snapshots.Count > _maxEntries)
        {
            _snapshots.RemoveAt(0);
            _currentIndex--;
        }
    }

    public RawImageBuffer? Undo()
    {
        if (!CanUndo) return null;
        _currentIndex--;
        return Current;
    }

    public RawImageBuffer? Redo()
    {
        if (!CanRedo) return null;
        _currentIndex++;
        return Current;
    }

    public RawImageBuffer ResetToOriginal()
    {
        if (!IsInitialized)
        {
            throw new InvalidOperationException("Image edit history is not initialized.");
        }

        if (_currentIndex == 0 && _snapshots[0].Label == "Original")
        {
            return Current;
        }

        Push(_original!.Clone(), "Reset to Original");
        return Current;
    }

    public void MarkSaved()
    {
        if (!IsInitialized) return;
        _savedRevisionId = _snapshots[_currentIndex].RevisionId;
        _original = Current.Clone();
    }
}
