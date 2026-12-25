namespace KOTU.DocumentModel;

/// <summary>한 번의 편집기 초기화에만 적용한다. 만료·취소가 편집 세션 자체를 취소하지 않는다.</summary>
public sealed class EditorStartupDeadline : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(4);
    private readonly TimeProvider _clock;
    private readonly long _start;
    private readonly CancellationTokenSource _timer;
    private readonly CancellationTokenSource _linked;
    public CancellationToken Token { get; }

    public EditorStartupDeadline(CancellationToken lifetime, CancellationToken caller = default, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _start = _clock.GetTimestamp();
        _timer = new CancellationTokenSource(Limit, _clock);
        _linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime, caller, _timer.Token);
        Token = _linked.Token;
    }

    // 이미 끝난 Task는 WaitAsync가 취소보다 먼저 반환한다. UI 재개나 동기 COM 호출이
    // 늦어졌을 때도 탐색·본문 전송·활성화 직전에는 실제 경과 시간을 다시 확인한다.
    public bool Expired => Token.IsCancellationRequested || _clock.GetElapsedTime(_start) >= Limit;

    public void Check()
    {
        Token.ThrowIfCancellationRequested();
        if (_clock.GetElapsedTime(_start) >= Limit) throw new TimeoutException("Editor startup timed out.");
    }

    public static void ObserveFailure(Task task) =>
        _ = task.ContinueWith(static completed => { _ = completed.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    // 생성은 취소할 수 없다. 분리한 컨트롤만 잡고, 생성 결과와 무관하게 원래 UI 문맥에서 닫는다.
    public static async Task CloseAfterCreationAsync(Task? creation, Action close)
    {
        if (creation is not null)
        {
            try { await creation; }
            catch (Exception) { /* 시간 초과 뒤 도착한 생성 실패까지 관찰한다. */ }
        }
        try { close(); }
        catch (Exception) { /* 컨트롤이 이미 종료된 경우에도 창 닫기를 막지 않는다. */ }
    }

    public void Dispose()
    {
        _linked.Dispose();
        _timer.Dispose();
    }
}
