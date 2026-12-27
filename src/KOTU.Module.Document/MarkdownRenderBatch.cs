namespace KOTU.Module.Document;

/// <summary>기존 블록 상한과 표 셀 상한을 함께 적용하되, 큰 한 행도 반드시 진행한다.</summary>
internal static class MarkdownRenderBatch
{
    private const int MaxTableCells = 180;

    // 화면만 작은 조각으로 투영한다. 인쇄 모델과 한 행의 셀은 분리하지 않는다.
    internal sealed record Part(MdBlock Block, bool First = true, bool Last = true);
    internal static IReadOnlyList<Part>? Windowed(IReadOnlyList<MdBlock> blocks)
    {
        const int linesPerPart = 24;
        var remaining = MaxTableCells;
        var large = false;
        foreach (var block in blocks)
        {
            remaining -= block.Table?.Cells.Count ?? 1;
            if (block.Kind is MdBlockKind.Paragraph or MdBlockKind.Quote)
            {
                var breaks = block.Spans.Count(span => span.LineBreak);
                remaining -= breaks;
                if (breaks >= linesPerPart) large = true;
            }
            if (large || remaining < 0) { large = true; break; }
        }
        if (!large) return null;
        var parts = new List<Part>(blocks.Count);
        foreach (var block in blocks)
        {
            if (block.Kind is not (MdBlockKind.Paragraph or MdBlockKind.Quote) ||
                block.Spans.Count < linesPerPart || block.Spans.Count(s => s.LineBreak) < linesPerPart)
            {
                parts.Add(new(block));
                continue;
            }
            var spans = block.Spans.ToArray();
            var start = 0;
            var lines = 0;
            for (var i = 0; i < spans.Length; i++)
            {
                if (!spans[i].LineBreak || ++lines < linesPerPart) continue;
                parts.Add(new(block with { Spans = new ArraySegment<MdSpan>(spans, start, i - start) },
                    start == 0, false));
                start = i + 1;
                lines = 0;
            }
            parts.Add(new(block with { Spans = new ArraySegment<MdSpan>(spans, start, spans.Length - start) },
                false, true));
        }
        return parts;
    }

    internal static double BottomPadding(double scale) => 68 / Math.Min(1, scale);

    internal static bool AtEnd(double offset, double scrollable) =>
        scrollable > 0 && offset > 0 && scrollable - offset < 1;

    internal static double ZoomTop(double offset, double extent, double viewport, double scaleRatio)
    {
        if (offset <= 0 || extent <= viewport) return 0;
        if (AtEnd(offset, extent - viewport)) return Math.Max(0, extent * scaleRatio - viewport);
        return Math.Max(0, (offset + viewport / 2) * scaleRatio - viewport / 2);
    }

    /// <summary>동기 인쇄 측정 예산: 일반 블록은 1, 표는 셀마다 1을 소비한다.</summary>
    public static bool FitsPrintBudget(IReadOnlyList<MdBlock> blocks, int budget)
    {
        if (budget < 0) return false;
        var remaining = budget;
        foreach (var block in blocks)
        {
            var cost = Math.Max(1, block.Table?.Cells.Count ?? 1);
            // 합산 전에 남은 예산과 비교해 오버플로와 불필요한 나머지 순회를 피한다.
            if (cost > remaining) return false;
            remaining -= cost;
        }
        return true;
    }

    public static int Count(IReadOnlyList<MdBlock> blocks, int start, int maxBlocks)
    {
        var count = 0;
        var cells = 0;
        while (start + count < blocks.Count && count < maxBlocks)
        {
            var nextCells = blocks[start + count].Table?.Cells.Count ?? 0;
            if (count > 0 && cells + nextCells > MaxTableCells) break;
            cells += nextCells;
            count++;
        }
        return count;
    }
}
