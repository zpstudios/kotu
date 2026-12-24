using System.Text;
using KOTU.Core.Content;
using KOTU.Core.Threading;
using Xunit;

namespace KOTU.Core.Tests;

public sealed class TextDraftTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "KotuDrafts-" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("Untitled", "한글 😀\nsecond line")]
    [InlineData("empty.txt", "")]
    public void OrphanIsEncryptedAndRecoverableWithoutTouchingSource(string name, string text)
    {
        if (!OperatingSystem.IsWindows()) return;
        Directory.CreateDirectory(_folder);
        var source = Path.Combine(_folder, name);
        File.WriteAllText(source, "original");
        using (var writer = TextDraft.Create(_folder))
        {
            writer.Write(name, text);
            Assert.Empty(TextDraft.ListAvailable(_folder));
        }
        var file = Assert.Single(Directory.GetFiles(_folder, "*.draft"));
        var bytes = File.ReadAllBytes(file);
        Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(name)));
        if (text.Length != 0) Assert.Equal(-1, bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text)));
        var entry = Assert.Single(TextDraft.ListAvailable(_folder));
        Assert.Equal(name, entry.Name);
        Assert.Equal(text.Length, entry.Length);
        var recovered = TextDraft.Open(_folder, entry);
        using var owner = recovered.Draft;
        Assert.Equal(text, recovered.Text);
        Assert.Empty(TextDraft.ListAvailable(_folder));
        owner.Discard();
        Assert.False(File.Exists(file));
        Assert.Equal("original", File.ReadAllText(source));
    }

    [Fact]
    public void TwoWindowsSameNameAreIndependentAndStaleSelectionCannotDiscardNewEdits()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var active = TextDraft.Create(_folder);
        active.Write("same.txt", "active");
        using (var another = TextDraft.Create(_folder)) another.Write("same.txt", "different");
        var entry = Assert.Single(TextDraft.ListAvailable(_folder));
        var opened = TextDraft.Open(_folder, entry);
        using (var owner = opened.Draft)
        {
            Assert.Equal("different", opened.Text);
            var error = Record.Exception(() => TextDraft.Open(_folder, entry));
            Assert.True(error is IOException or UnauthorizedAccessException);
            owner.Write("same.txt", "new");
        }
        Assert.Throws<IOException>(() => TextDraft.Open(_folder, entry));
        var current = Assert.Single(TextDraft.ListAvailable(_folder));
        var second = TextDraft.Open(_folder, current);
        using (second.Draft)
        {
            Assert.Equal("new", second.Text);
            second.Draft.Discard();
        }
        active.Dispose();
        var first = TextDraft.Open(_folder, Assert.Single(TextDraft.ListAvailable(_folder)));
        using (first.Draft) Assert.Equal("active", first.Text);
    }

    [Fact]
    public void OverLimitAndInterruptedReplacementPreserveLastCompleteDraft()
    {
        if (!OperatingSystem.IsWindows()) return;
        string text = new('한', TextDraft.MaxChars);
        using (var writer = TextDraft.Create(_folder))
        {
            writer.Write("Untitled", text);
            Assert.Throws<InvalidDataException>(() => writer.Write("Untitled", text + "x"));
            var target = Assert.Single(Directory.GetFiles(_folder, "*.draft"));
            File.WriteAllBytes(target + ".tmp", [1, 2, 3]);
        }
        var item = Assert.Single(TextDraft.ListAvailable(_folder));
        var opened = TextDraft.Open(_folder, item);
        using (opened.Draft) Assert.Equal(text, opened.Text);
    }

    [Fact]
    public void BadOrRenamedCiphertextDoesNotHideGoodDraftOrGetDeleted()
    {
        if (!OperatingSystem.IsWindows()) return;
        using (var writer = TextDraft.Create(_folder)) writer.Write("test", "good");
        var file = Assert.Single(Directory.GetFiles(_folder, "*.draft"));
        File.Copy(file, Path.Combine(_folder, $"{Guid.NewGuid():N}.draft"));
        File.WriteAllBytes(Path.Combine(_folder, $"{Guid.NewGuid():N}.draft"), [0, 1, 2, 3]);
        Assert.Single(TextDraft.ListAvailable(_folder));
        Assert.Equal(3, Directory.GetFiles(_folder, "*.draft").Length);
    }

    [Fact]
    public async Task DiscardFollowsPendingWritesAndOldOwnerCannotResurrectDraft()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var worker = new ModuleWorker("draft test");
        using var writer = TextDraft.Create(_folder);
        var first = worker.Run(_ => writer.Write("same.txt", "edit"));
        var second = worker.Run(_ => writer.Write("same.txt", "latest"));
        var discard = worker.Run(_ => writer.Discard());
        await Task.WhenAll(first, second, discard);
        Assert.Throws<ObjectDisposedException>(() => writer.Write("same.txt", "late"));
        Assert.Empty(Directory.EnumerateFiles(_folder));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
