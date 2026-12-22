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

    public VirtualizingTextLineList(ILineIndexedFileSource source)
    {
        _source = source;
    }

    public int Count => _source.LineCount;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;

    public TextLine this[int index]
    {
        get => _source.GetLine(index + 1);
        set => throw new NotSupportedException();
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw new NotSupportedException();
    }

    public bool Contains(TextLine item) => item.LineNumber >= 1 && item.LineNumber <= Count;
    public bool Contains(object? value) => value is TextLine tl && Contains(tl);
    public int IndexOf(TextLine item) => Contains(item) ? item.LineNumber - 1 : -1;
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
