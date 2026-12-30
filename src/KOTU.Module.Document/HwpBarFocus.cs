namespace KOTU.Module.Document;

internal static class HwpBarFocus
{
    // WinUI가 키보드 초점을 준 PageHost는 자체 입력이 없다. 실제로 Tab을 받은 셸 버튼은 그대로 둔다.
    internal static bool IsNeutral(object? focused, object pageHost, bool keyboard, bool shellOrOwner) =>
        focused is null || ReferenceEquals(focused, pageHost) || (!keyboard && shellOrOwner);

    // 텍스트나 아이콘도 입력 컨트롤의 자식일 수 있다. 실제 바에 닿기 전에 끊긴 경로는 제외한다.
    internal static bool IsBackground<T>(T? node, T bar, Func<T, T?> parent, Predicate<T> interactive) where T : class
    {
        for (var depth = 0; node is not null && depth < 64; depth++, node = parent(node))
        {
            if (ReferenceEquals(node, bar)) return true;
            if (interactive(node)) return false;
        }
        return false;
    }
}
