using KOTU.Module.Document;
using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class MarkdownViewportTests
{
    [Fact]
    public void LargeViewKeepsHeadingsTablesAndFinalBlockInReadingOrder()
    {
        var text = string.Join("\n\n", Enumerable.Range(1, 760).Select(i =>
            $"# 제목 {i}" + (i % 4 == 0 ? "\n\n이름|값\n---|---\n한글|**표**" : ""))) + "\n\n# 끝";
        var blocks = MarkdownParser.Parse(text);
        var parts = MarkdownRenderBatch.Windowed(blocks)!;
        Assert.Equal(blocks.Count, parts.Count);
        Assert.Equal(761, parts.Count(p => p.Block.Kind == MdBlockKind.Heading));
        Assert.Equal(380, parts.Count(p => p.Block.Kind == MdBlockKind.TableRow));
        Assert.Equal("끝", Assert.Single(parts[^1].Block.Spans).Text);
        for (var i = 0; i < parts.Count; i++) Assert.Same(blocks[i], parts[i].Block);
    }

    [Theory]
    [InlineData("")]
    [InlineData("> ")]
    public void LongSingleBlockIsSplitOnlyAtLineBreaksAndPrintKeepsOriginal(string prefix)
    {
        var text = string.Join('\n', Enumerable.Range(1, 601).Select(i => $"{prefix}한글 **{i}**"));
        var blocks = MarkdownParser.Parse(text);
        var original = Assert.Single(blocks);
        var parts = MarkdownRenderBatch.Windowed(blocks)!;
        Assert.Equal(26, parts.Count);
        Assert.Same(parts[0], Assert.Single(parts, p => p.First));
        Assert.Same(parts[^1], Assert.Single(parts, p => p.Last));
        Assert.All(parts, part =>
        {
            Assert.Equal(original.Kind, part.Block.Kind);
            Assert.InRange(part.Block.Spans.Count(s => s.LineBreak), 0, 23);
        });
        var rebuilt = parts.SelectMany(p => p.First ? p.Block.Spans :
            p.Block.Spans.Prepend(new MdSpan("", LineBreak: true)));
        Assert.Equal(original.Spans, rebuilt);
        Assert.True(MarkdownRenderBatch.FitsPrintBudget(blocks, 1));
    }

    [Fact]
    public void SmallViewRemainsEagerAndTableCellsCountAgainstWindowThreshold()
    {
        Assert.Null(MarkdownRenderBatch.Windowed(MarkdownParser.Parse("# 한글\n\n본문")));
        var row = string.Join('|', Enumerable.Repeat("cell", 100));
        var separator = string.Join('|', Enumerable.Repeat("---", 100));
        var blocks = MarkdownParser.ParsePreview($"{row}\n{separator}\n{row}", default)!;
        var parts = MarkdownRenderBatch.Windowed(blocks)!;
        Assert.Equal(2, parts.Count);
        Assert.All(parts, p => Assert.Equal(100, p.Block.Table!.Cells.Count));
    }

    [Theory]
    [InlineData(0.2, 340)]
    [InlineData(0.5, 136)]
    [InlineData(1, 68)]
    [InlineData(2, 68)]
    public void FinalRowRetainsPhysicalClearanceForBottomControls(double zoom, double padding)
    {
        var actual = MarkdownRenderBatch.BottomPadding(zoom);
        Assert.Equal(padding, actual, 6);
        Assert.True(actual * zoom >= 68);
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(0, 0.2, false)]
    [InlineData(85147, 85244, false)]
    [InlineData(85176, 85244, false)]
    [InlineData(85243.75, 85244, true)]
    [InlineData(85244, 85244, true)]
    public void ZoomOnlyFollowsActualEndAndAllowsRounding(double offset, double maximum, bool expected) =>
        Assert.Equal(expected, MarkdownRenderBatch.AtEnd(offset, maximum));

    [Theory]
    [InlineData(0, 2, 0)]
    [InlineData(1000, 2, 2300)]
    [InlineData(1000, 0.5, 350)]
    [InlineData(9400, 2, 19400)]
    [InlineData(9400, 0.5, 4400)]
    public void ZoomPreservesStartMiddleOrEnd(double offset, double ratio, double expected) =>
        Assert.Equal(expected, MarkdownRenderBatch.ZoomTop(offset, 10000, 600, ratio));
}
