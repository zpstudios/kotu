namespace KOTU.Core.Threading;

/// <summary>한 재생 뷰의 UI가 소유한다. 파일 조회는 재생·전환 작업을 기다리게 하지 않는다.</summary>
public sealed class MediaWorkers(string name) : IDisposable
{
    private ModuleWorker? _playback, _queries;
    private readonly SemaphoreSlim _queryGate = new(1, 1);
    private bool _disposed;

    public ModuleWorker Playback => _playback ??= !_disposed
        ? new ModuleWorker(name + " worker")
        : throw new ObjectDisposedException(nameof(MediaWorkers));

    public LatestRequest Playlist { get; } = new();
    public LatestRequest Info { get; } = new();

    public void CancelQueries()
    {
        Playlist.Cancel();
        Info.Cancel();
    }

    public async Task<T> QueryAsync<T>(Func<WorkContext, T> query, CancellationToken request)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        request.ThrowIfCancellationRequested();
        var worker = _queries ??= new ModuleWorker(name + " file queries", ThreadPriority.BelowNormal);
        // 큐를 쌓지 않는다. 실행 중 한 건 외에는 종류별 최신 요청만 게이트에서 기다린다.
        using var lease = await CancellableBatch.EnterAsync(_queryGate, request).ConfigureAwait(false);
        var result = await worker.Run(query, request).ConfigureAwait(false);
        request.ThrowIfCancellationRequested();
        return result;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Playlist.Dispose();
        Info.Dispose();
        _queries?.Dispose();
        _playback?.Dispose();
        // 실행 중인 동기 호출은 UI 해제 뒤에도 게이트를 반환할 수 있다.
    }
}
