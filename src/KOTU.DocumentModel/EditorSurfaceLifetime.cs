namespace KOTU.DocumentModel;

/// <summary>시각 트리의 부착 여부와 세션의 영구 종료를 분리한다.</summary>
public sealed class EditorSurfaceLifetime
{
    private ulong? _initialNavigation;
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
    public void BeginNavigation(ulong id) => _initialNavigation = id;
    public bool NavigationFailed(ulong id, bool success)
    {
        if (IsReleased || IsFailed || id != _initialNavigation) return false;
        _initialNavigation = null;
        return !success;
    }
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
