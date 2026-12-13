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
        Dictionary<string, DiskFolder> Folders);

    private sealed class History(DiskStore store, ExplorerFolderSizeService owner, string root, string filename,
        ExplorerSizeIdentity identity, ScanCounts counts)
    {
        private readonly Dictionary<string, DiskFolder> _folders = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _dirty = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _linked = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _changedFiles = new(StringComparer.OrdinalIgnoreCase);
        private ExplorerSizeCursor? _cursor;
        private bool _abandon, _allowRestore, _keepFile;
        private int _entries, _characters;
        private Dictionary<string, DiskItem>? _direct;
        private string? _directPath;
        public string Mode { get; private set; } = "Cold";

        public void Prepare(bool cold, CancellationToken cancellation)
        {
            // 감시 연결 → 저널 상한 확보 → 복원/순회. 새 기준점을 계산 뒤로 옮기면 중간 변경이 샌다.
            _allowRestore = cold;
            _cursor = store.Platform.Query(root);
            var tree = store.Load(filename);
            if (tree is not { Version: 1, Folders: not null } ||
                tree.Volume != identity.Volume || tree.RootId != identity.Id ||
                !tree.Folders.ContainsKey(root) || tree.Folders.Count > DiskStore.FolderLimit) return;
            foreach (var (path, folder) in tree.Folders)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!Within(path, root) || folder is not { Id: > 0, Value.Size.Status: ExplorerSizeStatus.Complete,
                        Value.IsFolder: true, Value.Largest: not null, Items: not null } ||
                    !_folders.TryAdd(path, folder))
                    throw new InvalidDataException();
            }
            ValidateTree(cancellation);
            if (_cursor is { } current && tree.Cursor is { } prior && prior.JournalId == current.JournalId &&
                prior.Next >= current.First && prior.Next <= current.Next &&
                store.Platform.ReadChanges(root, prior, current, cancellation) is { } affected)
            {
                Mode = cold ? "Journal" : "Live";
                _keepFile = current.Next - prior.Next < 1024 * 1024;
                foreach (var (path, folder) in _folders)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (affected.Contains(folder.Id)) DirtyAncestors(path);
                    foreach (var item in folder.Items)
                    {
                        if (item.Folder || item.Id != 0 && !affected.Contains(item.Id)) continue;
                        DirtyAncestors(path);
                        _changedFiles.Add(Path.Combine(path, item.Name));
                    }
                }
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

        private void ValidateTree(CancellationToken cancellation)
        {
            int count = 0;
            var fileOwners = new Dictionary<ulong, string>();
            foreach (var (path, folder) in _folders)
            {
                cancellation.ThrowIfCancellationRequested();
                long total = 0;
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in folder.Items)
                {
                    if (++count > DiskStore.EntryLimit || item is null || string.IsNullOrEmpty(item.Name) ||
                        item.Name is "." or ".." || Path.GetFileName(item.Name) != item.Name ||
                        !names.Add(item.Name) || item.Bytes < 0 || item.Bytes > long.MaxValue - total ||
                        item.Folder && (!_folders.TryGetValue(Path.Combine(path, item.Name), out var child) ||
                            child.Id != item.Id || child.Value.Size.Bytes != item.Bytes))
                        throw new InvalidDataException();
                    if (!item.Folder)
                    {
                        if (item.MultipleLinks || item.Id == 0) MarkLinked(path);
                        else if (!fileOwners.TryAdd(item.Id, path))
                        {
                            MarkLinked(fileOwners[item.Id]);
                            MarkLinked(path);
                        }
                    }
                    total += item.Bytes;
                }
                if (total != folder.Value.Size.Bytes || folder.Value.Largest.Count > MaximumItems ||
                    folder.Value.Largest.Any(item => item is null || item.Size is null ||
                        !names.Contains(item.Name) || Path.Combine(path, item.Name) != item.Path))
                    throw new InvalidDataException();
            }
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
            item.IsFolder ? RequiresRead(item.Path) : HasLinks(parent) || _changedFiles.Contains(item.Path);

        public void Retry()
        {
            // 첫 시도의 직계 요약과 최초 USN은 유지한다. 감시가 무효화한 경로를 디스크에서 다시
            // 덮지 않고 두 번째 순회로 대체한 뒤, 안정된 전체 결과만 한 번 저장한다.
            _allowRestore = _keepFile = false;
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
            if (!_allowRestore || Mode is not ("Journal" or "Metadata") || _dirty.Contains(path) ||
                !_folders.TryGetValue(path, out var folder)) return null;
            try
            {
                if (store.Platform.Identify(path, true) is not { } actual ||
                    actual.Volume != identity.Volume || actual.Id != folder.Id) return null;
            }
            catch (Exception error) when (IsReadError(error)) { return null; }

            counts.Reused += string.Equals(root, path, StringComparison.OrdinalIgnoreCase) ? _folders.Count : 1;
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
            if (file is null && _folders.TryGetValue(path, out var previous))
            {
                if (_directPath != path)
                {
                    _direct = previous.Items.ToDictionary(entry => entry.Name, StringComparer.Ordinal);
                    _directPath = path;
                }
                if (_direct!.TryGetValue(item.Name, out var old) && !old.Folder && old.Bytes == item.Size.Bytes)
                {
                    list.Add(old);
                    return;
                }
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
            var reachable = new Dictionary<string, DiskFolder>(StringComparer.OrdinalIgnoreCase);
            var stack = new Stack<string>();
            stack.Push(root);
            int entries = 0;
            while (stack.TryPop(out var path))
            {
                cancellation.ThrowIfCancellationRequested();
                if (_dirty.Contains(path) || !_folders.TryGetValue(path, out var record) ||
                    !reachable.TryAdd(path, record) || (entries += record.Items.Count) > DiskStore.EntryLimit)
                    return false;
                foreach (var item in record.Items)
                    if (item.Folder) stack.Push(Path.Combine(path, item.Name));
            }
            if (reachable[root].Value != result) return false;
            return store.Save(filename, new(1, identity.Volume, identity.Id, _cursor, reachable), cancellation);
        }
    }
}
