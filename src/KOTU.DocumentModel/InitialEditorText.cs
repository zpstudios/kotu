namespace KOTU.DocumentModel;

/// <summary>네이티브 초기 대입 생략을 허용하는 좁은 본문 범위.</summary>
public static class InitialEditorText
{
    /// <summary>
    /// Printable ASCII와 LF만 허용한다. CR, TAB, NUL, 다른 제어 문자와 모든 비ASCII는
    /// 기존 TextBox의 실제 보유 문자열로 기준을 세운다. 일반 Unicode 정규화 판정이 아니다.
    /// </summary>
    public static bool IsPrintableAsciiWithLf(string text)
    {
        foreach (var character in text)
            if (character != '\n' && (character < ' ' || character > '~')) return false;
        return true;
    }
}
