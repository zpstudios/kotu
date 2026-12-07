using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class InitialEditorTextTests
{
    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\n")]
    public void PrintableAsciiAndLfCanStartWithTheManagedBuffer(string text)
    {
        Assert.True(InitialEditorText.IsPrintableAsciiWithLf(text));
        var buffer = new VirtualDocumentBuffer(text);
        var session = new DocumentSession();
        var stamp = new DocumentStamp(new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), text.Length);
        session.Reset(buffer.Text, stamp);
        Assert.Equal(text, buffer.Text);
        Assert.True(session.CanClose(buffer.Text));
        buffer.Apply(buffer.Epoch, 2, [new(buffer.Length, 0, "\n")]);
        Assert.False(session.MatchesBaseline(buffer.Text));
        buffer.Apply(buffer.Epoch, 3, [new(buffer.Length - 1, 1, "")]);
        Assert.True(session.CanClose(buffer.Text));
        Assert.Equal(stamp, session.DiskStamp);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("\t")]
    [InlineData("\r")]
    [InlineData("a\r\nb")]
    [InlineData("\u001f")]
    [InlineData("\u007f")]
    [InlineData("\u0085")]
    [InlineData("\u2028")]
    [InlineData("한글")]
    [InlineData("😀")]
    public void UnverifiedCharactersKeepNativeInitialization(string text)
    {
        Assert.False(InitialEditorText.IsPrintableAsciiWithLf(text));
        Assert.False(InitialEditorText.IsPrintableAsciiWithLf(new string('a', 959_998) + text));
    }

    [Fact]
    public void IsolatedSurrogatesAlsoKeepNativeInitialization()
    {
        Assert.False(InitialEditorText.IsPrintableAsciiWithLf(new string((char)0xd800, 1)));
        Assert.False(InitialEditorText.IsPrintableAsciiWithLf(new string((char)0xdc00, 1)));
    }
}
