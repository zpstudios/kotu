namespace KOTU.Core.Content;

/// <summary>창과 작업 영역은 모두 가상 데스크톱의 물리 픽셀 좌표다.</summary>
public readonly record struct WindowPlacement(int X, int Y, int Width, int Height)
{
    public bool TitleReachable(WindowPlacement area)
    {
        const int minimum = 48;
        var overlap = Math.Min((long)X + Width, (long)area.X + area.Width) - Math.Max(X, area.X);
        return overlap >= minimum && Y >= area.Y && (long)Y + minimum <= (long)area.Y + area.Height;
    }

    public WindowPlacement Restore(WindowPlacement nearest, IEnumerable<WindowPlacement> workAreas)
    {
        // 창 본문이 주로 놓인 화면과 제목 표시줄을 잡을 수 있는 화면은 다를 수 있다.
        if (TitleReachable(nearest) || workAreas.Any(TitleReachable)) return this;
        return this with
        {
            X = Math.Clamp(X, nearest.X, nearest.X + Math.Max(0, nearest.Width - Width)),
            Y = Math.Clamp(Y, nearest.Y, nearest.Y + Math.Max(0, nearest.Height - Height))
        };
    }
}
