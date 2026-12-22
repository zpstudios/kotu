namespace KOTU.DocumentModel;

/// <summary>사용자가 조작하기 전까지만 창 활성화마다 첫 시도와 보정 한 번을 허용한다.</summary>
public sealed class EditorStartupFocus
{
    public bool IsActive { get; private set; } = true;
    private bool _cancelled;
    private bool _started;
    private int _attempts;
    private bool _inFlight;
    private bool _confirmed;
    private long _ticket;

    public void SetActive(bool active)
    {
        if (_cancelled || IsActive == active) return;
        IsActive = active;
        _ticket++;
        _attempts = 0;
        _inFlight = _confirmed = false;
    }

    public long? TryBegin()
    {
        // 숨김/원격 창도 준비된 본문에 논리 포커스는 한 번 전달한다.
        // 비활성 중에는 이 첫 요청만 허용하고 실제 활성화 때 별도로 확인한다.
        if (_cancelled || (!IsActive && _started) || _inFlight || _confirmed || _attempts >= 2) return null;
        _started = true;
        _attempts++;
        _inFlight = true;
        return ++_ticket;
    }

    // 오래된 응답은 재활성화 후의 새 요청을 끝내거나 재시도시키지 못한다.
    public bool NeedsRetry(long ticket, bool confirmed)
    {
        if (_cancelled || !_inFlight || ticket != _ticket) return false;
        _inFlight = false;
        _confirmed = confirmed;
        return IsActive && !confirmed && _attempts < 2;
    }

    public void Cancel()
    {
        SetActive(false);
        _cancelled = true;
    }
}
