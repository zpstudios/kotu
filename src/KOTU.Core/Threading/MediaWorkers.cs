using KOTU.Core.Navigation;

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
    private Task _playlistReady = Task.CompletedTask;
    private CancellationToken _playlistRequest;

    // 같은 파일에서 다시 재생해도 진행 중인 조회를 공유한다. 파일 교체·셸 목록 주입은
    // 먼저 Playlist를 취소한다. 완료는 UI에서 목록을 반영한 시점까지 포함한다.
    public void StartPlaylist(Func<WorkContext, FolderPlaylist> scan, Action<FolderPlaylist> apply)
    {
        if (_disposed || (!_playlistReady.IsCompleted && !_playlistRequest.IsCancellationRequested)) return;
        _playlistRequest = Playlist.Begin();
        _playlistReady = LoadPlaylistAsync(scan, apply, _playlistRequest);
    }

    private async Task LoadPlaylistAsync(Func<WorkContext, FolderPlaylist> scan,
        Action<FolderPlaylist> apply, CancellationToken request)
    {
        FolderPlaylist list;
        try
        {
            try { list = await QueryAsync(scan, request); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // 일시적인 공유·권한 오류만 한 번 더 확인한다. 대기 중 조회 워커는 비워 둔다.
                await Task.Delay(250, request);
                list = await QueryAsync(scan, request);
            }
        }
        catch { return; } // 취소·최종 실패는 목록 없음으로 남긴다. EOF가 스캔을 재개하지 않는다.
        if (!request.IsCancellationRequested) apply(list);
    }

    // 첫 EOF가 스캔을 앞질러도 같은 결과를 쓴다. 느린 공유 폴더는 한정해서만 기다리고
    // 시간 초과 후에도 수동 탐색을 위해 스캔은 유지한다. 셸 순서가 들어오면 즉시 깨어난다.
    public async Task WaitForPlaylistAsync(CancellationToken request, TimeSpan? timeout = null)
    {
        if (_playlistReady.IsCompleted || _playlistRequest.IsCancellationRequested) return;
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(request, _playlistRequest);
        try { await _playlistReady.WaitAsync(timeout ?? TimeSpan.FromSeconds(3), wait.Token); }
        catch (TimeoutException) { }
        catch (OperationCanceledException) when (wait.IsCancellationRequested) { }
    }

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
