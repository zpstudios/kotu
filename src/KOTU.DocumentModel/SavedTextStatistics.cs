using System.Text;

namespace KOTU.DocumentModel;

/// <summary>저장된 텍스트의 공통 계산. 호출자는 파일 접근 허가와 워커 수명을 관리한다.</summary>
public static class SavedTextStatistics
{
    public sealed record Stats(string? Encoding, string? NewLine, int? Lines, int? Characters);
    // 정보 계산 정책의 상한. 목록은 초과 파일을 읽지 않고, 정보 패널은 앞부분의 인코딩만 유지한다.
    public const int CountBytes = 4 * 1024 * 1024;

    // 인코딩 판정 이름 — 표시 값이자 디코드 분기 키라 오타가 곧 결함이다(상수로 고정).
    // ReadTextSmart의 TextEncodingKind 다섯 갈래와 1:1이다.
    private const string Utf8BomName = "UTF-8 BOM";
    private const string Utf16LeName = "UTF-16 LE";
    private const string Utf16BeName = "UTF-16 BE";
    private const string Utf8Name = "UTF-8";
    private const string Cp949Name = "CP949";

    public static Stats? Read(Stream stream, bool skipOversized = false, CancellationToken cancellation = default,
        int? maxBytes = null)
    {
        cancellation.ThrowIfCancellationRequested();
        var length = stream.Length;
        if (length > CountBytes && skipOversized || maxBytes is { } limit && length > limit) return null;
        if (length == 0) return new(null, null, 1, 0);
        var truncated = length > CountBytes;
        var bytes = new byte[(int)Math.Min(length, CountBytes)];
        for (var offset = 0; offset < bytes.Length;)
        {
            cancellation.ThrowIfCancellationRequested();
            var count = stream.Read(bytes, offset, Math.Min(64 * 1024, bytes.Length - offset));
            if (count == 0) throw new EndOfStreamException();
            offset += count;
        }
        cancellation.ThrowIfCancellationRequested();
        var kind = DetectKind(bytes, truncated);
        var text = Decode(bytes, kind);
        if (text is null) return new(kind, null, null, null);
        var lf = text.IndexOf('\n');
        var newline = lf > 0 && text[lf - 1] == '\r' ? "CRLF" : lf >= 0 ? "LF" : null;
        return truncated ? new(kind, newline, null, null)
            : new(kind, newline, CountLines(text, cancellation), text.Length);
    }

    public static string DetectKind(byte[] bytes, bool truncated)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Utf8BomName;
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Utf16LeName;
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Utf16BeName;

        var length = truncated ? TrimIncompleteUtf8Tail(bytes) : bytes.Length;
        try
        {
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(bytes, 0, length);
            return Utf8Name;
        }
        catch (DecoderFallbackException)
        {
            return Cp949Name; // 레거시 한글 — ReadTextSmart와 같은 소거법 분류
        }
    }

    /// <summary>
    /// 판정 결과대로 디코드한다(줄 수·글자 수 계산용 — 표시 문자열이 아니다).
    /// CP949는 코드페이지 제공자를 직접 꺼내 쓴다(Cp949ZipReader·SubtitleCharset과 같은 관용구 —
    /// Encoding.RegisterProvider 여부에 기대지 않는다: 이 클래스는 셸에서도 불린다).
    /// 실패·제공자 부재는 null = 줄 수·글자 수만 빈칸.
    /// </summary>
    private static string? Decode(byte[] bytes, string kind)
    {
        try
        {
            return kind switch
            {
                Utf8BomName => Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3),
                Utf16LeName => Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2),
                Utf16BeName => Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2),
                Utf8Name => Encoding.UTF8.GetString(bytes),
                _ => CodePagesEncodingProvider.Instance.GetEncoding(949)?.GetString(bytes),
            };
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 논리 줄 수 — DocumentView.CountLines·EditorDecor.EnsureLineStarts와 같은 셈법
    /// (CRLF는 한 개행, 끝 개행 뒤의 빈 마지막 줄도 한 줄). 상한(CountBytes) 안에서만 부른다.
    /// </summary>
    public static int CountLines(string text, CancellationToken cancellation = default)
    {
        var lines = 1;
        for (var i = 0; i < text.Length; i++)
        {
            if ((i & 4095) == 0) cancellation.ThrowIfCancellationRequested();
            var c = text[i];
            if (c != '\r' && c != '\n') continue;
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            lines++;
        }
        return lines;
    }

    /// <summary>
    /// 버퍼 끝의 불완전한 UTF-8 시퀀스를 제외한 길이. 끝에서 최대 3바이트의 연속 바이트
    /// (상위 2비트 = 0x80)를 거슬러 리드 바이트를 찾고, 그 시퀀스의 기대 길이가 버퍼를 넘으면
    /// 리드 바이트 앞에서 자른다. 리드 바이트가 ASCII거나 형식 불량이면 자르지 않는다 —
    /// 엄격 디코드가 원래 규칙대로 판정한다.
    /// </summary>
    private static int TrimIncompleteUtf8Tail(byte[] bytes)
    {
        for (var i = bytes.Length - 1; i >= 0 && i >= bytes.Length - 4; i--)
        {
            if ((bytes[i] & 0xC0) == 0x80) continue; // 연속 바이트 — 더 거슬러 간다
            var expected = (bytes[i] & 0xE0) == 0xC0 ? 2
                : (bytes[i] & 0xF0) == 0xE0 ? 3
                : (bytes[i] & 0xF8) == 0xF0 ? 4
                : 1; // ASCII 또는 불량 리드 — 불완전으로 보지 않는다
            return bytes.Length - i < expected ? i : bytes.Length;
        }
        return bytes.Length; // 끝 4바이트가 전부 연속 바이트 — 불량이므로 그대로 검사
    }

}
