using KOTU.Core.IO;
using KOTU.Core.Routing;
using KOTU.DocumentModel;
using KOTU.Module.Archive;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace KOTU.App.Controls;

public sealed partial class ThumbnailExplorer
{
    private sealed class DetailsRequest(SelectorItem owner, CancellationTokenSource cancellation,
        (int Show, int Scan, int Metadata, long Cache) stamp)
    {
        internal SelectorItem Owner { get; } = owner;
        internal CancellationTokenSource Cancellation { get; } = cancellation;
        internal (int Show, int Scan, int Metadata, long Cache) Stamp { get; } = stamp;
    }

    private readonly Dictionary<ExplorerEntryVm, DetailsRequest> _detailsRequests = new();
    private readonly HashSet<ExplorerEntryVm> _detailsEntries = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ExplorerEntryVm> _detailsToClear = new();
    private readonly List<(UIElement Element, long Token)> _detailsVisibility = new();
    private ExplorerSession? _detailsSession;
    private bool _detailsQueued;

    private void InitializeDetails()
    {
        Loaded += (_, _) =>
        {
            DetachDetailsObservers();
            _detailsSession = ColumnSession;
            if (_detailsSession is not null) _detailsSession.Details.Changed += OnDetailsInvalidated;
            // 조상 숨김은 Unloaded 없이 일어난다. 폴링 없이 실제 Visibility 변경을 관찰한다.
            for (DependencyObject? node = this; node is not null; node = VisualTreeHelper.GetParent(node))
                if (node is UIElement element)
                    _detailsVisibility.Add((element, element.RegisterPropertyChangedCallback(VisibilityProperty,
                        (_, _) => { CancelDetailsRequests(); QueueDetails(); })));
            QueueDetails();
        };
        Unloaded += (_, _) => { CancelDetailsRequests(); DetachDetailsObservers(); };
    }

    private void DetachDetailsObservers()
    {
        if (_detailsSession is not null) _detailsSession.Details.Changed -= OnDetailsInvalidated;
        _detailsSession = null;
        foreach (var (element, token) in _detailsVisibility)
            element.UnregisterPropertyChangedCallback(VisibilityProperty, token);
        _detailsVisibility.Clear();
    }

    private void OnDetailsInvalidated()
    {
        CancelDetailsRequests();
        QueueDetails();
    }

    private bool DetailsActive => _columnLayout.DetailsVisible && ColumnSession is not null &&
        _viewMode == ExplorerPresentationState.ViewMode.List && IsVisibleSurface() &&
        DetailList.IsLoaded && DetailList.Visibility == Visibility.Visible;

    private void CancelDetailsRequests(SelectorItem? owner = null)
    {
        foreach (var (vm, request) in _detailsRequests.ToArray())
        {
            if (owner is not null && !ReferenceEquals(request.Owner, owner)) continue;
            _detailsRequests.Remove(vm);
            _detailsToClear.Add(vm);
            request.Cancellation.Cancel();
            request.Cancellation.Dispose();
        }
        if (_detailsToClear.Count > 0) QueueDetails();
    }

    private void QueueDetails()
    {
        QueueFolderSizes();
        if (_detailsQueued) return;
        _detailsQueued = true;
        // CCC/레이아웃/속성 콜백에서는 I/O와 VM 통지를 하지 않는다.
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            _detailsQueued = false;
            UpdateDetailsRequests();
        })) _detailsQueued = false;
    }

    private void UpdateDetailsRequests()
    {
        // 표시 투영도 화면 밖에 무한 캐시로 남기지 않는다. CCC 취소의 통지는 이 틱에서만 한다.
        foreach (var vm in _detailsToClear) vm.SetListDetails(null);
        _detailsToClear.Clear();
        if (!DetailsActive || ColumnSession is not { } session || DetailList.ItemsPanelRoot is not Panel panel ||
            FindRetryDescendant<ScrollContentPresenter>(DetailList) is not { ActualHeight: > 0 } viewport)
        {
            CancelDetailsRequests();
            return;
        }
        var stamp = (_showSeq, session.Generation, session.MetadataGeneration, session.Details.Revision);
        var live = panel.Children.OfType<SelectorItem>()
            .Where(item => item.IsLoaded && item.ActualHeight > 0 && item.Content is ExplorerEntryVm)
            .Where(item =>
            {
                var bounds = item.TransformToVisual(viewport).TransformBounds(new Rect(0, 0, item.ActualWidth, item.ActualHeight));
                return bounds.Bottom > 0 && bounds.Top < viewport.ActualHeight;
            })
            .Where(item => item.Content is ExplorerEntryVm vm && _detailsEntries.Contains(vm) &&
                ReferenceEquals(DetailList.ContainerFromItem(vm), item))
            .ToDictionary(item => (ExplorerEntryVm)item.Content);
        foreach (var (vm, request) in _detailsRequests.ToArray())
            if (!live.TryGetValue(vm, out var owner) || !ReferenceEquals(owner, request.Owner) ||
                request.Stamp != stamp || vm.Requests.Token.IsCancellationRequested)
                CancelDetailsRequests(request.Owner);
        foreach (var (vm, owner) in live)
        {
            if (_detailsRequests.ContainsKey(vm) || vm.Requests.Token.IsCancellationRequested) continue;
            var cancellation = CancellationTokenSource.CreateLinkedTokenSource(vm.Requests.Token);
            var request = new DetailsRequest(owner, cancellation, stamp);
            _detailsRequests.Add(vm, request);
            _detailsToClear.Remove(vm);
            vm.SetListDetails(null);
            if (!SupportsDetails(vm.Entry)) continue;
            _ = LoadDetailsAsync(vm, request, session, cancellation.Token);
        }
    }

    private async Task LoadDetailsAsync(ExplorerEntryVm vm, DetailsRequest request,
        ExplorerSession session, CancellationToken cancellation)
    {
        try
        {
            var value = await session.Details.GetAsync(vm.Entry, ReadDetails, cancellation);
            if (cancellation.IsCancellationRequested || !DetailsActive || !ReferenceEquals(session, ColumnSession) ||
                !_detailsRequests.TryGetValue(vm, out var current) || !ReferenceEquals(current, request) ||
                request.Stamp != (_showSeq, session.Generation, session.MetadataGeneration, session.Details.Revision) ||
                !ReferenceEquals(request.Owner.Content, vm) || !request.Owner.IsLoaded ||
                !ReferenceEquals(DetailList.ContainerFromItem(vm), request.Owner) ||
                !_detailsEntries.Contains(vm)) return;
            vm.SetListDetails(value);
        }
        catch (OperationCanceledException) { }
        catch { /* 읽기 실패는 빈칸. 명시 갱신이나 새 파일 상태에서 다시 시도한다. */ }
    }

    private static bool SupportsDetails(ExplorerListing.Entry entry) => BrowseInfo.CanReadContent(entry) &&
        Path.GetExtension(entry.Path).ToLowerInvariant() is
            ".txt" or ".md" or ".markdown" or ".log" or ".ini" or ".html" or ".htm" or ".zip" or ".7z" or ".rar";

    private static ExplorerDetails? ReadDetails(string path, CancellationToken cancellation)
    {
        if (Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var percent = ArchiveQuickInfo.TryGetZipCompressionPercent(path, cancellation);
            return percent >= 0 ? new($"{percent}%",
                "Archive size as a percentage of the uncompressed size. Values above 100% are possible.") : null;
        }
        // 캐시가 snapshot + 최신 CloudFileAccess 및 전후 파일 동일성을 검사한다.
        // 초과 파일은 열기 전 크기로 생략하고, 핸들의 길이도 다시 확인한다.
        var file = new FileInfo(path);
        if (!CloudFileAccess.IsLocalFile(file.Attributes) || file.Length > SavedTextStatistics.CountBytes) return null;
        cancellation.ThrowIfCancellationRequested();
        using var stream = SharedRead.Open(path);
        return SavedTextStatistics.Read(stream, skipOversized: true, cancellation)?.Lines is { } lines
            ? ExplorerDetails.Lines(lines) : null;
    }
}
