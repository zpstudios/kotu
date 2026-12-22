namespace KOTU.DocumentModel;

/// <summary>한 창의 빈 브라우저 수명만 관리한다. 문서·WebView 인스턴스는 보관하지 않는다.</summary>
public sealed class EditorBrowserLifetime
{
    private int _users;
    private long _generation;
    private bool _preparing;
    public bool Closed { get; private set; }

    public bool Enter()
    {
        if (Closed) return false;
        _users++;
        _generation++;
        return true;
    }

    public bool TryPrepare()
    {
        if (Closed || _users == 0 || _preparing) return false;
        _preparing = true;
        return true;
    }

    // 마지막 성공 문서만 유예를 시작한다. 예전 타이머는 재진입 후 효력이 없다.
    public long? Leave(bool successful)
    {
        if (Closed || _users == 0) return null;
        _users--;
        if (_users != 0) return null;
        if (successful && _preparing) return _generation;
        Close();
        return null;
    }

    public bool TryExpire(long generation)
    {
        if (Closed || _users != 0 || generation != _generation) return false;
        Close();
        return true;
    }

    public void Close() => Closed = true;
}
