using KOTU.Core.Contracts;
using KOTU.Core.Routing;
using Xunit;
using Kind = KOTU.Core.Routing.BrowseInfoWarmup.Kind;

namespace KOTU.Core.Tests;

public class BrowseInfoWarmupTests
{
    private static ExplorerListing.Entry FileAt(int index) => new($@"C:\fixtures\{index}.txt", $"{index}.txt",
        false, 300_000, new(2026, 1, 3), new(2026, 1, 1), Attributes: FileAttributes.Normal);

    private static ExplorerFileIdentity Local(ExplorerListing.Entry entry) =>
        new(entry.Size, entry.Modified.ToUniversalTime(), entry.Created.ToUniversalTime(), entry.Attributes);

    [Fact]
    public void Planning_checks_only_nearest_visible_uncached_rows_and_charges_failed_attempts()
    {
        var warm = new BrowseInfoWarmup(7);
        var probes = 0;
        var issued = new List<int>();
        for (var i = 1; i <= 10000; i++)
        {
            var start = i * 10;
            var active = BrowseInfoKey.From(FileAt(start), 7);
            BrowseInfoWarmup.Visible? Visible(int offset)
            {
                probes++;
                return offset == -1 ? null : new(FileAt(start + offset), default);
            }
            var plan = warm.Plan(active, Visible, _ => Kind.Text, key => key.Name == $"{start + 2}.txt");
            issued.AddRange(plan.Select(p => p.Offset));
        }
        Assert.Equal(Enumerable.Repeat(new[] { 1, -2 }, 12).SelectMany(pair => pair), issued);
        Assert.Equal(48, probes);
    }

    [Fact]
    public void Completed_hit_needs_no_repeat_work_and_is_invalidated_by_entry_identity_or_generation()
    {
        var warm = new BrowseInfoWarmup(2);
        var active = BrowseInfoKey.From(FileAt(0), 2);
        var entry = FileAt(1);
        BrowseInfoWarmup.Visible? Visible(int offset) => offset == 1 ? new(entry, default) : null;
        var candidate = Assert.Single(warm.Plan(active, Visible, _ => Kind.Text, _ => false));
        var reads = 0;
        var rows = BrowseInfoWarmup.ReadVerified(entry, Kind.Text, _ =>
        {
            reads++;
            return [ContentInfoItem.Separator, new("Lines", "4")];
        }, default, (_, _, _) => Local(entry));
        Assert.NotNull(rows);
        warm.Remember(candidate, Visible(1), rows);
        Assert.Same(rows, warm.Get(candidate.Key));
        Assert.Empty(warm.Plan(active, Visible, _ => Kind.Text, _ => false));
        Assert.Equal(1, reads);
        Assert.Null(warm.Get(BrowseInfoKey.From(entry with { Size = 1 }, 2)));
        Assert.Null(warm.Get(BrowseInfoKey.From(entry with { Attributes = FileAttributes.Offline }, 2)));
        Assert.Null(warm.Get(BrowseInfoKey.From(entry, 3)));
        Assert.Empty(warm.Plan(active with { Generation = 3 }, _ => throw new Exception(), _ => Kind.Text, _ => false));
    }

    [Fact]
    public void Recycled_or_hidden_row_cannot_publish_and_cancelled_or_duplicate_requests_are_not_retried()
    {
        using var lifetime = new CancellationTokenSource();
        var warm = new BrowseInfoWarmup(6);
        var active = BrowseInfoKey.From(FileAt(5), 6);
        var row = new BrowseInfoWarmup.Visible(FileAt(6), lifetime.Token);
        var candidate = Assert.Single(warm.Plan(active, _ => row, _ => Kind.Text, _ => false));
        warm.Remember(candidate, null, [new("Lines", "1")]);
        warm.Remember(candidate, row with { Entry = FileAt(8) }, [new("Lines", "1")]);
        Assert.Null(warm.Get(candidate.Key));
        lifetime.Cancel();
        warm.Remember(candidate, row, [new("Lines", "1")]);
        Assert.Null(warm.Get(candidate.Key));
        Assert.Empty(warm.Plan(active, _ => row with { Lifetime = default }, _ => Kind.Text, _ => false));
    }

    [Fact]
    public void Blocked_listings_and_oversized_work_never_probe_the_file()
    {
        var entry = FileAt(1);
        foreach (var blocked in new[]
        {
            entry with { Attributes = 0 }, entry with { IsPlaceholder = true }, entry with { IsFolder = true },
            entry with { Attributes = FileAttributes.Offline }, entry with { Attributes = (FileAttributes)0x40000 },
            entry with { Attributes = (FileAttributes)0x400000 }, entry with { Attributes = FileAttributes.ReparsePoint },
            entry with { Path = @"\\server\share\x.txt" }, entry with { Size = -1 }, entry with { Size = BrowseInfoWarmup.TextBytes + 1 },
        })
            Assert.Null(BrowseInfoWarmup.ReadVerified(blocked, Kind.Text, _ => throw new Exception(), default,
                (_, _, _) => throw new Exception()));
        foreach (var type in new[] { Kind.Zip, Kind.None })
            Assert.Null(BrowseInfoWarmup.ReadVerified(entry, type, _ => throw new Exception(), default,
                (_, _, _) => throw new Exception()));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void State_change_before_read_after_shell_wait_or_before_publish_leaves_no_cacheable_result(int change)
    {
        var entry = FileAt(1);
        var current = Local(entry);
        var probes = 0;
        var batches = 0;
        var rows = BrowseInfoWarmup.ReadVerified(entry, Kind.Video, recheck =>
        {
            if (recheck()) batches++;
            else Assert.False(recheck());
            return [new("Title", "test")];
        }, default, (_, _, _) => ++probes == change ? null : current);
        Assert.Null(rows);
        Assert.Equal(change == 3 ? 1 : 0, batches);
        Assert.Equal(change, probes);
    }

    [Fact]
    public void Incomplete_or_cancelled_batch_preserves_on_demand_fallback()
    {
        var entry = FileAt(1);
        var current = Local(entry);
        Assert.Null(BrowseInfoWarmup.ReadVerified(entry, Kind.Pdf, _ => null, default, (_, _, _) => current));
        Assert.Null(BrowseInfoWarmup.ReadVerified(entry, Kind.Audio, _ => [ContentInfoItem.Separator, new("Title", "")],
            default, (_, _, _) => current));
        using var cancellation = new CancellationTokenSource();
        Assert.Throws<OperationCanceledException>(() => BrowseInfoWarmup.ReadVerified(entry, Kind.Audio,
            _ => { cancellation.Cancel(); return [new("Title", "test")]; }, cancellation.Token, (_, _, _) => current));
    }
}
