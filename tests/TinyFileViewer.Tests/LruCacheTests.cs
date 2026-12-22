using TinyFileViewer.Infrastructure.Caching;

namespace TinyFileViewer.Tests;

public class LruCacheTests
{
    [Fact]
    public void SetAndTryGet_EvictsLeastRecentlyUsedItem()
    {
        var cache = new LruCache<int, string>(capacity: 2);
        cache.Set(1, "one");
        cache.Set(2, "two");

        // Access key 1 so key 2 becomes LRU
        Assert.True(cache.TryGet(1, out var v1));
        Assert.Equal("one", v1);

        // Insert key 3 -> evicts key 2
        cache.Set(3, "three");

        Assert.False(cache.TryGet(2, out _));
        Assert.True(cache.TryGet(1, out _));
        Assert.True(cache.TryGet(3, out var v3));
        Assert.Equal("three", v3);
    }

    [Fact]
    public void GetStats_TracksHitsMissesAndCapacity()
    {
        var cache = new LruCache<string, int>(capacity: 3);
        cache.Set("a", 10);

        Assert.True(cache.TryGet("a", out _));
        Assert.False(cache.TryGet("missing", out _));

        var stats = cache.GetStats();
        Assert.Equal(1, stats.Hits);
        Assert.Equal(1, stats.Misses);
        Assert.Equal(1, stats.CachedPages);
        Assert.Equal(3, stats.Capacity);
        Assert.Equal(0.5, stats.HitRate, precision: 3);
    }
}
