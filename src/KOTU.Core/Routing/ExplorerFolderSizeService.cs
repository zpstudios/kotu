using System.Security;
using KOTU.Core.Threading;

namespace KOTU.Core.Routing;

/// <summary>
/// 세션 전용 용량 스냅샷. List와 명시 순위 요청은 같은 작업을 공유한다.
/// 모든 파일시스템 접근은 전용 BelowNormal 워커에서만 하며, 해제는 그 워커를 기다리지 않는다.
/// 화면 스냅샷과 감시가 연속된 하위 집계를 분리한다. 재탐색은 화면 요청의 수명만 닫는다.
/// </summary>
public sealed partial class ExplorerFolderSizeService : IDisposable
{
    public const int MaximumItems = 10;
    private sealed record Snapshot(bool IsFolder, ExplorerFolderSize Size, IReadOnlyList<ExplorerSizedItem> Largest);
    private sealed class Pending(string path, long revision)
    {
        public readonly string Path = path;
        public readonly long Revision = revision;
        public readonly CancellationTokenSource Cancellation = new();
        public readonly TaskCompletionSource<Snapshot> Completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Consumers;
        public bool NotifyAfterCompletion;
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, (Snapshot Value, LinkedListNode<string> Node)> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _recent = new();
    private readonly Dictionary<string, Pending> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly IExplorerSizeFileSystem _files;
    private readonly int _capacity;
    private ModuleWorker? _worker;
    private long _revision;
    private string? _displayFolder;
    private long _refreshUntil;
    private bool _disposed;

    public ExplorerFolderSizeService(int capacity = 256) : this(new ExplorerSizeFileSystem(), capacity,
        ExplorerSizeWatch.Open) { }
    internal ExplorerFolderSizeService(IExplorerSizeFileSystem files, int capacity = 256,
        OpenSizeWatch? observe = null, IExplorerSizePlatform? platform = null, string? cacheDirectory = null)
    {
        _files = files;
        _capacity = Math.Max(1, capacity);
        _observe = observe;
        if (platform is not null) _store = new(platform, cacheDirectory);
    }

    public long Revision { get { lock (_gate) return _revision; } }
    /// <summary>명시 무효화 호출 스레드에서만 알린다. 워커 완료는 이 이벤트를 발생시키지 않는다.</summary>
    public event Action? Changed;

    public async Task<ExplorerFolderSize> GetAsync(string path, CancellationToken cancellation = default) =>
        (await GetSnapshotAsync(Normalize(path), cancellation).ConfigureAwait(false)).Size;

    public async Task<ExplorerLargestItems> GetLargestAsync(string folder, int limit = MaximumItems,
        CancellationToken cancellation = default)
    {
        if (limit is < 1 or > MaximumItems) throw new ArgumentOutOfRangeException(nameof(limit));
        var path = Normalize(folder);
        var result = await GetSnapshotAsync(path, cancellation).ConfigureAwait(false);
        if (!result.IsFolder && result.Size.Status != ExplorerSizeStatus.Unavailable)
            return new(path, Unavailable(new(MetadataUnavailable: 1)), []);
        return new(path, result.Size, result.Largest.Take(limit).ToArray());
    }

    /// <summary>IO 없이 계산된 값만 읽는다. 조회 자체는 새 작업을 시작하지 않는다.</summary>
    public bool TryGetCached(string path, out ExplorerFolderSize? value)
    {
        lock (_gate)
        {
            if (!_disposed && TryCached(Normalize(path), out var cached)) { value = cached!.Size; return true; }
            value = null;
            return false;
        }
    }

    private Task<Snapshot> GetSnapshotAsync(string path, CancellationToken cancellation)
    {
        lock (_gate)
        {
            if (_disposed || cancellation.IsCancellationRequested) return Task.FromCanceled<Snapshot>(new(true));
            // 감시 중인 경로는 UI 알림 병합을 기다리지 않고 워커가 먼저 변경 목록을 적용한다.
            if (_observe is null && TryCached(path, out var cached)) return Task.FromResult(cached!);
            if (!_pending.TryGetValue(path, out var pending))
            {
                pending = new(path, _revision);
                _pending.Add(path, pending);
                _worker ??= new("KOTU folder sizes", ThreadPriority.BelowNormal);
                var work = _worker.Run(context => Scan(path, pending.Revision, context.Cancellation), pending.Cancellation.Token);
                _ = CompleteAsync(pending, work);
            }
            ++pending.Consumers;
            return ConsumeAsync(pending, cancellation);
        }
    }

    private async Task<Snapshot> ConsumeAsync(Pending pending, CancellationToken cancellation)
    {
        try { return await pending.Completion.Task.WaitAsync(cancellation).ConfigureAwait(false); }
        finally
        {
            lock (_gate)
            {
                if (--pending.Consumers == 0 && !pending.Completion.Task.IsCompleted)
                {
                    if (_pending.TryGetValue(pending.Path, out var active) && ReferenceEquals(active, pending))
                        _pending.Remove(pending.Path);
                    // 구독자가 모두 떠난 작업만 취소한다. 새 요청은 별도 세대로 큐에 들어갈 수 있다.
                    pending.Cancellation.Cancel();
                }
            }
        }
    }

    private async Task CompleteAsync(Pending pending, Task<Snapshot> work)
    {
        Snapshot? result = null;
        Exception? error = null;
        try { result = await work.ConfigureAwait(false); }
        catch (Exception failure) { error = failure; }
        lock (_gate)
        {
            if (_pending.TryGetValue(pending.Path, out var active) && ReferenceEquals(active, pending))
                _pending.Remove(pending.Path);
            if (_disposed || pending.Revision != _revision || pending.Cancellation.IsCancellationRequested ||
                error is OperationCanceledException)
                pending.Completion.TrySetCanceled();
            else if (error is not null) pending.Completion.TrySetException(error);
            else
            {
                Put(pending.Path, result!);
                pending.Completion.TrySetResult(result!);
            }
            // 요청자가 떠났더라도 같은 폴더를 이미 표시하는 다른 표면이 있을 수 있다.
            if (pending.NotifyAfterCompletion && !_disposed && pending.Revision == _revision)
                QueueCompletedNotice(pending.Path);
            pending.Cancellation.Dispose();
        }
    }

    public void Invalidate() => Reset(keepBranches: false);

    internal void Refresh(string? folder, bool explicitRefresh = false) =>
        Reset(keepBranches: true, folder, explicitRefresh);

    private void Reset(bool keepBranches, string? folder = null, bool explicitRefresh = false)
    {
        lock (_gate)
        {
            if (_disposed) return;
            ++_revision;
            _displayFolder = folder;
            if (explicitRefresh) _refreshUntil = Environment.TickCount64 + 50;
            _completedNotices.Clear();
            _cache.Clear();
            _recent.Clear();
            foreach (var pending in _pending.Values)
            {
                pending.Cancellation.Cancel();
                pending.Completion.TrySetCanceled();
            }
            _pending.Clear();
            if (!keepBranches) _worker?.Post(ForgetBranches);
        }
        Changed?.Invoke();
    }

    private Snapshot Scan(string path, long revision, CancellationToken cancellation)
    {
        string? display;
        long refreshUntil;
        lock (_gate)
        {
            EnsureCurrent(revision, cancellation);
            display = _displayFolder;
            refreshUntil = _refreshUntil;
            // 상위 폴더 작업이 먼저 끝났다면 대기 중이던 자식 요청도 같은 결과를 쓴다.
            if (_observe is null && TryCached(path, out var cached)) return cached!;
        }
        var initial = Inspect(path, null, cancellation);
        if (initial.Issue is not null) return new(initial.IsFolder, Unavailable(initial.Issue), []);
        if (!initial.IsFolder) return new(false, ReadFile(path, initial.Attributes, cancellation), []);
        var scope = PrepareWatch(path, display, refreshUntil, cancellation);
        var stats = new ScanCounts();
        History? history = null;
        // 계산 도중의 변경은 한 번 재시도한다. 계속 쓰는 경로가 직렬 워커를 독점하지 않게 한다.
        for (var attempt = 0; ; ++attempt)
        {
            cancellation.ThrowIfCancellationRequested();
            scope?.ApplyChanges();
            if (attempt != 0) history?.Retry();
            var live = scope?.Find(path);
            if (attempt == 0 && live?.Complete is null)
                history = _store?.Begin(this, path, scope, live is null && (scope?.CanRestore(path) ?? true),
                    stats, cancellation);
            var result = live?.Complete ?? history?.Restore(path, scope) ??
                Traverse(path, initial.Attributes, scope, revision, cancellation, history, stats);
            if (scope is null || !scope.HasChanges(path))
            {
                var saved = history?.Commit(result, cancellation) == true;
                if (saved) scope?.Saved(path, history!.Generation);
                _lastReuse = new(live?.Complete is not null && history is null && stats.Enumerated == 0
                    ? "Live" : history?.Mode ?? "Cold", stats.Reused, stats.Enumerated, stats.Lengths, saved);
                return result;
            }
            if (attempt == 0 && !scope.Lost) continue;
            return result with { Size = result.Size with
            {
                Status = result.Size.Status == ExplorerSizeStatus.Complete ? ExplorerSizeStatus.Partial : result.Size.Status,
                Issues = result.Size.Issues.Add(new(Changed: 1)),
            }};
        }
    }

    private Snapshot Traverse(string path, FileAttributes attributes, SizeScope? scope, long revision,
        CancellationToken cancellation, History? history, ScanCounts stats, bool comparison = false)
    {
        var stack = new Stack<Frame>();
        stack.Push(new(path, attributes, scope?.Find(path), scope is null ? 0 : 4096, history));
        try
        {
            while (stack.TryPeek(out var frame))
            {
                cancellation.ThrowIfCancellationRequested();
                ExplorerSizeEntry? child = null;
                var finished = false;
                try
                {
                    if (frame.Enumerator is null)
                    {
                        // 스택에 넣은 뒤에도 속성을 다시 확인하고서만 폴더를 연다.
                        var current = Inspect(frame.Path, frame.Attributes, cancellation);
                        if (current.Issue is not null || !current.IsFolder)
                        {
                            frame.Issues = frame.Issues.Add(current.Issue ?? new(Changed: 1));
                            finished = true;
                        }
                        else
                        {
                            if (!frame.Replaced && history?.Replaced(frame.Path) == true)
                            {
                                frame.Replaced = true;
                                ForgetSubtree(frame.Path);
                            }
                            ++stats.Enumerated;
                            frame.Enumerator = _files.Enumerate(frame.Path).GetEnumerator();
                        }
                    }
                    if (!finished)
                    {
                        if (frame.Enumerator!.MoveNext()) child = frame.Enumerator.Current;
                        else finished = true;
                        frame.Enumerated = true;
                    }
                }
                catch (Exception error) when (IsReadError(error))
                {
                    cancellation.ThrowIfCancellationRequested();
                    frame.Issues = frame.Issues.Add(IssueFor(error));
                    finished = true;
                }
                if (finished)
                {
                    frame.Enumerator?.Dispose();
                    frame.Enumerator = null;
                    stack.Pop();
                    var final = Inspect(frame.Path, frame.Attributes, cancellation);
                    if (frame.Enumerated && (final.Issue is not null || !final.IsFolder))
                        frame.Issues = frame.Issues.Add(final.Issue ?? new(Changed: 1));
                    var result = frame.Result();
                    lock (_gate)
                    {
                        EnsureCurrent(revision, cancellation);
                        if (!comparison) Put(frame.Path, result);
                    }
                    history?.Capture(frame.Path, result, frame.Saved);
                    scope?.Remember(frame.Path, result, frame.Members, stack.Count == 0,
                        history?.HasLinks(frame.Path) == true);
                    if (!stack.TryPeek(out var parent)) return result;
                    parent.Add(new(frame.Path, Path.GetFileName(frame.Path), true, result.Size));
                    continue;
                }
                cancellation.ThrowIfCancellationRequested();
                var item = Inspect(child!.Path, child.Attributes, cancellation);
                if (item.Issue is not null)
                    frame.Add(new(child.Path, Path.GetFileName(child.Path), item.IsFolder, Unavailable(item.Issue)));
                else if (!item.IsFolder && !frame.Replaced && history?.UnchangedFile(child) is { } saved)
                    frame.Add(new(child.Path, Path.GetFileName(child.Path), false,
                        new(saved.Length, ExplorerSizeStatus.Complete, new(), frame.Started, DateTimeOffset.UtcNow)), saved);
                else if (!frame.Replaced && frame.Previous?.Members?.TryGetValue(child.Path, out var previous) == true &&
                    previous.IsFolder == item.IsFolder && history?.RequiresRead(frame.Path, previous) != true)
                    frame.Add(previous);
                else if (!item.IsFolder)
                {
                    ++stats.Lengths;
                    var identity = history?.FileIdentity(child.Path);
                    frame.Add(new(child.Path, Path.GetFileName(child.Path), false,
                        ReadFile(child.Path, item.Attributes, cancellation, identity?.Length)), identity);
                }
                else
                {
                    Snapshot? known = frame.Replaced || history?.RequiresRead(child.Path) == true
                        ? null : scope?.Find(child.Path)?.Complete;
                    if (!comparison && _observe is null && !frame.Replaced) lock (_gate)
                    {
                        EnsureCurrent(revision, cancellation);
                        TryCached(child.Path, out known);
                    }
                    if (!frame.Replaced) known ??= history?.Restore(child.Path, scope);
                    if (known is { IsFolder: true })
                        frame.Add(new(child.Path, Path.GetFileName(child.Path), true, known.Size));
                    else stack.Push(new(child.Path, item.Attributes, scope?.Find(child.Path),
                        scope is not null && stack.Count < _capacity ? 4096 >> Math.Min(5, stack.Count) : 0, history)
                        { Replaced = frame.Replaced });
                }
            }
            throw new InvalidOperationException("Folder traversal has no root result.");
        }
        finally
        {
            foreach (var frame in stack) frame.Enumerator?.Dispose();
        }
    }

    private (FileAttributes Attributes, bool IsFolder, ExplorerSizeIssues? Issue) Inspect(
        string path, FileAttributes? listed, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var attributes = listed ?? 0;
        try
        {
            // 열거의 RecallOnOpen 보호를 최신 속성이 지웠다고 읽기 허가로 낮추지 않는다.
            if (listed is { } original && UnsafeAttributes(original) is { } excluded)
                return (original, (original & FileAttributes.Directory) != 0, excluded);
            attributes = _files.ReadAttributes(path);
            cancellation.ThrowIfCancellationRequested();
            var isFolder = (attributes & FileAttributes.Directory) != 0;
            if (UnsafeAttributes(attributes) is { } issue) return (attributes, isFolder, issue);
            if (listed.HasValue && ((listed.Value ^ attributes) & FileAttributes.Directory) != 0)
                return (attributes, isFolder, new(Changed: 1));
            return (attributes, isFolder, null);
        }
        catch (Exception error) when (IsReadError(error))
        {
            cancellation.ThrowIfCancellationRequested();
            return (attributes, (attributes & FileAttributes.Directory) != 0, IssueFor(error));
        }
    }

    private ExplorerFolderSize ReadFile(string path, FileAttributes attributes, CancellationToken cancellation,
        long? knownLength = null)
    {
        var started = DateTimeOffset.UtcNow;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var bytes = knownLength ?? _files.ReadLength(path);
            var after = Inspect(path, attributes, cancellation);
            if (after.Issue is not null) return Unavailable(after.Issue, started);
            if (after.IsFolder || bytes < 0) return Unavailable(new(Changed: 1), started);
            return new(bytes, ExplorerSizeStatus.Complete, new(), started, DateTimeOffset.UtcNow);
        }
        catch (Exception error) when (IsReadError(error))
        {
            cancellation.ThrowIfCancellationRequested();
            return Unavailable(IssueFor(error), started);
        }
    }

    private static ExplorerSizeIssues? UnsafeAttributes(FileAttributes attributes)
    {
        if (attributes == (FileAttributes)(-1)) return new(Missing: 1);
        if (attributes == 0) return new(MetadataUnavailable: 1);
        if (ExplorerListing.IsCloudPlaceholder(attributes)) return new(CloudPlaceholder: 1);
        if ((attributes & FileAttributes.ReparsePoint) != 0) return new(ReparsePoint: 1);
        return null;
    }

    private static bool IsReadError(Exception error) => error is IOException or UnauthorizedAccessException or
        SecurityException or ArgumentException or NotSupportedException;
    private static ExplorerSizeIssues IssueFor(Exception error) => error switch
    {
        UnauthorizedAccessException or SecurityException => new(AccessDenied: 1),
        FileNotFoundException or DirectoryNotFoundException => new(Missing: 1),
        _ => new(MetadataUnavailable: 1),
    };
    private static ExplorerFolderSize Unavailable(ExplorerSizeIssues issues, DateTimeOffset? started = null) =>
        new(0, ExplorerSizeStatus.Unavailable, issues, started ?? DateTimeOffset.UtcNow, DateTimeOffset.UtcNow);
    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    private void EnsureCurrent(long revision, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (_disposed || revision != _revision) throw new OperationCanceledException();
    }

    private bool TryCached(string path, out Snapshot? value)
    {
        if (_cache.TryGetValue(path, out var entry))
        {
            _recent.Remove(entry.Node);
            _recent.AddLast(entry.Node);
            value = entry.Value;
            return true;
        }
        value = null;
        return false;
    }

    private void Put(string path, Snapshot value)
    {
        if (_cache.Remove(path, out var old)) _recent.Remove(old.Node);
        _cache.Add(path, (value, _recent.AddLast(path)));
        while (_cache.Count > _capacity && _recent.First is { } first)
        {
            _cache.Remove(first.Value);
            _recent.RemoveFirst();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            ++_revision;
            foreach (var pending in _pending.Values)
            {
                pending.Cancellation.Cancel();
                pending.Completion.TrySetCanceled();
            }
            _pending.Clear();
            _cache.Clear();
            _recent.Clear();
            _noticeTimer?.Dispose();
            _worker?.Post(ForgetBranches);
            _worker?.Dispose();
            Changed = null;
            SubtreesChanged = null;
        }
    }

    private sealed class Frame(string path, FileAttributes attributes, Branch? previous, int limit,
        History? history = null)
    {
        public readonly string Path = path;
        public readonly FileAttributes Attributes = attributes;
        public readonly Branch? Previous = previous;
        public Dictionary<string, ExplorerSizedItem>? Members;
        public List<DiskItem>? Saved;
        public IEnumerator<ExplorerSizeEntry>? Enumerator;
        public bool Enumerated, Replaced;
        public DateTimeOffset Started => _started;
        public ExplorerSizeIssues Issues = new();
        private long _bytes;
        private DateTimeOffset _started = DateTimeOffset.UtcNow;
        private readonly List<ExplorerSizedItem> _largest = [];

        public void Add(ExplorerSizedItem item, ExplorerSizeIdentity? identity = null)
        {
            history?.Append(ref Saved, Path, item, identity);
            // 저장 실패나 퇴출로 다음 요청에 링크 정보가 없어도 별칭의 옛 크기는 남기지 않는다.
            // 파일이 먼저 많이 열거되어도 하위 폴더 요약을 남길 여유를 둔다.
            if (limit > 0 && item.Size.Status == ExplorerSizeStatus.Complete &&
                history?.HasLinks(item.IsFolder ? item.Path : Path) != true &&
                (Members?.Count ?? 0) < (item.IsFolder ? limit : limit / 2))
            {
                Members ??= new(StringComparer.OrdinalIgnoreCase);
                Members[item.Path] = item;
            }
            Issues = Issues.Add(item.Size.Issues);
            if (item.Size.StartedUtc < _started) _started = item.Size.StartedUtc;
            if (item.Size.Status == ExplorerSizeStatus.Unavailable) return;
            if (_bytes > long.MaxValue - item.Size.Bytes)
            {
                _bytes = long.MaxValue;
                Issues = Issues.Add(new(Overflow: 1));
            }
            else _bytes += item.Size.Bytes;
            Rank(_largest, item);
        }

        public static void Rank(List<ExplorerSizedItem> largest, ExplorerSizedItem item)
        {
            var at = largest.FindIndex(other => Compare(item, other) < 0);
            if (at < 0) at = largest.Count;
            if (at >= MaximumItems) return;
            largest.Insert(at, item);
            if (largest.Count > MaximumItems) largest.RemoveAt(MaximumItems);
        }

        private static int Compare(ExplorerSizedItem a, ExplorerSizedItem b)
        {
            var bytes = b.Size.Bytes.CompareTo(a.Size.Bytes);
            if (bytes != 0) return bytes;
            var name = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            return name != 0 ? name : StringComparer.Ordinal.Compare(a.Path, b.Path);
        }

        public Snapshot Result() => new(true,
            new(_bytes, !Enumerated ? ExplorerSizeStatus.Unavailable :
                Issues.Total > 0 ? ExplorerSizeStatus.Partial : ExplorerSizeStatus.Complete,
                Issues, _started, DateTimeOffset.UtcNow), _largest.ToArray());
    }
}

internal sealed record ExplorerSizeEntry(string Path, FileAttributes Attributes, long? Length = null);
internal interface IExplorerSizeFileSystem
{
    FileAttributes ReadAttributes(string path);
    long ReadLength(string path);
    IEnumerable<ExplorerSizeEntry> Enumerate(string folder);
}

internal sealed class ExplorerSizeFileSystem : IExplorerSizeFileSystem
{
    public FileAttributes ReadAttributes(string path) => File.GetAttributes(path);
    public long ReadLength(string path) => new FileInfo(path).Length;
    public IEnumerable<ExplorerSizeEntry> Enumerate(string folder)
    {
        var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false,
            RecurseSubdirectories = false, ReturnSpecialDirectories = false };
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos("*", options))
            yield return new(entry.FullName, entry.Attributes,
                entry is FileInfo file && !ExplorerListing.IsCloudPlaceholder(entry.Attributes) &&
                (entry.Attributes & FileAttributes.ReparsePoint) == 0 ? file.Length : null);
    }
}
