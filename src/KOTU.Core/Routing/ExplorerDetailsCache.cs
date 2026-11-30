using KOTU.Core.Contracts;
using KOTU.Core.Threading;

namespace KOTU.Core.Routing;

public sealed record ExplorerDetails(string Text, string Tooltip)
{
    public static ExplorerDetails Lines(int lines) => new($"{lines:N0} {(lines == 1 ? "line" : "lines")}",
        "Logical lines in the saved file, including an empty final line after a line ending.");

    public static ExplorerDetails? Compression(long packed, long original) => packed > 0 && original > 0
        ? new($"{Math.Round(100.0 * packed / original):0}%",
            "Archive size as a percentage of the uncompressed size. Values above 100% are possible.") : null;
}

/// <summary>
/// 창의 탐색 세션 전용, 최대 256개 숫자/문자열 캐시. 전용 워커 두 개는 첫 조회 때만 만든다.
/// 소유자는 실제 표시 중인 행만 요청하고 숨김/재활용 시 토큰을 취소한다.
/// </summary>
public sealed class ExplorerDetailsCache : IDisposable
{
    private sealed record Cached(ExplorerFileIdentity Identity, ExplorerDetails? Value);
    private readonly object _gate = new();
    private readonly Dictionary<string, Cached> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _recent = new();
    private ModuleWorkerPool? _workers;
    private bool _disposed;
    private long _revision;
    private readonly int _capacity;
    public long Revision { get { lock (_gate) return _revision; } }
    public event Action? Changed;

    public ExplorerDetailsCache(int capacity = 256) => _capacity = Math.Max(1, capacity);

    public Task<ExplorerDetails?> GetAsync(ExplorerListing.Entry entry,
        Func<string, CancellationToken, ExplorerDetails?> read, CancellationToken cancellation)
    {
        lock (_gate)
        {
            if (_disposed || cancellation.IsCancellationRequested) return Task.FromCanceled<ExplorerDetails?>(new(true));
            if (entry.IsFolder || entry.IsPlaceholder || entry.Attributes == 0)
            {
                Remove(entry.Path);
                return Task.FromResult<ExplorerDetails?>(null);
            }
            var revision = _revision;
            _workers ??= new("KOTU list details", 2, ThreadPriority.BelowNormal);
            return _workers.Run(_ => Read(entry, read, revision, cancellation), cancellation);
        }
    }

    private ExplorerDetails? Read(ExplorerListing.Entry entry,
        Func<string, CancellationToken, ExplorerDetails?> read, long revision, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        lock (_gate)
            if (_disposed || revision != _revision) throw new OperationCanceledException();
        var identity = ExplorerFileIdentity.ReadLocal(entry.Path, entry.IsPlaceholder, cancellation);
        if (identity is null || !identity.Matches(entry))
        {
            lock (_gate) Remove(entry.Path);
            return null;
        }
        lock (_gate)
        {
            if (_disposed || revision != _revision) throw new OperationCanceledException();
            if (_values.TryGetValue(entry.Path, out var cached))
            {
                if (cached.Identity == identity) { Touch(entry.Path); return cached.Value; }
                Remove(entry.Path);
            }
        }
        // 7z/RAR는 정상 열기에서 전달한 값만 쓴다. 여기서는 백엔드나 암호 UI를 호출하지 않는다.
        var extension = Path.GetExtension(entry.Path);
        var value = extension.Equals(".7z", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".rar", StringComparison.OrdinalIgnoreCase) ? null : read(entry.Path, cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (ExplorerFileIdentity.ReadLocal(entry.Path, entry.IsPlaceholder, cancellation) != identity)
        {
            lock (_gate) Remove(entry.Path);
            return null;
        }
        lock (_gate)
        {
            cancellation.ThrowIfCancellationRequested();
            if (_disposed || revision != _revision) throw new OperationCanceledException();
            Put(entry.Path, new(identity, value));
        }
        return value;
    }

    public void RememberArchive(OpenedArchiveDetails details)
    {
        var value = ExplorerDetails.Compression(details.Identity.Length, details.UncompressedSize);
        if (value is null) return;
        lock (_gate)
        {
            if (_disposed) return;
            ++_revision;
            Put(details.Path, new(details.Identity, value));
        }
        Changed?.Invoke();
    }

    public void Invalidate(IEnumerable<string> paths)
    {
        lock (_gate)
        {
            if (_disposed) return;
            ++_revision;
            foreach (var path in paths) Remove(path);
        }
        Changed?.Invoke();
    }

    private void Put(string path, Cached value)
    {
        _values[path] = value;
        Touch(path);
        while (_values.Count > _capacity && _recent.First is { } first) Remove(first.Value);
    }

    private void Touch(string path)
    {
        for (var node = _recent.First; node is not null; node = node.Next)
            if (StringComparer.OrdinalIgnoreCase.Equals(node.Value, path)) { _recent.Remove(node); break; }
        _recent.AddLast(path);
    }

    private void Remove(string path)
    {
        _values.Remove(path);
        for (var node = _recent.First; node is not null; node = node.Next)
            if (StringComparer.OrdinalIgnoreCase.Equals(node.Value, path)) { _recent.Remove(node); break; }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            ++_revision;
            _values.Clear();
            _recent.Clear();
            _workers?.Dispose();
            Changed = null;
        }
    }
}
