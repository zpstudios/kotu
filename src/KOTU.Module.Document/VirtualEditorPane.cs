using System.Text.Json;
using KOTU.DocumentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace KOTU.Module.Document;

/// <summary>로컬 편집기 세션. 문서 버퍼만 소유하며 네이티브 TextBox를 복제하지 않는다.</summary>
internal sealed partial class VirtualEditorPane : UserControl
{
    private const string Origin = "https://kotu-editor.invalid";
    private readonly EditorRequestRegistry _requests;
    private readonly EditorMessageAssembler _messages;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource<bool> _layout = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private EditorStartupDeadline? _startup;
    private Task? _browserCreation;
    private WebView2? _view;
    private EditorBrowserHold? _browser;
    private readonly EditorSurfaceLifetime _surfaceLifetime = new();
    private bool _closed => _surfaceLifetime.IsReleased;
    private bool _failed => _surfaceLifetime.IsFailed;
    private readonly EditorFreezeOwnership _freeze = new();
    public VirtualDocumentBuffer Buffer { get; }
    public bool IsReady { get; private set; }
    public bool HasActivated { get; private set; }
    public bool HasAcceptedEdits => Buffer.Version > 1;
    public bool IsFrozen => _freeze.Owner is not null;
    public long? FreezeOwner => _freeze.Owner;
    public bool IsFailed => _failed;
    public readonly record struct EditorViewport(double Top, double Left, double Width, double Height);
    public EditorViewport Viewport { get; private set; }
    public long SelectionGeneration { get; private set; }
    public long FocusStateSequence { get; private set; }
    private bool _disconnectedTextArea;
    public event Action<IReadOnlyList<EditorDelta>>? Changed;
    public event Action? StateChanged;
    public event Action<string>? Shortcut;
    public event Action<int>? ZoomRequested;
    public event Action<string>? Failed;
    public event Action<string>? ActionFailed;
    public event Action? FocusSurfaceLoaded;
    public event Action? FocusSurfaceLost;

    public VirtualEditorPane(string text)
    {
        Buffer = new(text);
        _requests = new(Buffer.Epoch);
        _messages = new(Buffer.Epoch);
        // 초기 단계의 실패·닫기 때는 뒤의 신호를 기다리는 호출자가 없을 수도 있다.
        EditorStartupDeadline.ObserveFailure(_ready.Task);
        EditorStartupDeadline.ObserveFailure(_loaded.Task);
        Tag = KOTU.Input.HotkeySupport.VirtualTextInputTag;
        IsTabStop = false;
        SizeChanged += OnSizeChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        _surfaceLifetime.Attach();
        if (FocusSurfaceAttached) FocusSurfaceLoaded?.Invoke();
    }

    private void OnViewLoaded(object sender, RoutedEventArgs args)
    {
        if (FocusSurfaceAttached) FocusSurfaceLoaded?.Invoke();
    }
    private void OnViewLostFocus(object sender, RoutedEventArgs args) => FocusSurfaceLost?.Invoke();
    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        _surfaceLifetime.Detach();
        _editMenu?.Hide();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        if (ActualWidth > 0 && ActualHeight > 0) _layout.TrySetResult(true);
    }

    public async Task<bool> LoadAsync(bool readOnly, object visual, CancellationToken cancellationToken = default)
    {
        if (_closed || _failed || HasActivated || _startup is not null) return false;
        using var startup = new EditorStartupDeadline(_lifetime.Token, cancellationToken);
        _startup = startup;
        try
        {
            var token = startup.Token;
            startup.Check();
            var files = Task.Run(() =>
            {
                // SDK publish와 WinUI 참조 콘텐츠 복사는 서로 다른 고정 배치 경로를 사용한다.
                var folder = Path.Combine(AppContext.BaseDirectory, "VirtualEditor");
                if (!Directory.Exists(folder)) folder = Path.Combine(AppContext.BaseDirectory, "KOTU.Module.Document", "VirtualEditor");
                foreach (var name in new[] { "index.html", "editor.js", "editor.css", "editor.worker.js", "codicon.ttf" })
                    if (!File.Exists(Path.Combine(folder, name))) return null;
                return folder;
            }, token);
            EditorStartupDeadline.ObserveFailure(files);
            // 파일 검사와 최초 배치를 함께 시작한다. 배치가 먼저 끝나면 브라우저도 준비하되
            // 파일 검사를 통과하기 전에는 호스트를 연결하거나 페이지를 열지 않는다.
            await Task.Yield();
            startup.Check();
            if (ActualWidth > 0 && ActualHeight > 0) _layout.TrySetResult(true);
            var layout = _layout.Task;
            if (await Task.WhenAny(files, layout).WaitAsync(token) == files && await files is null) return false;
            await layout.WaitAsync(token);
            startup.Check();
            if (_closed || _failed) return false;
            _browser = EditorBrowserHold.Enter(XamlRoot);
            _view = new WebView2 { DefaultBackgroundColor = Microsoft.UI.Colors.Transparent,
                Tag = KOTU.Input.HotkeySupport.VirtualTextInputTag };
            _view.Loaded += OnViewLoaded;
            _view.LostFocus += OnViewLostFocus;
            Content = _view;
            startup.Check();
            if (_closed || _failed || _view is null) return false;
            var browser = _view.EnsureCoreWebView2Async().AsTask();
            _browserCreation = browser;
            var assets = await InitialEditorText.WaitForStartupAsync(files, browser, token);
            _browserCreation = null;
            startup.Check();
            if (_closed || _failed || _view?.CoreWebView2 is not { } core) return false;
            var settings = core.Settings;
            settings.IsScriptEnabled = true;
            settings.IsWebMessageEnabled = true;
            settings.AreDefaultScriptDialogsEnabled = false;
            settings.AreDefaultContextMenusEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsPinchZoomEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.AreHostObjectsAllowed = false;
            core.SetVirtualHostNameToFolderMapping("kotu-editor.invalid", assets, CoreWebView2HostResourceAccessKind.DenyCors);
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            core.WebResourceRequested += OnResourceRequested;
            core.NavigationStarting += OnNavigationStarting;
            core.NavigationCompleted += OnNavigationCompleted;
            core.NewWindowRequested += OnNewWindow;
            core.PermissionRequested += OnPermission;
            core.DownloadStarting += OnDownload;
            core.ProcessFailed += OnProcessFailed;
            core.WebMessageReceived += OnMessage;
            startup.Check();
            core.Navigate(Origin + "/index.html#" + Buffer.Epoch);
            startup.Check();
            // 초기 모델은 아직 입력을 받지 않는다. UI에서 고정한 값만 넘겨 큰 본문 JSON을
            // 페이지 준비 중에 만든다. ready 신호와 기존 수명 확인을 거친 뒤에만 전송한다.
            var load = new { kind = "load", epoch = Buffer.Epoch, text = Buffer.Text, readOnly, visual };
            var packet = load.text.Length >= 64 * 1024
                ? Task.Run(() => JsonSerializer.Serialize(load), token) : null;
            if (packet is not null) EditorStartupDeadline.ObserveFailure(packet);
            await _ready.Task.WaitAsync(token);
            var json = packet is null ? null : await packet.WaitAsync(token);
            startup.Check();
            _surfaceLifetime.RequestModel();
            if (packet is null) Post(load);
            else PostJson(json!);
            await _loaded.Task.WaitAsync(token);
            startup.Check();
            IsReady = !_closed && !_failed;
            if (IsReady)
            {
                // 준비된 표면은 편집 허용 전에 focus를 먼저 큐에 넣는다. 응답은 기다리지 않는다.
                if (FocusSurfaceAttached) FocusSurfaceLoaded?.Invoke();
                // WinUI Focus의 동기 콜백에서 문서가 교체·해제되거나 초기화가 실패할 수 있다.
                if (_closed || _failed || !IsReady) return false;
                startup.Check();
                Post(new { kind = "activate", epoch = Buffer.Epoch });
                if (_closed || _failed || !IsReady) return false;
                HasActivated = true;
                _startup = null;
                _browser?.Prepare();
            }
            return IsReady;
        }
        catch (Exception ex) { if (!_closed) Fail(ex.Message); return false; }
        finally { _startup = null; }
    }

    private void OnNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        args.Cancel = _closed || _failed || _startup is not { Expired: false } || _ready.Task.IsCompleted ||
            args.Uri != Origin + "/index.html#" + Buffer.Epoch;
        if (!args.Cancel) _surfaceLifetime.BeginNavigation(args.NavigationId);
    }

    private void OnNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        if (_closed || _failed || _startup is not { Expired: false }) return;
        // 실패가 확정되면 ready 시간 제한을 기다리지 않는다. 컨트롤 해제는 LoadAsync에서 한다.
        if (!args.IsSuccess)
        {
            if (_surfaceLifetime.NavigationFailed(args.NavigationId, success: false))
                _ready.TrySetException(new InvalidOperationException("The local editor page could not open."));
            return;
        }
        if (_surfaceLifetime.BeginReadyProbe(args.NavigationId, _ready.Task.IsCompleted))
            _ = ProbeReadyAsync(sender, args.NavigationId);
    }

    private async Task ProbeReadyAsync(CoreWebView2 core, ulong navigation)
    {
        try
        {
            if (core.Source != Origin + "/index.html#" + Buffer.Epoch) return;
            // NavigationCompleted와 WebMessageReceived 사이에는 순서 보장이 없다.
            // 같은 페이지의 메시지끼리만 순서를 비교한다. 호스트는 탐색 번호 외에 아무 값도 보내지 않는다.
            var id = navigation.ToString(System.Globalization.CultureInfo.InvariantCulture);
            await core.ExecuteScriptAsync(
                "chrome.webview.postMessage({kind:'page-complete',epoch:location.hash.slice(1),navigation:'" + id + "'})");
        }
        catch (Exception) { /* 표식도 보내지 못하면 기존 단일 시한을 따른다. */ }
    }

    private void OnNewWindow(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args) => args.Handled = true;
    private void OnPermission(CoreWebView2 sender, CoreWebView2PermissionRequestedEventArgs args) => args.State = CoreWebView2PermissionState.Deny;
    private void OnDownload(CoreWebView2 sender, CoreWebView2DownloadStartingEventArgs args) => args.Cancel = true;
    private void OnProcessFailed(CoreWebView2 sender, CoreWebView2ProcessFailedEventArgs args) => Fail("The editor process stopped. Keep this document open; the received text is retained for recovery.");
    private static bool IsPage(string source) => Uri.TryCreate(source, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.Host == "kotu-editor.invalid" && uri.IsDefaultPort &&
        uri.AbsolutePath == "/index.html" && uri.Query.Length == 0 && uri.UserInfo.Length == 0;
    private void OnResourceRequested(CoreWebView2 sender, CoreWebView2WebResourceRequestedEventArgs args)
    {
        var allowed = Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri) &&
            uri.Scheme == "https" && uri.Host == "kotu-editor.invalid" && uri.IsDefaultPort &&
            uri.Query.Length == 0 && uri.UserInfo.Length == 0 &&
            uri.AbsolutePath is "/index.html" or "/editor.js" or "/editor.css" or "/editor.worker.js" or "/codicon.ttf";
        if (!allowed || args.Request.Method != "GET")
            args.Response = sender.Environment.CreateWebResourceResponse(null, 403, "Blocked", "Content-Type: text/plain");
    }

    private void Post(object message) => PostJson(JsonSerializer.Serialize(message));

    private void PostJson(string json)
    {
        _startup?.Check();
        if (_closed || _failed || _view?.CoreWebView2 is not { } core)
            throw new InvalidOperationException("The editor is unavailable. Keep this document open and retry.");
        core.PostWebMessageAsJson(json);
    }

    private void OnMessage(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        if (_closed || _failed || _startup is { Expired: true } || !IsPage(args.Source)) return;
        try
        {
            var json = args.WebMessageAsJson;
            if (json.Length > VirtualDocumentBuffer.MaxMessageChars) throw new InvalidDataException("Editor message limit exceeded.");
            ProcessMessage(json);
        }
        catch (Exception ex) { Fail(ex.Message); }
    }

    private void ProcessMessage(string json)
    {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.GetProperty("epoch").GetString() != Buffer.Epoch) return;
            var kind = root.GetProperty("kind").GetString();
            if (kind == "frame")
            {
                var complete = _messages.Accept(Buffer.Epoch, root.GetProperty("transfer").GetInt64(), root.GetProperty("index").GetInt32(), root.GetProperty("total").GetInt32(), root.GetProperty("data").GetString()!);
                if (complete is not null) ProcessMessage(complete);
                return;
            }
            if (kind == "ready") { _ready.TrySetResult(true); return; }
            if (kind == "page-complete")
            {
                if (root.TryGetProperty("navigation", out var id) && id.ValueKind == JsonValueKind.String &&
                    ulong.TryParse(id.GetString(), out var navigation) &&
                    _surfaceLifetime.MissingReady(navigation, _ready.Task.IsCompleted))
                    _ready.TrySetException(new InvalidOperationException("The local editor script did not start."));
                return;
            }
            if (kind == "load-failed")
            {
                if (_surfaceLifetime.ModelRequested)
                    _loaded.TrySetException(new InvalidOperationException("The local editor could not initialize the document."));
                return;
            }
            if (kind == "loaded")
            {
                if (!_surfaceLifetime.ModelRequested || _loaded.Task.IsCompleted) return;
                Buffer.VerifySnapshot(Buffer.Epoch, root.GetProperty("version").GetInt32(), root.GetProperty("text").GetString()!, false);
                if (root.GetProperty("width").GetDouble() <= 0 || root.GetProperty("height").GetDouble() <= 0)
                    throw new InvalidDataException("The editor has no visible layout.");
                _loaded.TrySetResult(true);
                return;
            }
            if (kind == "state" && _surfaceLifetime.MissingLoaded(_loaded.Task.IsCompleted))
                _loaded.TrySetException(new InvalidOperationException("The editor did not confirm its initial text."));
            if (!_loaded.Task.IsCompletedSuccessfully) return;
            var version = root.GetProperty("version").GetInt32();
            if (kind == "change")
            {
                _disconnectedTextArea = false;
                var items = root.GetProperty("changes");
                if (items.GetArrayLength() > VirtualDocumentBuffer.MaxChanges) throw new InvalidDataException("Too many editor changes.");
                var changes = items.EnumerateArray().Select(c => new EditorDelta(c.GetProperty("offset").GetInt32(), c.GetProperty("length").GetInt32(), c.GetProperty("text").GetString()!)).ToArray();
                Buffer.Apply(Buffer.Epoch, version, changes);
                Changed?.Invoke(changes);
            }
            else if (kind == "state")
            {
                var selectionGeneration = root.GetProperty("selectionGeneration").GetInt64();
                if (selectionGeneration < SelectionGeneration) throw new InvalidDataException("Invalid selection generation.");
                SelectionGeneration = selectionGeneration;
                Buffer.SetState(Buffer.Epoch, version, new(root.GetProperty("anchor").GetInt32(), root.GetProperty("position").GetInt32(), root.GetProperty("line").GetInt32(), root.GetProperty("column").GetInt32()), root.GetProperty("composing").GetBoolean());
                // blur 이외의 다음 상태(특히 focus·조합)는 앞선 연결 상실을 즉시 무효화한다.
                FocusStateSequence++;
                _disconnectedTextArea = version == Buffer.Version && !Buffer.IsComposing && !IsFrozen &&
                    _editMenu?.IsOpen != true && root.TryGetProperty("disconnectedTextArea", out var blur) &&
                    blur.ValueKind == JsonValueKind.True;
                var viewport = root.GetProperty("viewport");
                Viewport = new(viewport.GetProperty("top").GetDouble(), viewport.GetProperty("left").GetDouble(), viewport.GetProperty("width").GetDouble(), viewport.GetProperty("height").GetDouble());
                StateChanged?.Invoke();
            }
            else if (kind == "zoom")
            {
                var steps = root.GetProperty("steps").GetInt32();
                if (steps is >= -100 and <= 100) ZoomRequested?.Invoke(steps);
            }
            else if (kind == "panel-shortcut") HandlePanelShortcut(root);
            else if (kind == "fullscreen-shortcut") HandleFullscreenShortcut(root);
            else if (kind == "shortcut") Shortcut?.Invoke(root.GetProperty("key").GetString()!);
            else if (kind == "context") { _disconnectedTextArea = false; ShowEditMenu(root); }
            else if (kind == "clipboard") _ = HandleClipboardAsync(root.Clone());
            else if (kind == "response")
            {
                var id = root.GetProperty("id").GetInt64();
                if (!_requests.TryGet(Buffer.Epoch, id, out var request) || request is null) return;
                if (root.TryGetProperty("error", out var error))
                { _requests.Complete(Buffer.Epoch, id, version, null, error.GetString()); return; }
                EditorSnapshot? snapshot = null;
                if (request.Kind is "snapshot" or "freeze")
                {
                    snapshot = Buffer.VerifySnapshot(Buffer.Epoch, version, root.GetProperty("text").GetString()!, root.GetProperty("frozen").GetBoolean());
                    if (request.Kind == "freeze" && !snapshot.Frozen) throw new InvalidDataException("Editor did not freeze.");
                }
                _requests.Complete(Buffer.Epoch, id, version, snapshot);
            }
    }

    private async Task<EditorSnapshot?> RequestAsync(string kind, object? payload, int expectedVersion, CancellationToken cancellationToken)
    {
        if (_closed || _failed || (_startup is null && !HasActivated)) throw new OperationCanceledException();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token);
        // 초기화는 LoadAsync 한 곳에서 끝낸다. 완료된 뒤의 명령은 자체 응답 시한만 적용한다.
        if (_startup is { } opening)
        {
            using var waiting = CancellationTokenSource.CreateLinkedTokenSource(opening.Token, linked.Token);
            await _loaded.Task.WaitAsync(waiting.Token);
            waiting.Token.ThrowIfCancellationRequested();
        }
        linked.Token.ThrowIfCancellationRequested();
        _startup?.Check();
        var request = _requests.Begin(kind, expectedVersion);
        try
        {
            Post(new { kind, epoch = Buffer.Epoch, id = request.Id, expectedVersion, payload });
            var snapshot = await request.Completion.Task.WaitAsync(TimeSpan.FromSeconds(5), linked.Token);
            if (kind == "freeze") _freeze.Acquire(request.Id);
            return snapshot;
        }
        catch
        {
            // 실패 응답이 늦어도 브라우저의 같은 freeze 소유권을 반드시 해제한다.
            if (kind == "freeze" && !_closed && !_failed)
                Post(new { kind = "release", epoch = Buffer.Epoch, freezeId = request.Id });
            throw;
        }
        finally { _requests.Abandon(request); }
    }

    public async Task<EditorSnapshot> SnapshotAsync(bool freeze, CancellationToken cancellationToken = default) =>
        await RequestAsync(freeze ? "freeze" : "snapshot", null, Buffer.Version, cancellationToken)
        ?? throw new InvalidDataException("The editor returned no snapshot.");

    public async Task ReleaseFreezeAsync(long owner, CancellationToken cancellationToken = default)
    {
        if (!_freeze.Owns(owner)) return;
        await RequestAsync("thaw", new { freezeId = owner }, Buffer.Version, cancellationToken);
        _freeze.Release(owner);
    }

    // 선택/치환은 정확한 버전을 요구한다. 옵션과 포커스는 본문을 변경하지 않는다.
    public Task<EditorSnapshot?> SelectAsync(int anchor, int position, bool reveal, int version, CancellationToken token = default) =>
        RequestAsync("select", new { anchor, position, reveal, selectionGeneration = SelectionGeneration }, version, token);
    public Task<EditorSnapshot?> ReplaceAsync(IReadOnlyList<EditorDelta> edits, int version, CancellationToken token = default,
        int? selectionEnd = null, EditorSelection? expectedSelection = null) =>
        RequestAsync("replace", new { edits = edits.Select(e => new { offset = e.Offset, length = e.Length, text = e.Text }).ToArray(),
            selectionEnd, expectedSelection = expectedSelection is { } selection ? new { anchor = selection.Anchor, position = selection.Position } : null }, version, token);
    public Task<EditorSnapshot?> OptionsAsync(object options, CancellationToken token = default) => RequestAsync("options", options, Buffer.Version, token);
    public Task<EditorSnapshot?> FocusEditorAsync(CancellationToken token = default, Func<bool>? stillCurrent = null)
    {
        token.ThrowIfCancellationRequested();
        if (Buffer.IsComposing) throw new OperationCanceledException();
        var selectionGeneration = SelectionGeneration;
        FocusNativeEditor();
        if (Buffer.IsComposing || selectionGeneration != SelectionGeneration ||
            (stillCurrent is not null && !stillCurrent())) throw new OperationCanceledException();
        return RequestAsync("focus", new { selectionGeneration, returning = stillCurrent is not null }, Buffer.Version, token);
    }

    public bool FocusSurfaceAttached => IsReady && !_closed && !_failed && _surfaceLifetime.IsAttached &&
        Visibility == Visibility.Visible && _view is { IsLoaded: true } view && ReferenceEquals(Content, view) &&
        XamlRoot is not null && ReferenceEquals(view.XamlRoot, XamlRoot);

    public async Task<bool> HasInitialTextFocusAsync()
    {
        if (!OwnsPanelShortcutFocus || _view?.CoreWebView2 is not { } core || !IsPage(core.Source)) return false;
        // focus 응답은 명령 처리만 뜻한다. 고정된 진위식으로 로컬 편집기의 실제 입력 대상만 확인한다.
        var result = await core.ExecuteScriptAsync(
            "document.hasFocus() && document.visibilityState === 'visible' && document.activeElement?.tagName === 'TEXTAREA'");
        return result == "true" && OwnsPanelShortcutFocus;
    }

    public long? TakeDisconnectedTextAreaState()
    {
        var observed = _disconnectedTextArea;
        _disconnectedTextArea = false;
        return observed && _editMenu?.IsOpen != true && _view?.CoreWebView2?.Source == Origin + "/index.html#" + Buffer.Epoch
            ? FocusStateSequence : null;
    }

    public async Task<EditorFocusTarget> ReadReturnFocusAsync()
    {
        if (!OwnsPanelShortcutFocus || _view?.CoreWebView2 is not { } core ||
            core.Source != Origin + "/index.html#" + Buffer.Epoch) return EditorFocusTarget.Other;
        // 로컬 편집기 페이지의 대상 종류만 읽는다. 본문·선택을 읽거나 DOM을 변경하지 않는다.
        var result = await core.ExecuteScriptAsync(
            "document.visibilityState !== 'visible' ? 0 : document.activeElement === document.body ? 1 : " +
            "!document.hasFocus() && document.activeElement?.tagName === 'TEXTAREA' ? 2 : 0");
        return result switch
        {
            "1" => EditorFocusTarget.Body,
            "2" => EditorFocusTarget.DisconnectedTextArea,
            _ => EditorFocusTarget.Other
        };
    }

    private void FocusNativeEditor()
    {
        if (!FocusSurfaceAttached || _view is not { } view)
            throw new OperationCanceledException("The editor is no longer available for focus.");
        // DOM focus does not transfer the native keyboard focus from a WinUI Find field.
        if (!view.Focus(FocusState.Programmatic))
            throw new InvalidOperationException("The editor could not receive keyboard focus. Click the document and retry.");
    }

    private void Fail(string reason)
    {
        if (!_surfaceLifetime.Fail()) return;
        IsReady = false;
        ReleaseBrowser(false);
        _ready.TrySetException(new InvalidOperationException(reason));
        _loaded.TrySetException(new InvalidOperationException(reason));
        _requests.Fail(new InvalidOperationException(reason));
        _messages.Clear();
        Failed?.Invoke(reason);
    }

    public void MarkFailed(string reason) => Fail(reason);

    private void ReleaseBrowser(bool successful)
    {
        var browser = _browser;
        _browser = null;
        browser?.Leave(successful);
    }

    public void Close()
    {
        if (!_surfaceLifetime.Release()) return;
        IsReady = false;
        _editMenu?.Hide();
        _editMenu = null;
        _lifetime.Cancel();
        _requests.Dispose();
        _messages.Clear();
        SizeChanged -= OnSizeChanged;
        Loaded -= OnLoaded;
        Unloaded -= OnUnloaded;
        var view = _view;
        _view = null;
        if (view is not null)
        {
            view.Loaded -= OnViewLoaded;
            view.LostFocus -= OnViewLostFocus;
        }
        var creation = _browserCreation;
        _browserCreation = null;
        if (creation is null && view?.CoreWebView2 is { } core)
        {
            core.WebResourceRequested -= OnResourceRequested;
            core.NavigationStarting -= OnNavigationStarting;
            core.NavigationCompleted -= OnNavigationCompleted;
            core.NewWindowRequested -= OnNewWindow;
            core.PermissionRequested -= OnPermission;
            core.DownloadStarting -= OnDownload;
            core.ProcessFailed -= OnProcessFailed;
            core.WebMessageReceived -= OnMessage;
        }
        Content = null;
        if (view is not null) _ = EditorStartupDeadline.CloseAfterCreationAsync(creation, view.Close);
        ReleaseBrowser(HasActivated && !_failed);
        _lifetime.Dispose();
    }
}
