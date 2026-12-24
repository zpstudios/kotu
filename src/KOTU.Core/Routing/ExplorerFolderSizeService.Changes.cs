namespace KOTU.Core.Routing;

public enum ExplorerComparisonState { BaselineSaved, Compared, Incomplete, NoSnapshot, SaveFailed }

public sealed record ExplorerFileSizeChange(string RelativePath, long? Before, long? After)
{
    public long Delta => (After ?? 0) - (Before ?? 0);
}

public sealed record ExplorerSizeComparison(ExplorerComparisonState State, ExplorerFolderSize Current,
    ExplorerFolderSize? Baseline = null, int ChangedFiles = 0, IReadOnlyList<ExplorerFileSizeChange>? Largest = null);

public sealed partial class ExplorerFolderSizeService
{
    public Task<ExplorerSizeComparison> CompareAsync(string folder, bool resetBaseline = false,
        CancellationToken cancellation = default)
    {
        var path = Normalize(folder);
        lock (_gate)
        {
            if (_disposed || cancellation.IsCancellationRequested)
                return Task.FromCanceled<ExplorerSizeComparison>(new(true));
            var revision = _revision;
            _worker ??= new("KOTU folder sizes", ThreadPriority.BelowNormal);
            return _worker.Run(context => CompareFolder(path, revision, resetBaseline, context.Cancellation),
                cancellation).WaitAsync(cancellation);
        }
    }

    private ExplorerSizeComparison CompareFolder(string path, long revision, bool reset, CancellationToken token)
    {
        string? display;
        lock (_gate)
        {
            EnsureCurrent(revision, token);
            display = _displayFolder;
        }
        var initial = Inspect(path, null, token);
        if (!initial.IsFolder || initial.Issue is not null)
            return new(ExplorerComparisonState.Incomplete, Unavailable(initial.Issue ?? new(Changed: 1)));
        var stats = new ScanCounts();
        var scope = PrepareWatch(path, display, 0, token);
        scope?.ApplyChanges();
        // 저널·메타데이터로 검증한 완전한 디스크 트리만 재사용한다. 일부만 남은 화면 LRU는 제외한다.
        var history = _store?.Begin(this, path, scope, scope?.CanRestore(path) ?? true, stats, token);
        if (history is null)
            return new(ExplorerComparisonState.NoSnapshot, Unavailable(new()));
        var result = history.Restore(path, null) ??
            Traverse(path, initial.Attributes, null, revision, token, history, stats, comparison: true);
        lock (_gate) EnsureCurrent(revision, token);
        if (result.Size.Status != ExplorerSizeStatus.Complete)
            return new(ExplorerComparisonState.Incomplete, result.Size);
        bool Stable()
        {
            lock (_gate) EnsureCurrent(revision, token);
            return scope?.HasChanges(path) != true;
        }
        if (Stable())
        {
            var comparison = history.Compare(result, reset, scope, Stable, token);
            if (Stable()) return comparison;
        }
        return new(ExplorerComparisonState.Incomplete, result.Size with
        {
            Status = ExplorerSizeStatus.Partial, Issues = new(Changed: 1),
        });
    }

    private static ExplorerSizeComparison CompareFiles(string root, Dictionary<string, DiskFolder> before,
        Dictionary<string, DiskFolder> after, CancellationToken token)
    {
        var largest = new List<ExplorerFileSizeChange>(MaximumItems + 1);
        int count = 0;
        // 파일 경로별로 한 번만 센다. 이동은 이전 경로 제거와 새 경로 추가로 나타난다.
        foreach (var folder in before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase))
        {
            token.ThrowIfCancellationRequested();
            var old = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            if (before.TryGetValue(folder, out var previous))
                foreach (var item in previous.Items)
                {
                    token.ThrowIfCancellationRequested();
                    if (!item.Folder) old.Add(item.Name, item.Bytes);
                }
            if (after.TryGetValue(folder, out var current))
                foreach (var item in current.Items)
                {
                    token.ThrowIfCancellationRequested();
                    if (!item.Folder)
                        Include(folder, item.Name, old.Remove(item.Name, out var size) ? size : null, item.Bytes);
                }
            foreach (var (name, bytes) in old)
            {
                token.ThrowIfCancellationRequested();
                Include(folder, name, bytes, null);
            }
        }
        return new(ExplorerComparisonState.Compared, after[root].Value.Size, before[root].Value.Size, count, largest);

        void Include(string folder, string name, long? prior, long? now)
        {
            if (prior == now) return;
            count++;
            var magnitude = Math.Abs((now ?? 0) - (prior ?? 0));
            if (largest.Count == MaximumItems && magnitude < Math.Abs(largest[^1].Delta)) return;
            var relative = Path.GetRelativePath(root, Path.Combine(folder, name));
            var index = largest.FindIndex(item => magnitude > Math.Abs(item.Delta) ||
                magnitude == Math.Abs(item.Delta) && StringComparer.OrdinalIgnoreCase.Compare(relative, item.RelativePath) < 0);
            largest.Insert(index < 0 ? largest.Count : index, new(relative, prior, now));
            if (largest.Count > MaximumItems) largest.RemoveAt(MaximumItems);
        }
    }
}
