using System.Collections;
using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Virtualization;

/// <summary>
/// Virtualizing IList adapter over ILineIndexedFileSource so WPF ListBox
/// materializes only the currently visible lines in the viewport.
/// </summary>
public sealed class VirtualizingTextLineList : IList<TextLine>, IList
{
    private readonly ILineIndexedFileSource _source;
    private readonly int[]? _filteredLineNumbers;

    public VirtualizingTextLineList(ILineIndexedFileSource source, int[]? filteredLineNumbers = null)
    {
        _source = source;
        _filteredLineNumbers = filteredLineNumbers;
    }

    public int Count => _filteredLineNumbers?.Length ?? _source.LineCount;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;

    public TextLine this[int index]
    {
        get
        {
            int lineNumber = _filteredLineNumbers is not null
                ? _filteredLineNumbers[index]
                : index + 1;
            return _source.GetLine(lineNumber);
        }
        set => throw new NotSupportedException();
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw new NotSupportedException();
    }

    public int IndexOfLineNumber(int oneBasedLineNumber)
    {
        if (_filteredLineNumbers is null)
        {
            return oneBasedLineNumber >= 1 && oneBasedLineNumber <= _source.LineCount
                ? oneBasedLineNumber - 1
                : -1;
        }

        return Array.BinarySearch(_filteredLineNumbers, oneBasedLineNumber);
    }

    public bool Contains(TextLine item) => IndexOfLineNumber(item.LineNumber) >= 0;
    public bool Contains(object? value) => value is TextLine tl && Contains(tl);
    public int IndexOf(TextLine item) => Math.Max(-1, IndexOfLineNumber(item.LineNumber));
    public int IndexOf(object? value) => value is TextLine tl ? IndexOf(tl) : -1;

    public IEnumerator<TextLine> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void CopyTo(TextLine[] array, int arrayIndex)
    {
        for (int i = 0; i < Count; i++)
        {
            array[arrayIndex + i] = this[i];
        }
    }

    public void CopyTo(Array array, int index)
    {
        for (int i = 0; i < Count; i++)
        {
            array.SetValue(this[i], index + i);
        }
    }

    public void Add(TextLine item) => throw new NotSupportedException();
    public int Add(object? value) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, TextLine item) => throw new NotSupportedException();
    public void Insert(int index, object? value) => throw new NotSupportedException();
    public bool Remove(TextLine item) => throw new NotSupportedException();
    public void Remove(object? value) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();
}
