using KOTU.Core.Threading;

namespace KOTU.Core.Routing;

public sealed partial class ExplorerFolderSizeService
{
    internal const int MaximumScopes = 32;
    private readonly OpenSizeWatch? _observe;
    // 감시 생성·폐기와 아래 두 LRU는 전용 워커에만 속한다. 감시별로 한도를 곱하지 않는다.
    private readonly LinkedList<SizeScope> _scopes = new();
    private readonly Dictionary<string, Branch> _branches = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _branchOrder = new();
    private int _memberCount;
    private const int MaximumMembers = 65536;

    private static bool Within(string path, string folder) =>
        path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) &&
        (path.Length == folder.Length || Path.EndsInDirectorySeparator(folder) ||
         path[folder.Length] == Path.DirectorySeparatorChar);

    private sealed class Branch(LinkedListNode<string> node, Snapshot? complete,
        Dictionary<string, ExplorerSizedItem>? members, bool requested)
    {
        public readonly LinkedListNode<string> Node = node;
        public Snapshot? Complete = complete;
        public Dictionary<string, ExplorerSizedItem>? Members = members;
        public readonly bool Requested = requested;
        public Guid SavedTree;
        public long SavedRevision;
    }

    private SizeScope? PrepareWatch(string path, string? display, long refreshUntil, CancellationToken cancellation)
    {
        if (_observe is not { } observe) return null;
        var existing = _scopes.FirstOrDefault(watch => Within(path, watch.Root));
        if (existing is not null)
        {
            existing.DrainPendingWrites(refreshUntil);
            _scopes.Remove(existing);
            if (!existing.Lost)
            {
                _scopes.AddLast(existing);
                return existing;
            }
            existing.Dispose();
        }

        // 같은 목록의 수십 행이 감시 슬롯을 차례로 밀어내지 않게 부모 범위를 공유한다.
        // 볼륨 전체는 감시하지 않는다. 화면 밖의 형제는 알림만 받고 계산을 시작하지 않는다.
        var root = path;
        if (display is not null && Path.GetDirectoryName(path) is { } parent &&
            string.Equals(parent, Path.TrimEndingDirectorySeparator(display), StringComparison.OrdinalIgnoreCase) &&
            Path.GetDirectoryName(parent) is not null &&
            Inspect(parent, null, cancellation) is { IsFolder: true, Issue: null })
            root = parent;
        var scope = new SizeScope(this, root);
        try { scope.Handle = observe(root, scope.Change); }
        catch (Exception error) when (IsReadError(error) || error is InvalidOperationException or
            System.ComponentModel.Win32Exception) { /* 감시 실패 시 이번 요청만 직접 계산한다. */ }
        if (scope.Handle is null || scope.Lost)
        {
            scope.DisposeHandle();
            return null;
        }
        // 자신보다 넓은 감시로 교체할 때도 옛 알림의 도착 순서를 추측하지 않는다.
        foreach (var child in _scopes.Where(item => Within(item.Root, root)).ToArray())
        {
            _scopes.Remove(child);
            child.Dispose();
        }
        if (_scopes.Count == MaximumScopes)
        {
            _scopes.First!.Value.Dispose();
            _scopes.RemoveFirst();
        }
        _scopes.AddLast(scope);
        return scope;
    }

    private void ForgetBranches()
    {
        foreach (var scope in _scopes) scope.DisposeHandle();
        _scopes.Clear();
        _branches.Clear();
        _branchOrder.Clear();
        _memberCount = 0;
    }

    private void ForgetBranch(string key)
    {
        if (!_branches.Remove(key, out var old)) return;
        _memberCount -= old.Members?.Count ?? 0;
        _branchOrder.Remove(old.Node);
    }

    private void ForgetSubtree(string path)
    {
        foreach (var key in _branches.Keys.Where(key => Within(key, path)).ToArray())
            ForgetBranch(key);
    }

    private sealed class SizeScope(ExplorerFolderSizeService owner, string root) : IDisposable
    {
        public readonly string Root = root;
        public IDisposable? Handle;
        private readonly object _sync = new();
        private readonly Dictionary<string, bool> _dirty = new(StringComparer.OrdinalIgnoreCase);
        // 동일 핸들의 연속 쓰기는 저널에서 병합될 수 있다. 이미 감시 이벤트가 있었던 경로는
        // 메모리 LRU에서 빠지더라도 이 감시 수명 동안 오래된 디스크 값으로 대체하지 않는다.
        private readonly Dictionary<string, (long Revision, long Structural)> _touched =
            new(StringComparer.OrdinalIgnoreCase);
        private long _revision;
        private (string Path, Guid Tree, long Revision)? _lastComparison;
        public void SavedComparison(string path, Guid tree) => _lastComparison = (path, tree, _revision);
        private bool _touchedOverflow;
        public bool CanRestore(string path) => !_touchedOverflow && !Lost &&
            !_touched.Keys.Any(item => Within(item, path) || Within(path, item));

        // 감시 범위를 여러 행이 공유하므로 한 행의 저장이 다른 행의 통지를 소비하면 안 된다.
        // 다른 창이 파일을 교체했거나 저장·감시에 공백이 생긴 경우 이전 기준을 사용하지 않는다.
        public void Saved(string path, Guid tree)
        {
            if (!owner._branches.TryGetValue(path, out var branch)) return;
            branch.SavedTree = tree;
            branch.SavedRevision = _revision;
        }

        public bool ChangesSince(string path, Guid tree, bool includeSiblings, Action<string, bool> notice)
        {
            if (tree == Guid.Empty || _touchedOverflow || Lost) return false;
            // 비교만 실행한 경우에도 마지막 저장 이후의 통지를 잇되 화면 LRU는 만들지 않는다.
            long saved;
            if (_lastComparison is { } compared && compared.Tree == tree &&
                string.Equals(compared.Path, path, StringComparison.OrdinalIgnoreCase)) saved = compared.Revision;
            else if (owner._branches.TryGetValue(path, out var branch) && branch.SavedTree == tree)
                saved = branch.SavedRevision;
            else return false;
            foreach (var (key, value) in _touched)
            {
                if (value.Revision <= saved || !includeSiblings && !Within(key, path)) continue;
                notice(key, value.Structural > saved);
            }
            return true;
        }

        private bool _lost, _disposed;
        public bool Lost { get { lock (_sync) return _lost; } }
        public bool HasChanges(string path)
        {
            lock (_sync) return _lost || _dirty.Any(pair =>
                Within(pair.Key, path) || (pair.Value && Within(path, pair.Key)));
        }

        public void DrainPendingWrites(long until)
        {
            // 쓰기 직후 명시 Refresh의 비동기 OS 통지를 워커에서 한 차례 모은다.
            // 시간 창은 모든 행이 공유하며 늦게 온 통지도 별도 UI 갱신 경로를 거친다.
            lock (_sync)
            {
                var left = until - Environment.TickCount64;
                if (!_lost && _dirty.Count == 0 && left > 0)
                    Monitor.Wait(_sync, (int)Math.Min(50, left));
            }
        }

        public void Change(string? path, bool structural)
        {
            lock (_sync)
            {
                if (_disposed || _lost) return;
                if (path is null || !Within(path, Root) || _dirty.Count >= WatchChanges.PathLimit)
                {
                    _dirty.Clear();
                    _lost = true;
                    path = Root;
                    structural = true;
                }
                else _dirty[path] = structural || _dirty.GetValueOrDefault(path);
                Monitor.Pulse(_sync);
            }
            owner.QueueNotice(path, structural);
        }

        public void ApplyChanges()
        {
            KeyValuePair<string, bool>[] changes;
            lock (_sync)
            {
                if (_lost) { owner.ForgetSubtree(Root); return; }
                changes = _dirty.ToArray();
                _dirty.Clear();
            }
            foreach (var (path, structural) in changes)
            {
                if (_touched.Count < WatchChanges.PathLimit || _touched.ContainsKey(path))
                {
                    ++_revision;
                    _touched[path] = (_revision, structural ? _revision : _touched.GetValueOrDefault(path).Structural);
                }
                else _touchedOverflow = true;
                // 생성·삭제·이동만 같은 이름의 자손까지 제거한다. 하위 쓰기에 딸린 디렉터리
                // LastWrite 알림은 해당 폴더를 다시 확인하되 그대로인 자식의 집계를 유지한다.
                if (structural) owner.ForgetSubtree(path);
                else if (owner._branches.TryGetValue(path, out var self)) self.Complete = null;
                var child = path;
                while (!string.Equals(child, Root, StringComparison.OrdinalIgnoreCase) &&
                    Path.GetDirectoryName(child) is { } parent)
                {
                    if (owner._branches.TryGetValue(parent, out var branch))
                    {
                        branch.Complete = null;
                        if (branch.Members?.Remove(child) == true) --owner._memberCount;
                    }
                    child = parent;
                }
            }
        }

        public Branch? Find(string path)
        {
            if (!owner._branches.TryGetValue(path, out var branch)) return null;
            owner._branchOrder.Remove(branch.Node);
            owner._branchOrder.AddLast(branch.Node);
            return branch;
        }

        public void Remember(string path, Snapshot value, Dictionary<string, ExplorerSizedItem>? members,
            bool requested, bool linked = false)
        {
            owner.ForgetBranch(path);
            // 부분 결과 자체는 확정값으로 재사용하지 않는다. 온전한 형제만 남긴다.
            owner._branches.Add(path, new(owner._branchOrder.AddLast(path),
                !linked && value.Size.Status == ExplorerSizeStatus.Complete ? value : null, members, requested));
            owner._memberCount += members?.Count ?? 0;
            if (owner._branches.Count > owner._capacity)
            {
                // 다른 행의 깊은 하위 계산 하나가 이미 보인 행들을 전부 밀어내지 않게 한다.
                var evict = owner._branchOrder.FirstOrDefault(key => !owner._branches[key].Requested);
                owner.ForgetBranch(evict ?? owner._branchOrder.First!.Value);
            }
            if (owner._memberCount > MaximumMembers)
            {
                foreach (var key in owner._branchOrder)
                {
                    if (owner._branches[key] is not { Members: { } children } branch) continue;
                    owner._memberCount -= children.Count;
                    branch.Members = null;
                    if (owner._memberCount <= MaximumMembers) break;
                }
            }
        }

        public void DisposeHandle()
        {
            lock (_sync) _disposed = true;
            Handle?.Dispose();
        }

        public void Dispose()
        {
            DisposeHandle();
            owner.ForgetSubtree(Root);
        }
    }

    private Func<Action, bool>? _enqueue;
    private Timer? _noticeTimer;
    private bool _noticeQueued;
    private readonly Dictionary<string, bool> _notices = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _completedNotices = new(StringComparer.OrdinalIgnoreCase);
    private bool _noticeOverflow;

    /// <summary>소유 디스패처에서만 알린다. 전달된 조건은 변경된 폴더 요청만 고른다.</summary>
    public event Action<Func<string, bool>>? SubtreesChanged;

    internal void AttachDispatcher(Func<Action, bool> enqueue)
    {
        lock (_gate) _enqueue = enqueue;
    }

    private void QueueNotice(string path, bool structural)
    {
        lock (_gate)
        {
            if (_disposed || _enqueue is null) return;
            if (_notices.Count < 256) _notices[path] = structural || _notices.GetValueOrDefault(path);
            else _noticeOverflow = true;
            ScheduleNotice();
        }
    }

    // _gate 안에서만 예약한다. 완료 알림은 해당 요청 경로에 한정해 조상의 재요청을 반복하지 않는다.
    private void QueueCompletedNotice(string path)
    {
        if (_completedNotices.Count < 256) _completedNotices.Add(path);
        else _noticeOverflow = true;
        ScheduleNotice();
    }

    private void ScheduleNotice()
    {
        if (_noticeQueued) return;
        _noticeQueued = true;
        // 첫 통지에서 한 번만 예약한다. 계속 쓰는 파일이 다른 폴더의 갱신을 미루지 않는다.
        _noticeTimer ??= new Timer(_ => DispatchNotice());
        _noticeTimer.Change(300, Timeout.Infinite);
    }

    private void DispatchNotice()
    {
        lock (_gate) if (_disposed) return;
        if (!_enqueue!(ApplyNotice))
            lock (_gate) _noticeQueued = false;
    }

    private void ApplyNotice()
    {
        KeyValuePair<string, bool>[] paths;
        HashSet<string> completed;
        var deferred = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool all;
        lock (_gate)
        {
            if (_disposed) return;
            _noticeQueued = false;
            paths = _notices.ToArray();
            _notices.Clear();
            completed = new(_completedNotices, StringComparer.OrdinalIgnoreCase);
            _completedNotices.Clear();
            all = _noticeOverflow;
            _noticeOverflow = false;
            if (!all && paths.Length == 0 && completed.Count == 0) return;
            foreach (var key in _cache.Keys.Where(Affected).ToArray())
                if (_cache.Remove(key, out var old)) _recent.Remove(old.Node);
            foreach (var pending in _pending.Values)
            {
                if (!Affected(pending.Path)) continue;
                // 쓰기가 통지 주기보다 빠른 큰 폴더도 최초 집계와 부분 결과까지 도달해야 한다.
                pending.NotifyAfterCompletion = true;
                deferred.Add(pending.Path);
            }
        }
        SubtreesChanged?.Invoke(path => !deferred.Contains(path) && Affected(path));

        bool Affected(string path) => all || completed.Contains(path) || paths.Any(pair =>
            Within(pair.Key, path) || (pair.Value && Within(path, pair.Key)));
    }
}
