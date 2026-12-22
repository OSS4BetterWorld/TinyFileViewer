using System.Collections;
using TinyFileViewer.Infrastructure.Files;

namespace TinyFileViewer.Presentation.Virtualization;

/// <summary>
/// Lightweight row proxy for virtualized DataGrid binding via indexer [colIndex].
/// </summary>
public sealed class CsvRowProxy
{
    private readonly VirtualizedCsvSource _source;

    public int RowIndex { get; }
    public int RowNumber => RowIndex + 1;

    public CsvRowProxy(VirtualizedCsvSource source, int rowIndex)
    {
        _source = source;
        RowIndex = rowIndex;
    }

    public string this[int columnIndex]
    {
        get
        {
            var row = _source.GetRow(RowIndex);
            return columnIndex >= 0 && columnIndex < row.Count ? row[columnIndex] : string.Empty;
        }
    }
}

/// <summary>
/// Virtualizing IList adapter over VirtualizedCsvSource for WPF DataGrid.
/// </summary>
public sealed class VirtualizingCsvRowList : IList<CsvRowProxy>, IList
{
    private readonly VirtualizedCsvSource _source;

    public VirtualizingCsvRowList(VirtualizedCsvSource source)
    {
        _source = source;
    }

    public int Count => _source.DataRowCount;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;

    public CsvRowProxy this[int index]
    {
        get => new(_source, index);
        set => throw new NotSupportedException();
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw new NotSupportedException();
    }

    public bool Contains(CsvRowProxy item) => item.RowIndex >= 0 && item.RowIndex < Count;
    public bool Contains(object? value) => value is CsvRowProxy p && Contains(p);
    public int IndexOf(CsvRowProxy item) => Contains(item) ? item.RowIndex : -1;
    public int IndexOf(object? value) => value is CsvRowProxy p ? IndexOf(p) : -1;

    public IEnumerator<CsvRowProxy> GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void CopyTo(CsvRowProxy[] array, int arrayIndex)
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

    public void Add(CsvRowProxy item) => throw new NotSupportedException();
    public int Add(object? value) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, CsvRowProxy item) => throw new NotSupportedException();
    public void Insert(int index, object? value) => throw new NotSupportedException();
    public bool Remove(CsvRowProxy item) => throw new NotSupportedException();
    public void Remove(object? value) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();
}
