namespace KOTU.Module.Document;

/// <summary>시각적 줄의 경계를 찾는다. 힌트도 현재 패스의 실제 좌표로 검증한다.</summary>
internal static class EditorDecorLineSearch
{
    internal static int FindNext(int index, double referenceTop, int length, double epsilon,
        int hint, Func<int, double> topOf)
    {
        if (index >= length - 1) return -1;
        var threshold = referenceTop + epsilon;
        // 끝 캐럿은 조회하지 않는다. 길이 차부터 비교해 후보 덧셈의 넘침도 막는다.
        if (hint > 0 && hint < length - index)
        {
            var candidate = index + hint;
            // Y가 단조라는 기존 탐색 계약에서 두 이웃이 경계를 증명할 때만 채택한다.
            if (topOf(candidate) > threshold && topOf(candidate - 1) <= threshold)
                return candidate;
        }

        // 힌트 실패 시 기존 지수·이진 탐색을 그대로 쓴다. 조회한 좌표는 호출자의 캐시에 남는다.
        var low = index;
        var high = -1;
        var step = 32;
        while (high < 0)
        {
            var probe = Math.Min(length - 1, low + step);
            if (topOf(probe) > threshold)
            {
                high = probe;
                break;
            }
            if (probe == length - 1) return -1;
            low = probe;
            step *= 2;
        }
        while (low + 1 < high)
        {
            var mid = low + (high - low) / 2;
            if (topOf(mid) > threshold) high = mid;
            else low = mid;
        }
        return high;
    }
}

/// <summary>렌더 패스의 지역 값. 직전 두 줄의 양수 문자 길이가 같을 때만 힌트를 낸다.</summary>
internal struct EditorDecorLineHint
{
    private int _previousSpan;
    private int _lastSpan;

    internal readonly int Span => _lastSpan > 0 && _lastSpan == _previousSpan ? _lastSpan : 0;

    internal void Observe(int span)
    {
        if (span <= 0)
        {
            this = default;
            return;
        }
        _previousSpan = _lastSpan;
        _lastSpan = span;
    }
}

/// <summary>본문 글자만 보완하는 패스. 논리 줄 색인 없이 화면의 시각 줄과 탭 사이 구간만 찾는다.</summary>
internal static class EditorViewportInk
{
    // 기본 편집기의 글자 누락은 줄 수보다 문서 세로 위치에 민감했다.
    // 관측된 약 23만 DIP보다 앞서 전환한다. 정확한 플랫폼 한계로 간주하지 않는다.
    internal static bool Needed(double offset, double height, double rasterScale) =>
        (offset + height) * Math.Max(1, rasterScale) >= 128 * 1024;

    // 첫 후보는 캐럿 높이로 찾았으므로 같은 시각 줄의 중간 문자일 수도 있다.
    private static int RowStart(int index, double epsilon, Func<int, double> topOf)
    {
        if (index == 0) return 0;
        var threshold = topOf(index) - epsilon;
        if (topOf(index - 1) < threshold) return index;
        int lo = 0, hi = index - 1;
        while (lo < hi)
        {
            var mid = lo + (hi - lo) / 2;
            if (topOf(mid) < threshold) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    // 반환값이 true일 때만 기존 글자를 가린다. 호출자는 부분 결과를 폐기할 수 있어야 한다.
    internal static bool TryDraw(string text, int first, double top, double bottom, double epsilon,
        int maxRows, Func<int, double> topOf, Func<int, int, bool> draw)
    {
        if ((uint)first >= (uint)text.Length || bottom <= top) return false;
        int start = RowStart(first, epsilon, topOf);
        var hint = new EditorDecorLineHint();
        int runs = 0;
        for (int row = 0; row < maxRows; row++)
        {
            var y = topOf(start);
            if (!double.IsFinite(y)) return false;
            if (y >= bottom) return true;
            int next = EditorDecorLineSearch.FindNext(start, y, text.Length, epsilon, hint.Span, topOf);
            int end = next < 0 ? text.Length : next;
            if (next < 0 || topOf(next) > top)
            {
                // 한 시각 줄이 비정상적으로 큰 경우에도 전문 복제나 무제한 컨트롤 생성을 피한다.
                if (end - start > 32 * 1024) return false;
                for (int offset = start; offset < end;)
                {
                    var span = text.AsSpan(offset, end - offset);
                    var separator = span.IndexOfAny('\r', '\n', '\t');
                    int count = separator < 0 ? span.Length : separator;
                    if (count > 0 && (++runs > 4096 || !draw(offset, count))) return false;
                    offset += count + 1;
                }
            }
            if (next < 0) return true;
            hint.Observe(next - start);
            start = next;
        }
        return topOf(start) >= bottom;
    }
}
