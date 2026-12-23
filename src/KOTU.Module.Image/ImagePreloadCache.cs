using KOTU.Core.Routing;
using KOTU.Core.Threading;

namespace KOTU.Module.Image;

/// <summary>UI가 소유한 이웃 선읽기. 캐시에서 빼는 순간 아직 대기 중인 읽기도 취소한다.</summary>
internal sealed class ImagePreloadCache<T> where T : class
{
    private readonly Dictionary<string, (Task<T?> Task, CancellableBatch Request)> _entries =
        new(StringComparer.OrdinalIgnoreCase);

    public int Count => _entries.Count;
    public IEnumerable<string> Keys => _entries.Keys;
    public Task<T?>? Find(string path) => _entries.TryGetValue(path, out var entry) ? entry.Task : null;

    public Task<T?> Queue(ModuleWorker worker, string path, Func<string, T> read)
    {
        if (Find(path) is { } existing) return existing;
        var request = new CancellableBatch();
        var task = worker.Run(ctx => CloudFileAccess.ReadLocal(path, false, ctx.Cancellation,
            () => read(path)), request.Token);
        _entries.Add(path, (task, request));
        return task;
    }

    public void Remove(string path)
    {
        if (_entries.Remove(path, out var entry)) entry.Request.Dispose();
    }

    public void Clear()
    {
        foreach (var entry in _entries.Values) entry.Request.Dispose();
        _entries.Clear();
    }
}
