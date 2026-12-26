using System.Collections;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Presentation.Virtualization;

/// <summary>
/// Virtualizing IList adapter over grouped SQL SELECT, INSERT, and WHERE field/value lists
/// so WPF ListBox materializes only the visible viewport rows without allocating a flattened copy.
/// </summary>
public sealed class VirtualizingSqlFieldList : IList<SqlFieldListItem>, IList
{
    private readonly IReadOnlyList<SqlFieldValuePair> _selectPairs;
    private readonly IReadOnlyList<SqlFieldValuePair> _insertPairs;
    private readonly IReadOnlyList<SqlFieldValuePair> _wherePairs;

    private readonly int _selectSectionStart;
    private readonly int _selectSectionCount;
    private readonly int _insertSectionStart;
    private readonly int _insertSectionCount;
    private readonly int _whereSectionStart;
    private readonly int _whereSectionCount;
    private readonly int _totalCount;

    private readonly SqlFieldListItem? _selectHeader;
    private readonly SqlFieldListItem? _insertHeader;
    private readonly SqlFieldListItem? _whereHeader;

    public VirtualizingSqlFieldList(
        IReadOnlyList<SqlFieldValuePair> selectPairs,
        IReadOnlyList<SqlFieldValuePair> insertPairs,
        IReadOnlyList<SqlFieldValuePair> wherePairs)
    {
        _selectPairs = selectPairs ?? [];
        _insertPairs = insertPairs ?? [];
        _wherePairs = wherePairs ?? [];

        int offset = 0;

        if (_selectPairs.Count > 0)
        {
            _selectSectionStart = offset;
            _selectSectionCount = _selectPairs.Count + 1;
            _selectHeader = new SqlFieldListItem(true, $"SELECT ({_selectPairs.Count})");
            offset += _selectSectionCount;
        }
        else
        {
            _selectSectionStart = -1;
            _selectSectionCount = 0;
        }

        if (_insertPairs.Count > 0)
        {
            _insertSectionStart = offset;
            _insertSectionCount = _insertPairs.Count + 1;
            _insertHeader = new SqlFieldListItem(true, $"INSERT ({_insertPairs.Count})");
            offset += _insertSectionCount;
        }
        else
        {
            _insertSectionStart = -1;
            _insertSectionCount = 0;
        }

        if (_wherePairs.Count > 0)
        {
            _whereSectionStart = offset;
            _whereSectionCount = _wherePairs.Count + 1;
            _whereHeader = new SqlFieldListItem(true, $"WHERE ({_wherePairs.Count})");
            offset += _whereSectionCount;
        }
        else
        {
            _whereSectionStart = -1;
            _whereSectionCount = 0;
        }

        _totalCount = offset;
    }

    public int Count => _totalCount;
    public int PairCount => _selectPairs.Count + _insertPairs.Count + _wherePairs.Count;
    public bool IsReadOnly => true;
    public bool IsFixedSize => true;
    public bool IsSynchronized => false;
    public object SyncRoot => this;

    public SqlFieldListItem this[int index]
    {
        get
        {
            if (index < 0 || index >= _totalCount)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            if (_selectSectionCount > 0 && index < _selectSectionStart + _selectSectionCount)
            {
                int local = index - _selectSectionStart;
                return local == 0
                    ? _selectHeader!
                    : new SqlFieldListItem(false, Pair: _selectPairs[local - 1]);
            }

            if (_insertSectionCount > 0 && index < _insertSectionStart + _insertSectionCount)
            {
                int local = index - _insertSectionStart;
                return local == 0
                    ? _insertHeader!
                    : new SqlFieldListItem(false, Pair: _insertPairs[local - 1]);
            }

            int whereLocal = index - _whereSectionStart;
            return whereLocal == 0
                ? _whereHeader!
                : new SqlFieldListItem(false, Pair: _wherePairs[whereLocal - 1]);
        }
        set => throw new NotSupportedException();
    }

    object? IList.this[int index]
    {
        get => this[index];
        set => throw new NotSupportedException();
    }

    public bool Contains(SqlFieldListItem item) => IndexOf(item) >= 0;
    public bool Contains(object? value) => value is SqlFieldListItem item && Contains(item);

    public int IndexOf(SqlFieldListItem item)
    {
        if (item is null) return -1;

        for (int i = 0; i < _totalCount; i++)
        {
            if (Equals(this[i], item))
            {
                return i;
            }
        }

        return -1;
    }

    public int IndexOf(object? value) => value is SqlFieldListItem item ? IndexOf(item) : -1;

    public IEnumerator<SqlFieldListItem> GetEnumerator()
    {
        for (int i = 0; i < _totalCount; i++)
        {
            yield return this[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void CopyTo(SqlFieldListItem[] array, int arrayIndex)
    {
        for (int i = 0; i < _totalCount; i++)
        {
            array[arrayIndex + i] = this[i];
        }
    }

    public void CopyTo(Array array, int index)
    {
        for (int i = 0; i < _totalCount; i++)
        {
            array.SetValue(this[i], index + i);
        }
    }

    public void Add(SqlFieldListItem item) => throw new NotSupportedException();
    public int Add(object? value) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, SqlFieldListItem item) => throw new NotSupportedException();
    public void Insert(int index, object? value) => throw new NotSupportedException();
    public bool Remove(SqlFieldListItem item) => throw new NotSupportedException();
    public void Remove(object? value) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();
}
