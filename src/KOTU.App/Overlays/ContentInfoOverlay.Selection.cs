using KOTU.Core.Contracts;
using KOTU.Core.Routing;
using KOTU.Core.Threading;
using Microsoft.UI.Xaml;

namespace KOTU.App.Overlays;

public sealed partial class ContentInfoOverlay
{
    private const int PrefetchConcurrency = 3;
    private const int SelectionCacheCap = 4000;
    private readonly Dictionary<BrowseInfoKey, IReadOnlyList<ContentInfoItem>> _selectionCache = [];
    private BrowseInfoKey? _activeSelectionKey;
    private ModuleWorkerPool? _prefetchPool;
    private CancellationTokenSource? _prefetchCts;
    private int _prefetchSeq;
    private int _metadataGeneration = -1;
    internal Func<BrowseInfoKey, int, BrowseInfoWarmup.Visible?>? VisibleNeighbour { get; set; }
    private BrowseInfoWarmup? _neighbours;
    private CancellationTokenSource? _neighbourCts;
    private readonly SemaphoreSlim _neighbourGate = new(1, 1);
    private ModuleWorkerPool PrefetchPool => _prefetchPool ??= new ModuleWorkerPool(
        "KOTU info prefetch", PrefetchConcurrency, ThreadPriority.BelowNormal);

    /// <summary>Immediate snapshot rows; files may enrich on a worker, folders never start I/O.</summary>
    public void ShowForSelection(BrowseSelection selection)
    {
        if (selection.Entry is not { } entry || selection.Key is not { } key) return;
        Visibility = Visibility.Visible;
        OverlayBorder.IsHitTestVisible = true;
        ShowHint(OverlayHints.Docked(OverlayHints.InfoKey));
        if (_activeSelectionKey == key) return;
        CancelSelectionRequest();
        _activeSelectionKey = key;
        _activePath = entry.Path;
        var seq = ++_seq;
        // Safety precedes both cache lookup and worker creation, including unknown attributes.
        if (!BrowseInfo.CanReadContent(entry)) { RenderItems(SelectionQuickInfo.BuildSafeRows(entry)); return; }
        var cached = _selectionCache.GetValueOrDefault(key) ?? _neighbours?.Get(key);
        if (cached is not null)
        {
            RenderItems(cached);
            QueueNeighbours(key);
            return;
        }
        RenderItems(SelectionQuickInfo.BuildSafeRows(entry));
        var cts = _selectionCts = new CancellationTokenSource();
        _ = LoadSelectionAsync(entry, key, seq, cts);
    }

    private async Task LoadSelectionAsync(ExplorerListing.Entry entry, BrowseInfoKey key,
        int seq, CancellationTokenSource cts)
    {
        try
        {
            var items = await Worker.Run(context => SelectionQuickInfo.Build(entry, context.Cancellation), cts.Token);
            if (cts.IsCancellationRequested || seq != _seq || _activeSelectionKey != key) return;
            StoreSelectionCache(key, items);
            RenderItems(items);
            QueueNeighbours(key);
        }
        catch (OperationCanceledException) { }
        catch
        {
            // Keep the snapshot rows already shown. Never retry through a general content builder.
        }
        finally
        {
            if (ReferenceEquals(_selectionCts, cts)) _selectionCts = null;
            cts.Dispose();
        }
    }

    private void CancelSelectionRequest()
    {
        _neighbourCts?.Cancel();
        _selectionCts?.Cancel();
        _activeSelectionKey = null;
        ++_seq;
    }

    // 선택 행이 준비된 뒤에만 대기한다. 연속 키 이동 중에는 후보 조회도, 워커 예약도 하지 않는다.
    private void QueueNeighbours(BrowseInfoKey key)
    {
        if (VisibleNeighbour is null || _activeSelectionKey != key) return;
        _neighbourCts?.Cancel();
        var cts = _neighbourCts = new CancellationTokenSource();
        _ = WarmNeighboursAsync(key, cts);
    }

    private async Task WarmNeighboursAsync(BrowseInfoKey key, CancellationTokenSource cts)
    {
        bool Active() => !cts.IsCancellationRequested && IsLoaded && IsOpen &&
            _activeSelectionKey == key && _metadataGeneration == key.Generation;
        BrowseInfoWarmup.Visible? Visible(int offset) => Active() ? VisibleNeighbour?.Invoke(key, offset) : null;
        try
        {
            await Task.Delay(150, cts.Token);
            await _neighbourGate.WaitAsync(cts.Token);
            try
            {
                if (!Active() || _neighbours is not { } warm) return;
                foreach (var candidate in warm.Plan(key, Visible, SelectionQuickInfo.WarmKind, _selectionCache.ContainsKey))
                {
                    using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, candidate.Row.Lifetime);
                    var rows = await PrefetchPool.Run(context =>
                        SelectionQuickInfo.TryWarm(candidate.Row.Entry, context.Cancellation), linked.Token);
                    if (!Active() || !ReferenceEquals(_neighbours, warm)) return;
                    if (rows is not null) warm.Remember(candidate, Visible(candidate.Offset), rows);
                }
            }
            finally { _neighbourGate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch { /* A detached container or failed worker leaves on-demand selection intact. */ }
        finally
        {
            if (ReferenceEquals(_neighbourCts, cts)) _neighbourCts = null;
            cts.Dispose();
        }
    }

    public void ShowCheckSummary(BrowseCheckSummary checks)
    {
        CancelSelectionRequest();
        _activePath = null;
        Visibility = Visibility.Visible;
        OverlayBorder.IsHitTestVisible = true;
        ShowHint(OverlayHints.Docked(OverlayHints.InfoKey));
        RenderItems(checks.BuildRows());
    }

    /// <summary>Navigation or unload invalidates work before the next scan publishes its snapshot.</summary>
    public void InvalidateSelectionSnapshot()
    {
        CancelSelectionRequest();
        ++_prefetchSeq;
        _metadataGeneration = -1;
        _neighbours = null;
        _prefetchCts?.Cancel();
    }

    public void PrefetchSelectionInfo(IReadOnlyList<ExplorerListing.Entry> entries, int generation)
    {
        // Sorting/filtering can publish the same scan repeatedly. Warm it at most once.
        // Newly revealed uncached files remain available through ordinary on-demand selection.
        if (_metadataGeneration == generation) return;
        if (_activeSelectionKey?.Generation != generation) _neighbourCts?.Cancel();
        _neighbours = new(generation);
        _prefetchCts?.Cancel();
        _selectionCache.Clear();
        _metadataGeneration = generation;
        var cts = _prefetchCts = new CancellationTokenSource();
        _ = PrefetchAsync(entries, generation, ++_prefetchSeq, cts);
    }

    private async Task PrefetchAsync(IReadOnlyList<ExplorerListing.Entry> entries, int generation,
        int seq, CancellationTokenSource cts)
    {
        using var gate = new SemaphoreSlim(PrefetchConcurrency);
        var running = new List<Task>();
        async Task FetchAsync(ExplorerListing.Entry entry, BrowseInfoKey key)
        {
            try
            {
                var items = await PrefetchPool.Run(context => SelectionQuickInfo.Build(entry, context.Cancellation), cts.Token);
                if (!cts.IsCancellationRequested && seq == _prefetchSeq && generation == _metadataGeneration)
                    StoreSelectionCache(key, items);
            }
            catch (OperationCanceledException) { }
            catch { /* Failed enrichment has no alternate content-reading path. */ }
            finally { gate.Release(); }
        }
        try
        {
            foreach (var entry in entries)
            {
                if (cts.IsCancellationRequested || seq != _prefetchSeq || running.Count >= SelectionCacheCap) break;
                if (!BrowseInfo.CanReadContent(entry) || !ExplorerListing.MatchesExtension(entry.Name,
                    KOTU.Module.Image.ImageFolderNavigator.SupportedExtensions)) continue;
                var key = BrowseInfoKey.From(entry, generation);
                if (_selectionCache.ContainsKey(key)) continue;
                await gate.WaitAsync(cts.Token);
                if (cts.IsCancellationRequested || seq != _prefetchSeq) { gate.Release(); break; }
                running.Add(FetchAsync(entry, key));
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            await Task.WhenAll(running);
            if (ReferenceEquals(_prefetchCts, cts)) _prefetchCts = null;
            cts.Dispose();
        }
    }

    private void StoreSelectionCache(BrowseInfoKey key, IReadOnlyList<ContentInfoItem> items)
    {
        if (_selectionCache.Count >= SelectionCacheCap) _selectionCache.Clear();
        _selectionCache[key] = items;
    }
}
