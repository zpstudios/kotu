namespace KOTU.DocumentModel;

/// <summary>시각 트리의 부착 여부와 세션의 영구 종료를 분리한다.</summary>
public sealed class EditorSurfaceLifetime
{
    private ulong? _initialNavigation;
    private ulong? _readyProbe;
    public bool IsAttached { get; private set; }
    public bool IsFailed { get; private set; }
    public bool IsReleased { get; private set; }
    public long AttachmentGeneration { get; private set; }
    public void Attach()
    {
        if (IsReleased || IsAttached) return;
        AttachmentGeneration++;
        IsAttached = true;
    }
    public void Detach() => IsAttached = false;
    // WebView가 취소한 다른 주소의 완료 알림은 로컬 편집기 초기화와 무관하다.
    public void BeginNavigation(ulong id)
    {
        _initialNavigation = id;
        _readyProbe = null;
    }
    private bool FinishNavigation(ulong id)
    {
        if (IsReleased || IsFailed || id != _initialNavigation) return false;
        _initialNavigation = null;
        return true;
    }
    public bool NavigationFailed(ulong id, bool success) => FinishNavigation(id) && !success;

    public bool BeginReadyProbe(ulong id, bool ready)
    {
        if (!FinishNavigation(id) || ready) return false;
        _readyProbe = id;
        return true;
    }

    // 같은 페이지에서 동기로 보낸 ready가 완료 표식보다 먼저 도착해야 한다.
    public bool MissingReady(ulong id, bool ready)
    {
        if (IsReleased || IsFailed || id != _readyProbe) return false;
        _readyProbe = null;
        return !ready;
    }

    public bool ModelRequested { get; private set; }
    public void RequestModel() => ModelRequested = true;
    // editor.js는 loaded를 보낸 뒤에만 state를 발송한다.
    public bool MissingLoaded(bool loaded) => !IsReleased && !IsFailed && ModelRequested && !loaded;
    public bool Fail()
    {
        if (IsReleased || IsFailed) return false;
        IsFailed = true;
        return true;
    }
    public bool Release()
    {
        if (IsReleased) return false;
        IsReleased = true;
        IsAttached = false;
        return true;
    }
}
