namespace KOTU.DocumentModel;

/// <summary>네이티브 초기 대입 생략을 허용하는 좁은 본문 범위.</summary>
public static class InitialEditorText
{
    /// <summary>
    /// 인쇄 가능한 ASCII·완성형 한글·탭과 한 가지 줄바꿈(LF 또는 CRLF)만 허용한다.
    /// 혼합 줄바꿈과 단독 CR은 관리 버퍼의 LF 정규화 전에 구별해야 한다.
    /// </summary>
    public static bool CanDeferNativeText(string text)
    {
        var seenLf = false;
        var seenCrlf = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is >= ' ' and <= '~' or >= '가' and <= '힣' or '\t') continue;
            if (c == '\r')
            {
                if (seenLf || i + 1 == text.Length || text[i + 1] != '\n') return false;
                seenCrlf = true;
                i++;
            }
            else if (c == '\n' && !seenCrlf) seenLf = true;
            else return false;
        }
        return true;
    }
}
