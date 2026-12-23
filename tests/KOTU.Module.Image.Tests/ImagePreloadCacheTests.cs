using KOTU.Core.Threading;
using KOTU.Module.Image;
using Xunit;

namespace KOTU.Module.Image.Tests;

public sealed class ImagePreloadCacheTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Eviction_cancels_queued_read_without_poisoning_replacement(bool clear)
    {
        using var worker = new ModuleWorker("image preload test");
        using var release = new ManualResetEventSlim();
        var barrier = worker.Run(_ => { release.Wait(TimeSpan.FromSeconds(10)); });
        var cache = new ImagePreloadCache<string>();
        var path = typeof(ImagePreloadCacheTests).Assembly.Location;
        var reads = 0;
        string Read(string _) { reads++; return "ready"; }
        Task<string?> stale;
        Task<string?> current;
        try
        {
            stale = cache.Queue(worker, path, Read);
            Assert.Same(stale, cache.Queue(worker, path.ToUpperInvariant(), Read));
            if (clear) cache.Clear();
            else cache.Remove(path);
            Assert.Null(cache.Find(path));
            current = cache.Queue(worker, path, Read);
        }
        finally { release.Set(); }
        await barrier;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stale);
        Assert.Equal("ready", await current);
        Assert.Same(current, cache.Find(path));
        Assert.Equal(1, reads);
        cache.Clear();
    }

    [Fact]
    public async Task Unknown_attributes_never_trigger_an_automatic_content_read()
    {
        using var worker = new ModuleWorker("image preload test");
        var cache = new ImagePreloadCache<string>();
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing.jpg");
        Assert.Null(await cache.Queue(worker, path, _ => "unexpected read"));
        cache.Clear();
    }
}
