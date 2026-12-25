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
    private readonly int[]? _filteredRowIndices;

    public VirtualizingCsvRowList(VirtualizedCsvSource source, int[]? filteredRowIndices = null)
    {
        _source = source;
        _filteredRowIndices = filteredRowIndices;
    }

    public int Count => _filteredRowIndices?.Length ?? _source.DataRowCount;

    public IReadOnlyList<int> GetAllRowIndices()
    {
        if (_filteredRowIndices is not null)
        {
            return _filteredRowIndices;
        }

        int total = _source.DataRowCount;
        var indices = new int[total];
        for (int i = 0; i < total; i++)
        {
            indices[i] = i;
        }
        return indices;
    }
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;

    public CsvRowProxy this[int index]
    {
        get
        {
            int rowIndex = _filteredRowIndices is not null
                ? _filteredRowIndices[index]
                : index;
            return new(_source, rowIndex);
        }
        set => throw new NotSupportedException();
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw new NotSupportedException();
    }

    public int IndexOfRowIndex(int zeroBasedRowIndex)
    {
        if (_filteredRowIndices is null)
        {
            return zeroBasedRowIndex >= 0 && zeroBasedRowIndex < _source.DataRowCount
                ? zeroBasedRowIndex
                : -1;
        }

        return Array.BinarySearch(_filteredRowIndices, zeroBasedRowIndex);
    }

    public bool Contains(CsvRowProxy item) => IndexOfRowIndex(item.RowIndex) >= 0;
    public bool Contains(object? value) => value is CsvRowProxy p && Contains(p);
    public int IndexOf(CsvRowProxy item) => Math.Max(-1, IndexOfRowIndex(item.RowIndex));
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
