using KOTU.Core.Contracts;

namespace KOTU.Core.Routing;

/// <summary>한 목록 세대의 가시 이웃만 예열한다. 실패와 취소도 예산에 포함해 자동 재시도를 막는다.</summary>
public sealed class BrowseInfoWarmup(int generation)
{
    public enum Kind { None, Audio, Video, Pdf, Text, Zip }
    public const int MaxAttempts = 24;
    public const int TextBytes = 512 * 1024;
    public const int ZipBytes = 128 * 1024;
    public sealed record Visible(ExplorerListing.Entry Entry, CancellationToken Lifetime);
    public sealed record Candidate(Visible Row, BrowseInfoKey Key, Kind Type, int Offset);
    private readonly HashSet<BrowseInfoKey> _attempted = [];
    private readonly Dictionary<BrowseInfoKey, IReadOnlyList<ContentInfoItem>> _ready = [];

    public IReadOnlyList<ContentInfoItem>? Get(BrowseInfoKey key) => _ready.GetValueOrDefault(key);

    public void Remember(Candidate candidate, Visible? live, IReadOnlyList<ContentInfoItem> rows)
    {
        if (live == candidate.Row && !candidate.Row.Lifetime.IsCancellationRequested &&
            _attempted.Contains(candidate.Key)) _ready[candidate.Key] = rows;
    }

    // UI에서 직렬 소비. 다음 행을 우선하고 실제 발사 직전에 컨테이너를 다시 확인한다.
    public IEnumerable<Candidate> Plan(BrowseInfoKey selected, Func<int, Visible?> visible,
        Func<string, Kind> classify, Func<BrowseInfoKey, bool> cached)
    {
        if (selected.Generation != generation) yield break;
        var count = 0;
        foreach (var offset in new[] { 1, -1, 2, -2 })
        {
            if (count == 2 || _attempted.Count >= MaxAttempts) yield break;
            if (visible(offset) is not { } row || row.Lifetime.IsCancellationRequested) continue;
            var entry = row.Entry;
            var type = classify(entry.Name);
            if (!Eligible(entry, type)) continue;
            var key = BrowseInfoKey.From(entry, generation);
            if (key == selected || cached(key) || !_attempted.Add(key)) continue;
            count++;
            yield return new(row, key, type, offset);
        }
    }

    private static bool Eligible(ExplorerListing.Entry entry, Kind type) =>
        BrowseInfo.CanReadContent(entry) && !entry.Attributes.HasFlag(FileAttributes.ReparsePoint) &&
        !entry.Path.StartsWith(@"\\", StringComparison.Ordinal) && entry.Size > 0 && entry.Size <= (type switch
        {
            Kind.Audio => 128 * 1024 * 1024,
            Kind.Video => 1024 * 1024 * 1024,
            Kind.Pdf => 16 * 1024 * 1024,
            Kind.Text => TextBytes,
            Kind.Zip => ZipBytes,
            _ => 0,
        });

    /// <summary>워커 전용. 확인 실패·변경·부분 결과는 선택 캐시에 넣지 않는다.</summary>
    public static IReadOnlyList<ContentInfoItem>? ReadVerified(ExplorerListing.Entry entry, Kind type,
        Func<Func<bool>, IReadOnlyList<ContentInfoItem>?> read, CancellationToken cancellation,
        Func<string, bool, CancellationToken, ExplorerFileIdentity?>? identity = null)
    {
        cancellation.ThrowIfCancellationRequested();
        if (!Eligible(entry, type)) return null;
        identity ??= ExplorerFileIdentity.ReadLocal;
        var allowed = true;
        bool Current()
        {
            cancellation.ThrowIfCancellationRequested();
            if (!allowed) return false;
            var current = identity(entry.Path, entry.IsPlaceholder, cancellation);
            cancellation.ThrowIfCancellationRequested();
            return allowed = current?.Matches(entry) == true;
        }
        if (!Current()) return null;
        var rows = read(Current);
        cancellation.ThrowIfCancellationRequested();
        return rows is { Count: > 0 } && rows.Any(row => !string.IsNullOrWhiteSpace(row.Value)) && Current()
            ? BrowseInfo.MergeRich(entry, rows) : null;
    }
}
