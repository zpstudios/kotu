namespace KOTU.Core.Routing;

public sealed partial class ExplorerFolderSizeService
{
    private readonly DiskStore? _store;
    private volatile ExplorerSizeReuse? _lastReuse;
    public ExplorerSizeReuse? LastReuse => _lastReuse;

    private sealed class ScanCounts
    {
        public int Enumerated, Lengths, Reused;
    }

    // 화면 LRU와 별개로 한 요청의 하위 디렉터리를 빠짐없이 묶는다. 이름은 보호된 파일 안에만 둔다.
    private sealed record DiskItem(string Name, bool Folder, long Bytes, ulong Id, bool MultipleLinks);
    private sealed record DiskFolder(ulong Id, Snapshot Value, List<DiskItem> Items);
    private sealed record DiskTree(int Version, uint Volume, ulong RootId, ExplorerSizeCursor? Cursor,
        Dictionary<string, DiskFolder> Folders, Guid Generation = default);

    private sealed class History(DiskStore store, ExplorerFolderSizeService owner, string root, string filename,
        ExplorerSizeIdentity identity, ScanCounts counts)
    {
        private readonly Dictionary<string, DiskFolder> _folders = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dirty = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _linked = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<ulong> _linkIds = [];
        private readonly HashSet<string> _changedFiles = new(StringComparer.OrdinalIgnoreCase);
        private ExplorerSizeCursor? _cursor;
        private bool _abandon, _allowRestore, _keepFile, _journal;
        private int _patched;
        private int _entries, _characters;
        private Dictionary<string, DiskItem>? _direct;
        private string? _directPath;
        public string Mode { get; private set; } = "Cold";
        public Guid Generation { get; private set; }

        public void Prepare(SizeScope? scope, bool cold, CancellationToken cancellation)
        {
            // 감시 연결 → 저널 상한 확보 → 복원/순회. 새 기준점을 계산 뒤로 옮기면 중간 변경이 샌다.
            _allowRestore = cold;
            _cursor = store.Platform.Query(root);
            var tree = store.Load(filename);
            if (tree is null || !Import(tree, cancellation)) return;
            if (_cursor is { } current && tree.Cursor is { } prior && prior.JournalId == current.JournalId &&
                prior.Next >= current.First && prior.Next <= current.Next &&
                store.Platform.ReadChanges(root, prior, current, cancellation) is { } affected)
            {
                Mode = cold ? "Journal" : "Live";
                Generation = tree.Generation;
                _keepFile = Generation != Guid.Empty && current.Next - prior.Next < 1024 * 1024;
                PrepareJournal(scope, cold, affected, cancellation);
                return;
            }
            if (!cold)
            {
                // 실행 중에는 연결된 메모리 감시를 이용한다. 저널 공백을 잇는 기준점은 발행하지 않는다.
                Mode = "Live";
                _cursor = null;
                return;
            }
            Mode = "Metadata";
            _keepFile = _cursor is null;
            ValidateMetadata(cancellation);
        }

        private void PrepareJournal(SizeScope? scope, bool cold, IReadOnlyList<ExplorerSizeChange> changes,
            CancellationToken cancellation)
        {
            var ids = new HashSet<ulong>();
            var structural = new HashSet<ulong>();
            var parents = new HashSet<ulong>();
            var writes = new HashSet<(ulong Parent, ulong Id)>();
            foreach (var change in changes)
            {
                cancellation.ThrowIfCancellationRequested();
                ids.Add(change.Id);
                if (change.DataOnly && change.Id != 0) writes.Add((change.Parent, change.Id));
                else
                {
                    structural.Add(change.Id);
                    parents.Add(change.Parent);
                }
            }
            // 같은 핸들의 연속 쓰기는 USN에서 병합될 수 있다. 마지막 저장과 감시 이력이
            // 일치하면 통지된 이름을 먼저 ID로 바꿔 다른 폴더에 있는 별칭까지 함께 찾는다.
            bool dataOnly = true, checkLinks = _linkIds.Contains(0);
            bool continuous = cold || scope?.ChangesSince(root, Generation, HasLinks(root), Notice) == true;
            if (checkLinks) ids.UnionWith(_linkIds);
            foreach (var (path, folder) in _folders)
            {
                cancellation.ThrowIfCancellationRequested();
                if (ids.Contains(folder.Id) || parents.Contains(folder.Id))
                {
                    dataOnly = false;
                    DirtyAncestors(path);
                }
                foreach (var item in folder.Items)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (item.Folder || item.Id != 0 && !ids.Contains(item.Id)) continue;
                    if (_linkIds.Contains(item.Id) || structural.Contains(item.Id)) dataOnly = false;
                    writes.Remove((folder.Id, item.Id));
                    DirtyAncestors(path);
                    _changedFiles.Add(Path.Combine(path, item.Name));
                }
            }
            // 저장되지 않은 이름·부모 조합은 파일 추가나 이동일 수 있어 목록에서 확인한다.
            if (writes.Count > 0)
            {
                var unknown = writes.Select(write => write.Parent).ToHashSet();
                foreach (var (path, folder) in _folders)
                    if (unknown.Contains(folder.Id))
                    {
                        DirtyAncestors(path);
                        dataOnly = false;
                    }
            }

            if (!continuous) return;
            _journal = _allowRestore = true;
            if (dataOnly && _changedFiles.Count > 0) TryPatch(cancellation);

            void Notice(string path, bool replaced)
            {
                if (!Within(path, root))
                {
                    // 같은 감시 범위의 다른 행에서 쓴 이름은 이 파일에 없을 수 있다.
                    checkLinks = true;
                    return;
                }
                if (_folders.ContainsKey(path))
                {
                    DirtyAncestors(path);
                    if (replaced && HasLinks(path)) checkLinks = true;
                    if (replaced) dataOnly = false;
                }
                else if (Path.GetDirectoryName(path) is { } parent)
                {
                    DirtyAncestors(parent);
                    _changedFiles.Add(path);
                    if (DirectFile(path, out var old) && old.Id != 0) ids.Add(old.Id);
                    else checkLinks = true;
                    if (replaced) dataOnly = false;
                }
            }
        }

        // 상위 경로부터 경계·ID를 대조하고, 파일 검증을 모두 마친 뒤 자식부터 차액을 올린다.
        // 한 항목이라도 불명확하면 갱신 전 요약과 무효화 범위를 그대로 두고 일반 순회한다.
        private void TryPatch(CancellationToken cancellation)
        {
            var order = _dirty.OrderBy(path => path.Length).ToArray();
            var lengths = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var path in order)
            {
                if (!_folders.ContainsKey(path) ||
                    owner.Inspect(path, null, cancellation) is not { IsFolder: true, Issue: null } ||
                    !SameDirectory(path)) return;
            }
            foreach (var path in _changedFiles)
            {
                if (!DirectFile(path, out var old) ||
                    owner.Inspect(path, null, cancellation) is not { IsFolder: false, Issue: null }) return;
                ++counts.Lengths;
                if (FileIdentity(path) is not { MultipleLinks: false, Length: >= 0, Id: > 0 } file ||
                    old.Id != file.Id) return;
                lengths.Add(path, file.Length);
            }
            var updates = new Dictionary<string, DiskFolder>(StringComparer.OrdinalIgnoreCase);
            for (var i = order.Length - 1; i >= 0; --i)
            {
                cancellation.ThrowIfCancellationRequested();
                var path = order[i];
                var folder = _folders[path];
                var items = new List<DiskItem>(folder.Items);
                var largest = folder.Value.Largest.ToList();
                bool changed = false, refill = false;
                long remaining = folder.Value.Size.Bytes, added = 0;
                var now = DateTimeOffset.UtcNow;
                for (var index = 0; index < items.Count; ++index)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var item = items[index];
                    var child = Path.Combine(path, item.Name);
                    if (!lengths.TryGetValue(child, out var bytes)) continue;
                    changed = true;
                    remaining -= item.Bytes;
                    if (bytes > long.MaxValue - added) return;
                    added += bytes;
                    items[index] = item with { Bytes = bytes };
                    if (largest.RemoveAll(entry => entry.Name == item.Name) > 0 && bytes < item.Bytes)
                        refill = true;
                    var size = item.Folder ? updates[child].Value.Size :
                        folder.Value.Size with { Bytes = bytes, StartedUtc = now, CompletedUtc = now };
                    Frame.Rank(largest, new(child, item.Name, item.Folder, size));
                }
                if (!changed || added > long.MaxValue - remaining) return;
                // 순위에 있던 항목이 작아지면 저장된 11위 이하 후보도 파일 접근 없이 살펴본다.
                if (refill)
                {
                    largest.Clear();
                    foreach (var item in items)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (largest.Count == MaximumItems && largest[^1].Size.Bytes > item.Bytes) continue;
                        var child = Path.Combine(path, item.Name);
                        var size = item.Folder ? (updates.GetValueOrDefault(child) ?? _folders[child]).Value.Size :
                            folder.Value.Size with { Bytes = item.Bytes, CompletedUtc = now };
                        Frame.Rank(largest, new(child, item.Name, item.Folder, size));
                    }
                }
                var total = folder.Value.Size with { Bytes = remaining + added, CompletedUtc = now };
                updates.Add(path, new(folder.Id, new(true, total, largest), items));
                lengths[path] = total.Bytes;
            }
            foreach (var (path, updated) in updates)
            {
                _folders[path] = updated;
                owner.ForgetBranch(path);
            }
            _patched = updates.Count;
            _dirty.Clear();
            _direct = null;
            _directPath = null;
            _keepFile = false;
        }

        public bool Replaced(string path) => _folders.ContainsKey(path) && !SameDirectory(path);

        private bool SameDirectory(string path)
        {
            try
            {
                return _folders.TryGetValue(path, out var previous) &&
                    store.Platform.Identify(path, true) is { } current &&
                    current.Volume == identity.Volume && current.Id == previous.Id;
            }
            catch (Exception error) when (IsReadError(error)) { return false; }
        }

        private bool DirectFile(string path, out DiskItem item)
        {
            if (Path.GetDirectoryName(path) is { } parent && _folders.TryGetValue(parent, out var previous))
            {
                if (_directPath != parent)
                {
                    _direct = previous.Items.ToDictionary(entry => entry.Name, StringComparer.Ordinal);
                    _directPath = parent;
                }
                if (_direct!.TryGetValue(Path.GetFileName(path), out var found) && !found.Folder)
                {
                    item = found;
                    return true;
                }
            }
            item = null!;
            return false;
        }

        private bool Import(DiskTree tree, CancellationToken cancellation)
        {
            if (tree is not { Version: 1, Folders: not null } ||
                tree.Volume != identity.Volume || tree.RootId != identity.Id ||
                !tree.Folders.ContainsKey(root) || tree.Folders.Count > DiskStore.FolderLimit) return false;
            foreach (var (path, folder) in tree.Folders)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!Within(path, root) || folder is not { Id: > 0, Value.Size.Status: ExplorerSizeStatus.Complete,
                        Value.IsFolder: true, Value.Largest: not null, Items: not null } ||
                    !_folders.TryAdd(path, folder))
                    throw new InvalidDataException();
            }
            ValidateTree(cancellation);
            return true;
        }

        public ExplorerSizeComparison Compare(Snapshot current, bool reset, SizeScope? scope, Func<bool> stable,
            CancellationToken cancellation)
        {
            if (_abandon || !SameDirectory(root) || Reachable(current, cancellation) is not { } folders)
                return new(ExplorerComparisonState.NoSnapshot, current.Size);
            // 갱신되는 목록과 비교 기준은 같은 보호·퇴출 한도를 쓰되 서로 덮지 않는다.
            var baseline = DiskStore.CacheFile(Path.GetDirectoryName(filename)!, "baseline\0" + root);
            var size = current.Size with { CompletedUtc = DateTimeOffset.UtcNow };
            folders[root] = folders[root] with { Value = current with { Size = size } };
            var snapshot = new DiskTree(1, identity.Volume, identity.Id, null, folders);
            var check = new History(store, owner, root, baseline, identity, counts);
            if (!check.Import(snapshot, cancellation)) return new(ExplorerComparisonState.NoSnapshot, size);
            var prior = new History(store, owner, root, baseline, identity, counts);
            var compare = !reset && store.Load(baseline) is { } tree && prior.Import(tree, cancellation);
            // 기준과 별도로 이번 순회 전의 저널 지점을 최신 계산에 함께 저장한다.
            // 비교만 반복해도 다음 계산은 이 지점 이후에 바뀐 파일만 확인할 수 있다.
            if (_keepFile && _allowRestore && _folders[root].Value == current)
                scope?.SavedComparison(root, Generation);
            else
            {
                var latest = snapshot with { Cursor = _cursor, Generation = Guid.NewGuid() };
                if (store.Save(filename, latest, cancellation, stable))
                    scope?.SavedComparison(root, latest.Generation);
            }
            if (compare) return CompareFiles(root, prior._folders, folders, cancellation);
            return new(store.Save(baseline, snapshot, cancellation, stable) ? ExplorerComparisonState.BaselineSaved :
                ExplorerComparisonState.SaveFailed, size);
        }

        private void ValidateTree(CancellationToken cancellation)
        {
            int count = 0, directories = 0;
            var fileOwners = new Dictionary<ulong, string>();
            foreach (var (path, folder) in _folders)
            {
                cancellation.ThrowIfCancellationRequested();
                long total = 0;
                var names = new Dictionary<string, DiskItem>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in folder.Items)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (++count > DiskStore.EntryLimit || item is null || string.IsNullOrEmpty(item.Name) ||
                        item.Name is "." or ".." || item.Name.Contains(':') || Path.GetFileName(item.Name) != item.Name ||
                        !names.TryAdd(item.Name, item) || item.Bytes < 0 || item.Bytes > long.MaxValue - total ||
                        item.Folder && (!_folders.TryGetValue(Path.Combine(path, item.Name), out var child) ||
                            child.Id != item.Id || child.Value.Size.Bytes != item.Bytes))
                        throw new InvalidDataException();
                    if (item.Folder) ++directories;
                    else
                    {
                        if (item.MultipleLinks || item.Id == 0)
                        {
                            _linkIds.Add(item.Id);
                            MarkLinked(path);
                        }
                        if (item.Id != 0 && !fileOwners.TryAdd(item.Id, path))
                        {
                            _linkIds.Add(item.Id);
                            MarkLinked(fileOwners[item.Id]);
                            MarkLinked(path);
                        }
                    }
                    total += item.Bytes;
                }
                if (total != folder.Value.Size.Bytes || folder.Value.Largest.Count != Math.Min(MaximumItems, names.Count) ||
                    folder.Value.Largest.Any(item => item is null || item.Size is null ||
                        !names.TryGetValue(item.Name, out var match) || match.Name != item.Name ||
                        match.Folder != item.IsFolder || match.Bytes != item.Size.Bytes ||
                        Path.Combine(path, item.Name) != item.Path))
                    throw new InvalidDataException();
            }
            if (directories != _folders.Count - 1 || _folders[root].Id != identity.Id)
                throw new InvalidDataException();
        }

        // 이름 하나에만 쓰기 알림이 와도 동일 파일을 가리키는 다른 이름과 그 조상을 다시 본다.
        private void MarkLinked(string path)
        {
            while (_linked.Add(path) && !string.Equals(path, root, StringComparison.OrdinalIgnoreCase) &&
                Path.GetDirectoryName(path) is { } parent)
                path = parent;
        }

        public bool HasLinks(string path) => _linked.Contains(path);
        public bool RequiresRead(string path) => HasLinks(path) || _dirty.Contains(path);
        public bool RequiresRead(string parent, ExplorerSizedItem item) =>
            item.IsFolder ? RequiresRead(item.Path) : _journal || HasLinks(parent) || _changedFiles.Contains(item.Path);

        // 구조 변경 시에도 원래 이름과 파일 ID가 저널에서 흔들리지 않은 직계 파일은 다시 열지 않는다.
        // 변경된 별칭은 위에서 ID별로 제외했다. ID가 없거나 목록의 길이가 다른 항목은 직접 확인한다.
        public ExplorerSizeIdentity? UnchangedFile(ExplorerSizeEntry entry)
        {
            if (!_journal || _changedFiles.Contains(entry.Path) || !DirectFile(entry.Path, out var old) ||
                old.Id == 0 || entry.Length is { } listed && listed != old.Bytes)
                return null;
            return new(identity.Volume, old.Id, old.Bytes, old.MultipleLinks);
        }

        public void Retry()
        {
            // 첫 시도의 직계 요약과 최초 USN은 유지한다. 감시가 무효화한 경로를 디스크에서 다시
            // 덮지 않고 두 번째 순회로 대체한 뒤, 안정된 전체 결과만 한 번 저장한다.
            _journal = _allowRestore = _keepFile = false;
            _entries = _characters = 0;
            _direct = null;
            _directPath = null;
            if (_abandon && _folders.Count < DiskStore.FolderLimit)
            {
                owner.ForgetSubtree(root);
                _folders.Clear();
                _dirty.Clear();
                _abandon = false;
            }
        }

        private void DirtyAncestors(string path)
        {
            while (_dirty.Add(path) && !string.Equals(path, root, StringComparison.OrdinalIgnoreCase) &&
                Path.GetDirectoryName(path) is { } parent)
                path = parent;
        }

        // 저널이 사라지거나 회전한 경우에도 폴더 수정 시각으로 깊은 변경을 추측하지 않는다.
        // 이전 경로를 직접 따라가지 않고 현재 열거에서 통과한 디렉터리에만 들어간다.
        private void ValidateMetadata(CancellationToken cancellation)
        {
            var stack = new Stack<string>();
            stack.Push(root);
            var verified = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (stack.TryPop(out var path))
            {
                cancellation.ThrowIfCancellationRequested();
                if (!_folders.TryGetValue(path, out var prior)) continue;
                try
                {
                    if (owner.Inspect(path, null, cancellation) is not { IsFolder: true, Issue: null } ||
                        store.Platform.Identify(path, true) is not { } found ||
                        found.Volume != identity.Volume || found.Id != prior.Id) continue;
                    var expected = prior.Items.ToDictionary(item => item.Name, StringComparer.Ordinal);
                    bool same = true;
                    ++counts.Enumerated;
                    foreach (var child in owner._files.Enumerate(path))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        bool directory = (child.Attributes & FileAttributes.Directory) != 0;
                        if (UnsafeAttributes(child.Attributes) is not null ||
                            !expected.Remove(Path.GetFileName(child.Path), out var saved) || saved.Folder != directory)
                        {
                            same = false;
                            continue;
                        }
                        if (directory) stack.Push(child.Path);
                        else if (saved.MultipleLinks || child.Length != saved.Bytes) same = false;
                        else if (_cursor is not null)
                        {
                            // 새 저널의 첫 기준점에서는 파일 교체·새 하드 링크의 ID도 검증한다.
                            ++counts.Lengths;
                            if (FileIdentity(child.Path) is not { } file ||
                                file.Id != saved.Id || file.Length != saved.Bytes) same = false;
                        }
                    }
                    if (same && expected.Count == 0) verified.Add(path);
                }
                catch (Exception e) when (IsReadError(e)) { /* 아래 일반 순회에서 누락 사유를 수집한다. */ }
            }
            foreach (var path in _folders.Keys)
                if (!verified.Contains(path)) DirtyAncestors(path);
        }

        public Snapshot? Restore(string path, SizeScope? scope)
        {
            if (!_allowRestore || (!_journal && Mode != "Metadata") || _dirty.Contains(path) ||
                !_folders.TryGetValue(path, out var folder)) return null;
            if (!SameDirectory(path)) return null;

            counts.Reused += string.Equals(root, path, StringComparison.OrdinalIgnoreCase) ? _folders.Count - _patched : 1;
            if (scope is not null) RestoreBranches(path, scope);
            return folder.Value;
        }

        private void RestoreBranches(string path, SizeScope scope)
        {
            // 루트만 채우면 첫 실시간 변경 때 중간 디렉터리 아래의 형제를 다시 열거하게 된다.
            // 얕은 요약부터 우선 채우고 기존 전역 LRU와 직계 항목 상한을 그대로 지킨다.
            var pending = new Queue<(string Path, int Depth)>();
            pending.Enqueue((path, 0));
            int remaining = owner._capacity, budget = MaximumMembers;
            while (budget > 0 && pending.TryDequeue(out var current))
            {
                --remaining;
                var folder = _folders[current.Path];
                var limit = 4096 >> Math.Min(5, current.Depth);
                var members = new Dictionary<string, ExplorerSizedItem>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in folder.Items)
                {
                    if (budget == 0) break;
                    if (members.Count >= (item.Folder ? limit : limit / 2)) continue;
                    var name = Path.Combine(current.Path, item.Name);
                    if (item.Folder && pending.Count < remaining)
                        pending.Enqueue((name, current.Depth + 1));
                    if (item.Folder ? HasLinks(name) : HasLinks(current.Path)) continue;
                    var size = item.Folder ? _folders[name].Value.Size : folder.Value.Size with { Bytes = item.Bytes };
                    members.Add(name, new(name, item.Name, item.Folder, size));
                    --budget;
                }
                scope.Remember(current.Path, folder.Value, members,
                    string.Equals(current.Path, root, StringComparison.OrdinalIgnoreCase), HasLinks(current.Path));
            }
        }

        public ExplorerSizeIdentity? FileIdentity(string path)
        {
            if (_abandon) return null;
            try
            {
                var file = store.Platform.Identify(path, false);
                if (file?.Volume == identity.Volume) return file;
            }
            catch (Exception error) when (IsReadError(error)) { }
            return null;
        }

        public void Append(ref List<DiskItem>? list, string path, ExplorerSizedItem item, ExplorerSizeIdentity? file)
        {
            if (_abandon) return;
            if (++_entries > DiskStore.EntryLimit || (_characters += item.Name.Length) > DiskStore.CharacterLimit ||
                item.Size.Status != ExplorerSizeStatus.Complete)
            {
                _abandon = true;
                return;
            }
            list ??= [];
            if (item.IsFolder)
            {
                // 다른 요청의 메모리 적중을 불완전한 하위 기록과 섞어 새 저널 기준점으로 만들지 않는다.
                if (!_folders.TryGetValue(item.Path, out var child) || child.Value.Size != item.Size)
                {
                    _abandon = true;
                    return;
                }
                list.Add(new(item.Name, true, item.Size.Bytes, child.Id, false));
                return;
            }
            if (file is null && !_journal && !_changedFiles.Contains(item.Path) &&
                DirectFile(item.Path, out var old) && old.Bytes == item.Size.Bytes)
            {
                list.Add(old);
                return;
            }
            if (file is null || file.Value.MultipleLinks || file.Value.Id == 0) MarkLinked(path);
            list.Add(new(item.Name, false, item.Size.Bytes, file?.Id ?? 0, file?.MultipleLinks ?? true));
        }

        public void Capture(string path, Snapshot value, List<DiskItem>? members)
        {
            if (_abandon) return;
            _keepFile = false;
            try
            {
                if (value.Size.Status == ExplorerSizeStatus.Complete &&
                    _folders.Count < DiskStore.FolderLimit &&
                    (_characters += path.Length) <= DiskStore.CharacterLimit &&
                    store.Platform.Identify(path, true) is { } directory && directory.Volume == identity.Volume &&
                    (!path.Equals(root, StringComparison.OrdinalIgnoreCase) || directory.Id == identity.Id))
                {
                    _folders[path] = new(directory.Id, value, members ?? []);
                    _dirty.Remove(path);
                    return;
                }
            }
            catch (Exception error) when (IsReadError(error)) { }
            _abandon = true;
        }

        public bool Commit(Snapshot result, CancellationToken cancellation)
        {
            if (_abandon || result.Size.Status != ExplorerSizeStatus.Complete) return false;
            if (_keepFile && _allowRestore && _folders[root].Value == result) return true;
            if (Reachable(result, cancellation) is not { } reachable) return false;
            Generation = Guid.NewGuid();
            return store.Save(filename, new(1, identity.Volume, identity.Id, _cursor, reachable, Generation), cancellation);
        }

        private Dictionary<string, DiskFolder>? Reachable(Snapshot result, CancellationToken cancellation)
        {
            var reachable = new Dictionary<string, DiskFolder>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push(root);
            int entries = 0;
            while (stack.TryPop(out var path))
            {
                cancellation.ThrowIfCancellationRequested();
                if (_dirty.Contains(path) || !_folders.TryGetValue(path, out var record) ||
                    !reachable.TryAdd(path, record) || (entries += record.Items.Count) > DiskStore.EntryLimit)
                    return null;
                foreach (var item in record.Items)
                    if (item.Folder) stack.Push(Path.Combine(path, item.Name));
            }
            return reachable[root].Value == result ? reachable : null;
        }
    }
}
