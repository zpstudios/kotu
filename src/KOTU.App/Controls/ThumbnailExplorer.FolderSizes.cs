using KOTU.Core.Routing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace KOTU.App.Controls;

public sealed partial class ThumbnailExplorer
{
    private sealed record FolderSizeRequest(SelectorItem Owner, CancellationTokenSource Cancellation,
        (int Show, int Scan, int Metadata, long Cache) Stamp)
    {
        public bool Loading;
        public bool Reload;
    }

    private readonly Dictionary<ExplorerEntryVm, FolderSizeRequest> _folderSizeRequests = new();
    private readonly HashSet<ExplorerEntryVm> _folderSizesToClear = new();
    private readonly List<(UIElement Element, long Token)> _folderSizeVisibility = new();
    private ExplorerSession? _folderSizeSession;
    private bool _folderSizesQueued;

    private void InitializeFolderSizes()
    {
        Loaded += (_, _) =>
        {
            DetachFolderSizeObservers();
            _folderSizeSession = ColumnSession;
            if (_folderSizeSession is not null)
            {
                _folderSizeSession.FolderSizes.Changed += OnFolderSizesInvalidated;
                _folderSizeSession.FolderSizes.SubtreesChanged += OnFolderSubtreesChanged;
            }
            for (DependencyObject? node = this; node is not null; node = VisualTreeHelper.GetParent(node))
                if (node is UIElement element)
                    _folderSizeVisibility.Add((element, element.RegisterPropertyChangedCallback(VisibilityProperty,
                        (_, _) => { CancelFolderSizeRequests(); QueueFolderSizes(); })));
            QueueFolderSizes();
        };
        Unloaded += (_, _) => { CancelFolderSizeRequests(); DetachFolderSizeObservers(); };
    }

    private void DetachFolderSizeObservers()
    {
        if (_folderSizeSession is not null)
        {
            _folderSizeSession.FolderSizes.Changed -= OnFolderSizesInvalidated;
            _folderSizeSession.FolderSizes.SubtreesChanged -= OnFolderSubtreesChanged;
        }
        _folderSizeSession = null;
        foreach (var (element, token) in _folderSizeVisibility)
            element.UnregisterPropertyChangedCallback(VisibilityProperty, token);
        _folderSizeVisibility.Clear();
    }

    private void OnFolderSizesInvalidated()
    {
        CancelFolderSizeRequests();
        QueueFolderSizes();
    }

    private void OnFolderSubtreesChanged(Func<string, bool> affected)
    {
        if (_folderSizeSession is not { } session) return;
        foreach (var (vm, request) in _folderSizeRequests.ToArray())
        {
            if (!affected(vm.Path) || request.Cancellation.IsCancellationRequested) continue;
            var token = request.Cancellation.Token;
            if (!FolderSizeRequestCurrent(vm, request, session, token))
            {
                if (_folderSizeRequests.TryGetValue(vm, out var current) && ReferenceEquals(request, current))
                    CancelFolderSizeRequests(request.Owner);
                continue;
            }
            // 워커 완료와 UI 복귀 사이에 온 통지도 한 번만 이어서 처리한다.
            // 새 결과가 올 때까지 계산 시점이 표시된 이전 합계를 유지한다.
            if (request.Loading) request.Reload = true;
            else _ = LoadFolderSizeAsync(vm, request, session, token);
        }
    }

    private bool FolderSizesActive => _columnLayout.SizeVisible && ColumnSession is not null &&
        _viewMode == ExplorerPresentationState.ViewMode.List && IsVisibleSurface() &&
        DetailList.IsLoaded && DetailList.Visibility == Visibility.Visible;

    private void CancelFolderSizeRequests(SelectorItem? owner = null)
    {
        foreach (var (vm, request) in _folderSizeRequests.ToArray())
        {
            if (owner is not null && !ReferenceEquals(request.Owner, owner)) continue;
            _folderSizeRequests.Remove(vm);
            _folderSizesToClear.Add(vm);
            request.Cancellation.Cancel();
            request.Cancellation.Dispose();
        }
        if (_folderSizesToClear.Count > 0) QueueFolderSizes();
    }

    private void QueueFolderSizes()
    {
        if (_folderSizesQueued) return;
        _folderSizesQueued = true;
        // CCC·Loaded·SizeChanged와 Visibility 콜백의 호출 스택에서 IO·VM 통지를 하지 않는다.
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            _folderSizesQueued = false;
            UpdateFolderSizeRequests();
        })) _folderSizesQueued = false;
    }

    private void UpdateFolderSizeRequests()
    {
        foreach (var vm in _folderSizesToClear) vm.SetFolderSize(null);
        _folderSizesToClear.Clear();
        if (!FolderSizesActive || ColumnSession is not { } session || DetailList.ItemsPanelRoot is not Panel panel ||
            FindRetryDescendant<ScrollContentPresenter>(DetailList) is not { ActualHeight: > 0 } viewport)
        {
            CancelFolderSizeRequests();
            return;
        }
        var stamp = (_showSeq, session.Generation, session.MetadataGeneration, session.FolderSizes.Revision);
        var live = panel.Children.OfType<SelectorItem>()
            .Where(item => item.IsLoaded && item.ActualHeight > 0 && item.Content is ExplorerEntryVm { IsFolder: true })
            .Where(item => IsFolderSizeRowVisible(item, viewport))
            .Where(item => item.Content is ExplorerEntryVm vm && _detailsEntries.Contains(vm) &&
                ReferenceEquals(DetailList.ContainerFromItem(vm), item))
            .ToDictionary(item => (ExplorerEntryVm)item.Content);
        foreach (var (vm, request) in _folderSizeRequests.ToArray())
            if (!live.TryGetValue(vm, out var owner) || !ReferenceEquals(owner, request.Owner) ||
                request.Stamp != stamp || vm.Requests.Token.IsCancellationRequested)
                CancelFolderSizeRequests(request.Owner);
        foreach (var (vm, owner) in live)
        {
            if (_folderSizeRequests.ContainsKey(vm) || vm.Requests.Token.IsCancellationRequested) continue;
            var cancellation = CancellationTokenSource.CreateLinkedTokenSource(vm.Requests.Token);
            var request = new FolderSizeRequest(owner, cancellation, stamp);
            _folderSizeRequests.Add(vm, request);
            _folderSizesToClear.Remove(vm);
            vm.SetFolderSize(null, calculating: true);
            _ = LoadFolderSizeAsync(vm, request, session, cancellation.Token);
        }
    }

    private static bool IsFolderSizeRowVisible(SelectorItem item, ScrollContentPresenter viewport)
    {
        var bounds = item.TransformToVisual(viewport).TransformBounds(new Rect(0, 0, item.ActualWidth, item.ActualHeight));
        return bounds.Bottom > 0 && bounds.Top < viewport.ActualHeight;
    }

    private bool FolderSizeRequestCurrent(ExplorerEntryVm vm, FolderSizeRequest request, ExplorerSession session,
        CancellationToken cancellation) => !cancellation.IsCancellationRequested && FolderSizesActive &&
        ReferenceEquals(session, ColumnSession) && _folderSizeRequests.TryGetValue(vm, out var current) &&
        ReferenceEquals(current, request) &&
        request.Stamp == (_showSeq, session.Generation, session.MetadataGeneration, session.FolderSizes.Revision) &&
        ReferenceEquals(request.Owner.Content, vm) && request.Owner.IsLoaded && _detailsEntries.Contains(vm) &&
        ReferenceEquals(DetailList.ContainerFromItem(vm), request.Owner) &&
        FindRetryDescendant<ScrollContentPresenter>(DetailList) is { ActualHeight: > 0 } viewport &&
        IsFolderSizeRowVisible(request.Owner, viewport);

    private async Task LoadFolderSizeAsync(ExplorerEntryVm vm, FolderSizeRequest request,
        ExplorerSession session, CancellationToken cancellation)
    {
        request.Loading = true;
        try
        {
            do
            {
                request.Reload = false;
                await ReadFolderSizeAsync(vm, request, session, cancellation);
            } while (request.Reload && FolderSizeRequestCurrent(vm, request, session, cancellation));
        }
        finally { request.Loading = false; }
    }

    private async Task ReadFolderSizeAsync(ExplorerEntryVm vm, FolderSizeRequest request,
        ExplorerSession session, CancellationToken cancellation)
    {
        try
        {
            var value = await session.FolderSizes.GetAsync(vm.Path, cancellation);
            if (FolderSizeRequestCurrent(vm, request, session, cancellation)) vm.SetFolderSize(value);
            else if (_folderSizeRequests.TryGetValue(vm, out var current) && ReferenceEquals(current, request))
                // 화면 밖 완료를 버렸다면 다시 가시화됐을 때 캐시를 요청할 수 있어야 한다.
                CancelFolderSizeRequests(request.Owner);
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (!FolderSizeRequestCurrent(vm, request, session, cancellation))
            {
                if (_folderSizeRequests.TryGetValue(vm, out var current) && ReferenceEquals(current, request))
                    CancelFolderSizeRequests(request.Owner);
                return;
            }
            var now = DateTimeOffset.UtcNow;
            vm.SetFolderSize(new(0, ExplorerSizeStatus.Unavailable, new(MetadataUnavailable: 1), now, now));
        }
    }
}
