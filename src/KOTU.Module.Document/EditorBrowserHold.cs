using System.Runtime.CompilerServices;
using KOTU.DocumentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace KOTU.Module.Document;

/// <summary>
/// 마지막 WebView2를 닫자마자 새로 만들면 브라우저 종료 대기와 겹칠 수 있다.
/// 문서와 독립된 빈 컨트롤 하나만 같은 창에 두고, 짧은 재열기 유예 뒤 닫는다.
/// 이 최적화의 실패는 실제 편집기의 초기화·복구 경로에 전달하지 않는다.
/// </summary>
internal sealed class EditorBrowserHold
{
    private static readonly ConditionalWeakTable<Grid, EditorBrowserHold> Hosts = new();
    private readonly Grid _root;
    private readonly EditorBrowserLifetime _lifetime = new();
    private WebView2? _blank;
    private CancellationTokenSource? _idle;

    private EditorBrowserHold(Grid root)
    {
        _root = root;
        root.Unloaded += OnRootUnloaded;
    }

    public static EditorBrowserHold? Enter(XamlRoot? root)
    {
        try
        {
            if (root?.Content is not Grid { IsLoaded: true } grid) return null;
            var hold = Hosts.GetValue(grid, static owner => new EditorBrowserHold(owner));
            if (!hold._lifetime.Enter()) return null;
            hold._idle?.Cancel();
            return hold;
        }
        catch (Exception) { return null; }
    }

    public void Prepare()
    {
        if (!_lifetime.TryPrepare()) return;
        try
        {
            if (!_root.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, PrepareAsync)) Close();
        }
        catch (Exception) { Close(); }
    }

    private async void PrepareAsync()
    {
        if (_lifetime.Closed) return;
        try
        {
            if (!_root.IsLoaded) { Close(); return; }
            var blank = _blank = new WebView2
            {
                IsTabStop = false, IsHitTestVisible = false, AllowFocusOnInteraction = false,
                Width = 2, Height = 2, Opacity = 0
            };
            AutomationProperties.SetAccessibilityView(blank, AccessibilityView.Raw);
            _root.Children.Add(blank);
            await blank.EnsureCoreWebView2Async();
            if (_lifetime.Closed) return;
            if (blank.CoreWebView2 is not { } core) { Close(); return; }
            // 탐색, 가상 호스트 매핑, 본문·메시지 교환을 하지 않는다.
            core.Settings.IsScriptEnabled = false;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreHostObjectsAllowed = false;
            core.NavigationStarting += BlockNavigation;
            core.ProcessFailed += OnProcessFailed;
        }
        catch (Exception) { Close(); }
    }

    public async void Leave(bool successful)
    {
        var ticket = _lifetime.Leave(successful);
        if (_lifetime.Closed) { Close(); return; }
        if (ticket is null) return;
        using var idle = _idle = new CancellationTokenSource();
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(5), idle.Token);
            if (_lifetime.TryExpire(ticket.Value)) Close();
        }
        catch (OperationCanceledException) { }
        finally { if (ReferenceEquals(_idle, idle)) _idle = null; }
    }

    private static void BlockNavigation(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args) =>
        args.Cancel = true;
    private void OnProcessFailed(CoreWebView2 sender, CoreWebView2ProcessFailedEventArgs args) => Close();
    private void OnRootUnloaded(object sender, RoutedEventArgs args) => Close();

    private void Close()
    {
        _lifetime.Close();
        if (!Hosts.TryGetValue(_root, out var owner) || !ReferenceEquals(owner, this)) return;
        Hosts.Remove(_root);
        _idle?.Cancel();
        _root.Unloaded -= OnRootUnloaded;
        var blank = _blank;
        _blank = null;
        if (blank is null) return;
        try
        {
            if (blank.CoreWebView2 is { } core)
            {
                core.NavigationStarting -= BlockNavigation;
                core.ProcessFailed -= OnProcessFailed;
            }
        }
        catch (Exception) { /* 런타임 종료 중 */ }
        try { _root.Children.Remove(blank); } catch (Exception) { /* 창이 이미 닫힘 */ }
        try { blank.Close(); } catch (Exception) { /* 런타임 종료 중 */ }
    }
}
