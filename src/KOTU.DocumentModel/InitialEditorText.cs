namespace KOTU.DocumentModel;

/// <summary>네이티브 초기 대입 생략을 허용하는 좁은 본문 범위.</summary>
public static class InitialEditorText
{
    // 두 준비 단계 중 실패가 확인되면 나머지 대기를 중단한다. 이후 완료되는 실패도 관찰한다.
    public static async Task<string> WaitForStartupAsync(Task<string?> files, Task browser, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var both = Task.WhenAll(files, browser);
        try
        {
            var first = await Task.WhenAny(files, browser).WaitAsync(timeout.Token).ConfigureAwait(false);
            await first.ConfigureAwait(false);
            if (ReferenceEquals(first, files) && await files.ConfigureAwait(false) is null)
                throw new FileNotFoundException("The local editor files are incomplete.");
            await both.WaitAsync(timeout.Token).ConfigureAwait(false);
            return await files.ConfigureAwait(false) ?? throw new FileNotFoundException("The local editor files are incomplete.");
        }
        catch
        {
            _ = both.ContinueWith(static task => { _ = task.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            throw;
        }
    }

    // 짧은 첫 화면만 보여 준다. UTF-16 문자 쌍과 CRLF를 자르지 않는다.
    public static string StartupExcerpt(string text)
    {
        const int limit = 2048;
        if (text.Length <= limit) return text;
        var end = char.IsHighSurrogate(text[limit - 1]) || text[limit - 1] == '\r' ? limit - 1 : limit;
        return text[..end] + "…";
    }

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
