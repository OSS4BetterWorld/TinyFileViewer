using TinyFileViewer.Application.Interfaces;
using TinyFileViewer.Domain;

namespace TinyFileViewer.Infrastructure.Caching;

/// <summary>
/// Thread-safe O(1) Least-Recently-Used page cache.
/// </summary>
public sealed class LruCache<TKey, TValue> : IPageCache<TKey, TValue> where TKey : notnull
{
    private readonly int _capacity;
    private readonly Dictionary<TKey, LinkedListNode<CacheEntry>> _map;
    private readonly LinkedList<CacheEntry> _lruList = new();
    private readonly object _lock = new();

    private long _hits;
    private long _misses;

    public LruCache(int capacity = 64)
    {
        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "Cache capacity must be positive.");
        }

        _capacity = capacity;
        _map = new Dictionary<TKey, LinkedListNode<CacheEntry>>(capacity);
    }

    public bool TryGet(TKey key, out TValue? value)
    {
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _lruList.Remove(node);
                _lruList.AddFirst(node);
                _hits++;
                value = node.Value.Value;
                return true;
            }

            _misses++;
            value = default;
            return false;
        }
    }

    public void Set(TKey key, TValue value)
    {
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var existing))
            {
                existing.Value = new CacheEntry(key, value);
                _lruList.Remove(existing);
                _lruList.AddFirst(existing);
                return;
            }

            if (_map.Count >= _capacity && _lruList.Last is not null)
            {
                var victim = _lruList.Last;
                _lruList.RemoveLast();
                _map.Remove(victim.Value.Key);
            }

            var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, value));
            _lruList.AddFirst(node);
            _map[key] = node;
        }
    }

    public bool Remove(TKey key)
    {
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _lruList.Remove(node);
                _map.Remove(key);
                return true;
            }
            return false;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _map.Clear();
            _lruList.Clear();
            _hits = 0;
            _misses = 0;
        }
    }

    public CacheStats GetStats()
    {
        lock (_lock)
        {
            return new CacheStats(_hits, _misses, _map.Count, _capacity);
        }
    }

    private sealed record CacheEntry(TKey Key, TValue Value);
}
