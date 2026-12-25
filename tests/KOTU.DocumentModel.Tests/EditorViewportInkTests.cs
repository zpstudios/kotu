using KOTU.Module.Document;
using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class EditorViewportInkTests
{
    [Fact]
    public void SwitchUsesViewportGeometryBeforeObservedBlankRegion()
    {
        Assert.False(EditorViewportInk.Needed(0, 1440, 2));
        Assert.False(EditorViewportInk.Needed(10_000, 1080, 1));
        Assert.True(EditorViewportInk.Needed(220_000, 1080, 1));
        Assert.True(EditorViewportInk.Needed(110_000, 1080, 2));
        Assert.True(EditorViewportInk.Needed(530_000, 1080, 1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("\r")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void LastRowsKeepUnicodeAndUseTheRealStartAfterEachTab(string final)
    {
        const string body = "hidden\r\n한국어\t\t😀 end\r\n\r\n\t마지막";
        string text = body + final;
        var index = new TextLineIndex();
        index.Update(text);
        var runs = new List<(int Offset, string Text)>();
        Assert.True(EditorViewportInk.TryDraw(text, 10, 0, 80, 0.5, 600,
            i => (index.GetLineIndex(i) - 1) * 19,
            (i, n) => { runs.Add((i, text.Substring(i, n))); return true; }));
        Assert.Equal(new[] { (8, "한국어"), (13, "😀 end"), (body.Length - 3, "마지막") }, runs);
    }

    [Fact]
    public void WrappedFirstRowStartsAtItsVisualBoundaryAndBottomIsExclusive()
    {
        const string text = "prefixFIRSTSECONDoutside";
        int[] widths = [6, 5, 6, 7];
        var y = new[] { -26.0, -7.5, 11.0, 31.5 };
        var tops = widths.SelectMany((count, line) => Enumerable.Repeat(y[line], count)).ToArray();
        var runs = new List<string>();
        Assert.True(EditorViewportInk.TryDraw(text, 9, 0, 31.5, 0.5, 600, i => tops[i],
            (i, n) => { runs.Add(text.Substring(i, n)); return true; }));
        Assert.Equal(new[] { "FIRST", "SECOND" }, runs);
    }

    [Fact]
    public void ThirtyThousandRowsQueryOnlyBoundariesAndTheViewport()
    {
        const int count = 30_000;
        const int width = 15;
        var text = string.Concat(Enumerable.Range(1, count).Select(i => $"{i:D5} 가나다라 123\r"));
        Assert.Equal(count * width, text.Length);
        var runs = new List<string>();
        int queries = 0;
        Assert.True(EditorViewportInk.TryDraw(text, text.Length - 3 * width + 2, 0, 57, 0.5, 600,
            i => { queries++; return (i / width - count + 3) * 19; },
            (i, n) => { runs.Add(text.Substring(i, n)); return true; }));
        Assert.Equal(new[] { "29998 가나다라 123", "29999 가나다라 123", "30000 가나다라 123" }, runs);
        Assert.InRange(queries, 1, 100);
    }

    [Fact]
    public void IncompletePassNeverPermitsHidingTheNativeText()
    {
        Assert.False(EditorViewportInk.TryDraw("abc", -1, 0, 30, 0.5, 10, _ => 0, (_, _) => true));
        Assert.False(EditorViewportInk.TryDraw("abc", 0, 0, 30, 0.5, 2, i => i * 10, (_, _) => true));
        Assert.False(EditorViewportInk.TryDraw("abc", 0, 0, 30, 0.5, 3, i => i * 10, (i, _) => i != 1));
        Assert.False(EditorViewportInk.TryDraw("abc", 0, 0, 30, 0.5, 3, _ => double.NaN, (_, _) => true));
    }
}
