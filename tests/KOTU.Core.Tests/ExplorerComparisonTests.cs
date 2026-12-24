using System.Text;
using KOTU.Core.Routing;
using Xunit;
using Diff = KOTU.Core.Routing.ExplorerComparison;

namespace KOTU.Core.Tests;

public sealed class ExplorerComparisonTests
{
    [Fact]
    public void Only_a_visible_pair_including_the_clicked_file_qualifies()
    {
        var a = Item("a.txt");
        var b = Item("b.md");
        var c = Item("c.txt");
        ExplorerListing.Entry[] view = [a, b, c];
        var target = ExplorerMenuTarget.Capture("dir", 1, b.Path, view, [b.Path, a.Path], [c.Path])!;
        Assert.True(Diff.IsPair(target.Working));
        Assert.Equal(a, target.Working[0]);
        Assert.False(target.IsCurrent("dir", 1, view, [b.Path], [a.Path, b.Path], true));
        Assert.False(Diff.IsPair(ExplorerMenuTarget.Capture("dir", 1, c.Path, view, [b.Path, a.Path], [c.Path])!.Working));
        Assert.True(Diff.IsPair(ExplorerMenuTarget.Capture("dir", 1, c.Path, view, ["hidden"], [b.Path, c.Path])!.Working));
        Assert.False(Diff.IsPair(view));
        Assert.False(Diff.IsPair([a, a]));
        Assert.False(Diff.IsPair([a, b with { IsFolder = true }]));
    }

    [Fact]
    public void Insert_delete_and_replace_align_anchors_and_retain_line_numbers()
    {
        var result = Diff.CompareText("A\r\nold\rB\nC\nremove\nD"u8.ToArray(),
            "A\nnew\nB\ninsert\nC\nD\n"u8.ToArray(), default);
        Assert.Equal(new Diff.Row[]
        {
            new(1, "A", 1, "A", Diff.Change.Same),
            new(2, "old", 2, "new", Diff.Change.Changed),
            new(3, "B", 3, "B", Diff.Change.Same),
            new(null, null, 4, "insert", Diff.Change.Added),
            new(4, "C", 5, "C", Diff.Change.Same),
            new(5, "remove", null, null, Diff.Change.Removed),
            new(6, "D", 6, "D", Diff.Change.Same),
            new(null, null, 7, "", Diff.Change.Added)
        }, result.Rows);
        Assert.Empty(Diff.CompareText([], [], default).Rows);
        Assert.Equal(Diff.Change.Removed, Assert.Single(Diff.CompareText("a"u8.ToArray(), [], default).Rows).Kind);
    }

    [Fact]
    public void Detects_legacy_Korean_and_BOM_before_UTF8_and_rejects_binary_data()
    {
        var legacy = CodePagesEncodingProvider.Instance.GetEncoding(949)!.GetBytes("한글");
        var bom = Encoding.Unicode;
        var text = Diff.CompareText(legacy, [.. bom.GetPreamble(), .. bom.GetBytes("한글")], default);
        Assert.Equal("CP949", text.LeftEncoding);
        Assert.Equal("UTF-16", text.RightEncoding);
        Assert.Equal(Diff.Change.Same, Assert.Single(text.Rows).Kind);
        Assert.Throws<InvalidDataException>(() => Diff.CompareText([0], [], default));
        Assert.Throws<DecoderFallbackException>(() => Diff.CompareText([0xff, 0xfe, 0x41], [], default));
    }

    [Fact]
    public void Common_lines_do_not_consume_the_unmatched_work_budget()
    {
        var many = Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Repeat("x", 2500)));
        var other = Encoding.UTF8.GetBytes(string.Join("\n", Enumerable.Repeat("y", 2500)));
        Assert.Equal(2500, Diff.CompareText(many, many, default).Rows.Count);
        Assert.Throws<InvalidDataException>(() => Diff.CompareText(many, other, default));
        Assert.Throws<InvalidDataException>(() => Diff.CompareText(Encoding.UTF8.GetBytes(new string('\n', 10000)), [], default));
        Assert.Throws<InvalidDataException>(() => Diff.CompareText(Encoding.UTF8.GetBytes(new string('a', 4097)), [], default));
        Assert.Throws<OperationCanceledException>(() => Diff.CompareText(many, other, new CancellationToken(true)));
    }

    [Fact]
    public async Task Mixed_or_oversized_files_are_rejected_before_reading()
    {
        var a = Item("a.txt") with { Size = 1024 * 1024 + 1 };
        await Assert.ThrowsAsync<InvalidDataException>(() => Diff.CompareAsync([a, Item("b.txt")], Decode, default));
        await Assert.ThrowsAsync<InvalidDataException>(() => Diff.CompareAsync([Item("a.txt"), Item("b.png")], Decode, default));
    }

    [Fact]
    public async Task Rechecks_both_files_after_decode_and_guards_original_attributes()
    {
        var folder = Directory.CreateTempSubdirectory("kotu-compare-");
        try
        {
            var a = Path.Combine(folder.FullName, "a.png");
            var b = Path.Combine(folder.FullName, "b.jpg");
            File.WriteAllText(a, "first");
            File.WriteAllText(b, "second");
            var files = ExplorerListing.List(folder.FullName, ExplorerListing.AllFiles);
            var pair = Assert.IsType<Diff.Images<string>>(await Diff.CompareAsync(files, Decode, default));
            Assert.Equal("first", pair.Left);
            Assert.Equal("second", pair.Right);
            foreach (var flag in new[] { FileAttributes.ReparsePoint, FileAttributes.Offline, (FileAttributes)0x40000 })
                await Assert.ThrowsAsync<IOException>(() => Diff.CompareAsync(
                    [files[0], files[1] with { Attributes = flag }], Decode, default));
            await Assert.ThrowsAsync<IOException>(() => Diff.CompareAsync(files, (bytes, token) =>
            {
                if (Encoding.UTF8.GetString(bytes) == "second") File.AppendAllText(a, "changed");
                return Decode(bytes, token);
            }, default));
        }
        finally { folder.Delete(true); }
    }

    private static Task<string> Decode(byte[] bytes, CancellationToken token) => Task.FromResult(Encoding.UTF8.GetString(bytes));
    private static ExplorerListing.Entry Item(string path) => new(path, path, false, 0, default, default);
}
