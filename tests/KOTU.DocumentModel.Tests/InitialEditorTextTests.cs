using System.Text;
using Xunit;

namespace KOTU.DocumentModel.Tests;

public sealed class InitialEditorTextTests
{
    [Theory]
    [InlineData("")]
    [InlineData("\n\n")]
    [InlineData(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\n")]
    [InlineData("\t")]
    [InlineData("한글")]
    [InlineData("가\t힣\n한글\t123\n")]
    [InlineData("a\r\nb")]
    [InlineData("\r\n\r\n")]
    [InlineData("가\t힣\r\n한글\t123\r\n")]
    public void SupportedPlainTextStartsWithTheNormalizedManagedBaseline(string text)
    {
        Assert.True(InitialEditorText.CanDeferNativeText(text));
        var buffer = new VirtualDocumentBuffer(text);
        var session = new DocumentSession();
        var stamp = new DocumentStamp(new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc), text.Length);
        session.Reset(buffer.Text, stamp);
        Assert.Equal(text.Replace("\r\n", "\n"), buffer.Text);
        Assert.True(session.CanClose(buffer.Text));
        buffer.Apply(buffer.Epoch, 2, [new(buffer.Length, 0, "\n")]);
        Assert.False(session.MatchesBaseline(buffer.Text));
        buffer.Apply(buffer.Epoch, 3, [new(buffer.Length - 1, 1, "")]);
        Assert.True(session.CanClose(buffer.Text));
        Assert.Equal(stamp, session.DiskStamp);
    }

    [Theory]
    [InlineData("\0")]
    [InlineData("\r")]
    [InlineData("\r\r\n")]
    [InlineData("\r\n\r")]
    [InlineData("가\r나")]
    [InlineData("가\n나\r\n")]
    [InlineData("가\r\n나\n")]
    [InlineData("\r\n\n")]
    [InlineData("\u001f")]
    [InlineData("\u007f")]
    [InlineData("\u0085")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    [InlineData("\u00a0")]
    [InlineData("\u200b")]
    [InlineData("\ufeff")]
    [InlineData("가\ufeff나")]
    [InlineData("ㄱ")]
    [InlineData("가")]
    [InlineData("é")]
    [InlineData("😀")]
    public void UnverifiedCharactersKeepNativeInitialization(string text)
    {
        Assert.False(InitialEditorText.CanDeferNativeText(text));
        Assert.False(InitialEditorText.CanDeferNativeText(new string('a', 959_998) + text));
    }

    [Fact]
    public void IsolatedSurrogatesAlsoKeepNativeInitialization()
    {
        Assert.False(InitialEditorText.CanDeferNativeText(new string((char)0xd800, 1)));
        Assert.False(InitialEditorText.CanDeferNativeText(new string((char)0xdc00, 1)));
    }

    [Theory]
    [InlineData("UTF-8", "ASCII\t123")]
    [InlineData("UTF-8", "한글\t123")]
    [InlineData("UTF-8 BOM", "한글\t123")]
    [InlineData("UTF-16 LE", "한글\t123")]
    [InlineData("UTF-16 BE", "한글\t123")]
    [InlineData("CP949", "한글\t123")]
    public void LargeWindowsDocumentRetainsOriginalBytesAfterEditSaveAndUndo(string name, string row)
    {
        var encoding = name switch
        {
            "UTF-8" => new UTF8Encoding(false), "UTF-8 BOM" => new UTF8Encoding(true),
            "UTF-16 LE" => Encoding.Unicode, "UTF-16 BE" => Encoding.BigEndianUnicode,
            _ => CodePagesEncodingProvider.Instance.GetEncoding(949)!,
        };
        byte[] Encode(string text) => [.. encoding.GetPreamble(), .. encoding.GetBytes(text)];
        var original = string.Join("\r\n", Enumerable.Repeat(row, 30_000));
        var bytes = Encode(original);
        Assert.True(InitialEditorText.CanDeferNativeText(original));
        var buffer = new VirtualDocumentBuffer(original);
        Assert.Equal(30_000, buffer.LineCount);
        var baseline = string.Join("\n", Enumerable.Repeat(row, 30_000));
        var session = new DocumentSession();
        session.Reset(buffer.Text, new DocumentStamp(default, bytes.Length));
        Assert.True(session.CanClose(baseline));

        var offset = (row.Length + 1) * 29_999;
        Assert.True(buffer.Apply(buffer.Epoch, 2, [new(offset, 0, "X")]));
        Assert.False(session.CanClose(buffer.Text));
        var operation = session.TryBeginSave()!;
        var saved = buffer.VerifySnapshot(buffer.Epoch, 2, baseline.Insert(offset, "X"), false);
        Assert.True(session.TryCommitSave(operation, saved.Text, new DocumentStamp(default,
            Encode(saved.Text.Replace("\n", "\r\n")).Length)));
        session.EndSave(operation);
        Assert.True(session.CanClose(buffer.Text));

        Assert.True(buffer.Apply(buffer.Epoch, 3, [new(offset, 1, "")]));
        Assert.False(session.CanClose(buffer.Text));
        var undone = buffer.VerifySnapshot(buffer.Epoch, 3, baseline, false);
        Assert.Equal(bytes, Encode(undone.Text.Replace("\n", "\r\n")));
    }
}
