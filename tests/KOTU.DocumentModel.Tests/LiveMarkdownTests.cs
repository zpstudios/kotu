using KOTU.Module.Document;
using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class LiveMarkdownTests
{
    [Fact]
    public void NewRevisionRendersUnsavedChangesAndUndoWithoutChangingTheBuffer()
    {
        const string original = "# draft\n\nA|B\n---|---\n1|2";
        var buffer = new VirtualDocumentBuffer(original);
        buffer.Apply(buffer.Epoch, 2, [new(2, 5, "**final**")]);
        var blocks = MarkdownParser.ParsePreview(buffer.Text, CancellationToken.None)!;
        var heading = Assert.Single(blocks[0].Spans);
        Assert.Equal("final", heading.Text);
        Assert.True(heading.Bold);
        Assert.Equal(2, blocks[2].Table!.Cells.Count);
        Assert.Equal(2, buffer.Version);
        buffer.Apply(buffer.Epoch, 3, [new(2, 9, "draft")]);
        Assert.Equal(original, buffer.Text);
        Assert.Equal("draft", Assert.Single(MarkdownParser.ParsePreview(buffer.Text, default)![0].Spans).Text);
    }

    [Fact]
    public void CancelledPreviewIsNeverReturnedAsFallbackText()
    {
        Assert.Throws<OperationCanceledException>(() => MarkdownParser.ParsePreview("# stale", new(true)));
        Assert.Empty(MarkdownParser.ParsePreview("", default)!);
    }

    [Fact]
    public void WideTableChargesForPaddedCellsAndLeavesFullViewUnchanged()
    {
        var row = string.Join('|', Enumerable.Repeat("value", 100));
        var delimiter = string.Join('|', Enumerable.Repeat("---", 100));
        var atLimit = row + "\n" + delimiter + string.Concat(Enumerable.Repeat("\nshort", 29));
        Assert.Equal(30, MarkdownParser.ParsePreview(atLimit, default)!.Count);
        Assert.Null(MarkdownParser.ParsePreview(atLimit + "\nshort", default));
        Assert.Equal(31, MarkdownParser.Parse(atLimit + "\nshort").Count);
    }

    [Fact]
    public void OversizedSingleParagraphDoesNotBecomeOneExpensiveRenderBatch()
    {
        var lines = string.Join('\n', Enumerable.Repeat("text", 600));
        Assert.Null(MarkdownParser.ParsePreview(lines, default));
        Assert.Equal(1199, Assert.Single(MarkdownParser.Parse(lines)).Spans.Count);
    }
}
