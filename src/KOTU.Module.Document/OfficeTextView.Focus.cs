using KOTU.Core.Contracts;
using KOTU.Input;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KOTU.Module.Document;

public sealed partial class OfficeTextView
{
    private UIElement? _hwpFocusBar;

    private void InitializeHwpFocus()
    {
        SetHwpFocusBar(_bottomOverlay as UIElement ?? BottomBar);
        PageHost.GotFocus += OnInitialPageFocus;
        PageControls.RegisterPointerCommand(() => FocusHwpReader(initial: false));
        ViewMode.Click += OnHwpButtonClick;
        CopyButton.Click += OnHwpButtonClick;
        TextSmaller.Click += OnHwpButtonClick;
        TextLarger.Click += OnHwpButtonClick;
    }

    private void OnInitialPageFocus(object sender, RoutedEventArgs args)
    {
        if (XamlRoot is not { } root) return;
        var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
        if (ReadOnlyFindBar.Within(focused, PageHost.Content as WebView2))
        {
            // 최초 진입 후에는 Shift+Tab이 호스트를 거쳐 다시 본문으로 돌아오지 않게 한다.
            PageHost.GotFocus -= OnInitialPageFocus;
            PageHost.IsTabStop = false;
            return;
        }
        // 창이 첫 쪽 표시보다 늦게 활성화되면 WebView 대신 그 컨테이너가 초점을 받는다.
        if (!ReferenceEquals(focused, PageHost)) return;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!_closed && _showPages && PageHost.IsTabStop && ReferenceEquals(XamlRoot, root) &&
                ReferenceEquals(FocusManager.GetFocusedElement(root), PageHost)) FocusHwpReader(initial: true);
        });
    }

    private void OnHwpButtonClick(object sender, RoutedEventArgs args)
    {
        if (sender is not Button { FocusState: FocusState.Pointer }) return;
        FocusHwpReader(initial: false);
        if (!ReferenceEquals(sender, ViewMode) || _showPages || XamlRoot is not { } root) return;

        // 표시 직후 가상 목록의 첫 항목이 아직 없으면 같은 클릭이 유지되는 동안 한 번만 보정한다.
        bool Current() => !_closed && !_showPages && IsLoaded && ReferenceEquals(XamlRoot, root) &&
            ViewMode.FocusState == FocusState.Pointer && ReferenceEquals(FocusManager.GetFocusedElement(root), ViewMode);
        if (!Current()) return;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (!Current()) return;
            if (TextList.ItemsPanelRoot is not { Children.Count: > 0 }) TextList.UpdateLayout();
            if (Current()) FocusHwpReader(initial: false);
        });
    }

    // 빈 곳은 모듈 바 바깥의 셸 배경이나 All Readable의 여백에 맞을 수 있다.
    private void SetHwpFocusBar(UIElement? bar)
    {
        if (_hwpFocusBar is { } previous) previous.Tapped -= OnHwpBarTapped;
        _hwpFocusBar = bar;
        if (bar is not null) bar.Tapped += OnHwpBarTapped;
    }

    private void OnHwpBarTapped(object sender, TappedRoutedEventArgs args)
    {
        if (args.Handled || _hwpFocusBar is not { } bar || !ReferenceEquals(sender, bar)) return;
        if (HwpBarFocus.IsBackground(args.OriginalSource as DependencyObject, bar, VisualTreeHelper.GetParent, IsBarControl))
            FocusHwpReader(initial: false);
    }

    private bool IsBarControl(DependencyObject node) =>
        node is ButtonBase or TextBox or PasswordBox or RichEditBox or TextBlock { IsTextSelectionEnabled: true } ||
        node is Control { IsTabStop: true } and not UserControl ||
        node is FrameworkElement { Tag: HotkeySupport.PassThroughTag } ||
        ReferenceEquals(node, DriveStripHost) || ReferenceEquals(node, FilenameFilterSlot);

    private bool IsNeutralFocus(DependencyObject? focused) =>
        HwpBarFocus.IsNeutral(focused, PageHost, keyboard: focused is Control { FocusState: FocusState.Keyboard },
            shellOrOwner: focused is FrameworkElement { Tag: HotkeySupport.NeutralShellFocusTag } ||
                (focused is IBottomOverlayConsumer && ReadOnlyFindBar.Within(this, focused)));

    private void FocusHwpReader(bool initial)
    {
        if (_closed || !IsLoaded || XamlRoot is not { } root || _hwpFocusBar is not { } bar ||
            !ReadOnlyFindBar.Within(BottomBar, bar) || !ReadOnlyFindBar.Within(this, root.Content)) return;
        var focused = FocusManager.GetFocusedElement(root) as DependencyObject;
        // 첫 쪽이 늦게 도착해도 사용자가 Tab으로 고른 컨트롤이나 검색란의 초점을 바꾸지 않는다.
        if (initial && !IsNeutralFocus(focused)) return;
        if (!OfficeFindBar.CanFocusDocument(root, focused)) return;
        if (!initial) OfficeFindBar.ObserveBodyInteraction();
        if (_showPages) _pages?.FocusDocument(fromBar: !initial);
        else TextList.Focus(FocusState.Programmatic);
    }
}
