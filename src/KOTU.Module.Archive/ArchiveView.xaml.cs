using System.Collections.ObjectModel;
using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using KOTU.Core.Settings;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.System;
using KOTU.Core.Contracts;
using KOTU.Core.Threading;
using KOTU.Core.Routing;
using KOTU.Core.Jobs;
using KOTU.Input;

namespace KOTU.Module.Archive;

/// <summary>ListView 한 행. x:Bind용 표시 전용 래퍼.</summary>
public sealed class ArchiveRow
{
    internal ArchiveRow(ArchiveEntryNode node) => Node = node;

    internal ArchiveEntryNode Node { get; }

    public string Name => Node.Name;

    public string Glyph => Node.IsDirectory ? "\uE8B7" : "\uE7C3"; // 폴더 / 문서 아이콘

    public string SizeText => ArchiveEntryTree.FormatSize(Node.Size);

    public string ModifiedText =>
        Node.Modified == default ? string.Empty : Node.Modified.ToString("yyyy-MM-dd HH:mm");
}

/// <summary>
/// 압축 화면. 내부 탐색(브레드크럼/더블클릭 진입/뒤로), 풀기(폴더 선택·여기에 풀기),
/// 새 압축(zip/7z, 드래그&amp;드롭 포함), 암호 재시도, 진행률/취소를 제공한다.
/// 목록 탐색은 뷰 워커, 압축·해제와 그 준비 단계는 앱 작업 워커에서 수행한다 —
/// UI 스레드는 결과만 반영하며 여러 선택의 암호·취소·결과는 작업별로 유지한다.
/// </summary>
public sealed partial class ArchiveView : UserControl, IArchiveDetailsSource, KOTU.Core.Contracts.IContentStateSource,
    IBottomBarProvider, KOTU.Core.Contracts.IDriveStripHost, ITrayStatusProvider, IFileSizeConsumer,
    IContentCloseRequestSource, IContentOpenFailedSource, IContentInfoProvider,
    KOTU.Core.Contracts.IBackgroundJobOwner
{
    /// <summary>아카이브를 열면 셸에 알린다(v0.25.0 — 빈 상태 탐색기 내림·오버레이 기준 갱신).</summary>
    public event Action<string>? ContentOpened;

    /// <summary>
    /// A159: 루트에서 Back 클릭 — 셸에 "콘텐츠를 닫아 달라"고 요청한다(IContentCloseRequestSource).
    /// 셸이 Esc 말단 층(A202)과 같은 실행부(TryCloseContent)로 아카이브를 닫고 탐색기(S1)로 되돌린다.
    /// </summary>
    public event Action? ContentCloseRequested;

    /// <summary>목록 열기 실패 뒤 셸이 선반영한 파일 컨텍스트를 빈 상태로 되돌리도록 알린다.</summary>
    public event Action? ContentOpenFailed;

    /// <summary>트레이 아이콘 표시 값이 바뀌었다(A54) — 열기·작업 시작/진행/종료 시점.</summary>
    public event Action? TrayStatusChanged;

    /// <summary>진행 중인 작업의 진행률(0~1) — 트레이 표기용 사본(A54).</summary>
    private double _operationProgress;

    /// <summary>
    /// 트레이 아이콘 내용(A54): 열림 = 압축 종류 · 압축률(0.00~1.00), 유휴 = "ARC".
    /// <b>압축·해제 작업 중에는 아래 줄이 진행률("45%")</b>로 바뀐다(사용자 사양).
    /// 압축률 = 압축 파일 크기 ÷ 내부 항목 크기 합(ArchiveEntryTree가 이미 계산해 둔 루트 Size).
    /// </summary>
    public TrayStatus GetTrayStatus()
    {
        var kind = _archivePath is { } current ? TrayFormat.Extension(current) : "ARC";
        if (_busy) return TrayStatus.Open(kind, TrayFormat.Percent(_operationProgress));
        if (_archivePath is not { } path || _root is null) return TrayStatus.Idle("ARC");

        var packed = string.Equals(path, _sizePath, StringComparison.OrdinalIgnoreCase) ? _fileSize ?? -1 : -1;
        return TrayStatus.Open(kind, TrayFormat.Ratio(packed, _root.Size));
    }

    private string? _sizePath;
    private long? _fileSize;
    public void SetFileSize(string path, long? bytes) { _sizePath = path; _fileSize = bytes; }

    /// <summary>
    /// 정보 오버레이용 압축 정보 (A329) — 단일 빌더(ArchiveQuickInfo)를 쓴다: 파일 기본 3행 +
    /// 내용 통계(항목 수·폴더 수·원본 크기·압축률). 셸의 선택 조회(SelectionQuickInfo)와
    /// <b>같은 빌더</b>를 써야 열림 축·선택 축 표시가 어긋나지 않는다(A200 원칙).
    /// 종전에는 이 계약 자체가 없어 열림 축이 셸 폴백 4행(File·Size·Modified·Folder)뿐이었고,
    /// 선택 축만 zip 압축률 한 행을 냈다.
    /// 열림 축은 <b>이미 읽어 둔 트리</b>에서 통계를 만들어 넘긴다 — 목록을 다시 읽지 않고,
    /// zip이 아닌 포맷(7z·rar·tar 등)에서도 값이 채워진다(선택 축은 zip만 — A155 사양 승계.
    /// 행 집합은 두 축이 같고 값만 열림 축에서 더 채워진다).
    /// 파일 크기 조회가 I/O라 뷰 워커에서 돌린다(A42·규칙 1.8 — UI 스레드 I/O 금지).
    /// </summary>
    public async Task<IReadOnlyList<ContentInfoItem>?> GetContentInfoAsync()
    {
        if (!_attached || _archivePath is not { } path) return null;
        var generation = _viewGeneration;
        var stats = _root is { } root ? StatsOf(root) : null; // UI 스레드에서 스냅샷(트리는 UI 상태)

        IReadOnlyList<ContentInfoItem> rows;
        try
        {
            rows = await Worker.Run(_ => ArchiveQuickInfo.BuildRows(path, stats), _viewLifetime.Token).WaitAsync(_viewLifetime.Token);
        }
        catch
        {
            return null; // 오버레이 정보는 부가 기능 — 실패하면 셸 기본 정보로 대신한다
        }
        // 그새 다른 압축 파일로 넘어갔으면 버린다(오버레이 seq에 더한 2중 방어 — A328과 같은 규칙).
        return IsCurrent(generation) && _archivePath == path ? rows : null;
    }

    /// <summary>
    /// 트리 전수 순회로 항목 수·폴더 수를 센다 — 원본 크기 합은 루트가 이미 누적해 둔 값
    /// (ArchiveEntryTree.Build의 누적 크기. 트레이 압축률도 같은 값을 쓴다).
    /// 목록 크기만큼의 순회라 UI 스레드에서 돌려도 되는 비용이고, 트리는 UI 스레드 상태라
    /// 워커로 넘기기 전에 여기서 스냅샷을 만든다.
    /// </summary>
    private static ArchiveQuickInfo.ContentStats StatsOf(ArchiveEntryNode root)
    {
        var files = 0;
        var folders = 0;
        var stack = new Stack<ArchiveEntryNode>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            foreach (var child in stack.Pop().Children)
            {
                if (child.IsDirectory)
                {
                    folders++;
                    stack.Push(child);
                }
                else
                {
                    files++;
                }
            }
        }
        return new ArchiveQuickInfo.ContentStats(files, folders, root.Size);
    }

    /// <summary>
    /// 하단 상태바(열기·상태·진행·전체화면)를 뷰에서 떼어 셸 하단 바 한 줄에 얹는다
    /// (v0.40.0 — 열기 버튼이 메뉴 버튼 바로 우측에 오게. 이미지 v0.27.0과 동일 패턴).
    /// 컨트롤 필드 참조는 그대로 유효하다.
    /// </summary>
    public object? TakeBottomBar()
    {
        RootGrid.Children.Remove(StatusBar);
        return StatusBar;
    }

    /// <summary>
    /// A22(v0.108.0): 셸이 만든 공용 드라이브 줄을 하단 바 슬롯에 끼운다.
    /// v0.47.0의 모듈별 드라이브 텍스트(DriveInfoText)를 대체한다.
    /// </summary>
    public void AttachDriveStrip(object strip) => DriveStripHost.Content = strip as UIElement;

    /// <summary>셸 판정(파일이 열려 있지 않음)을 기억하고 실제 표시는 상태 문구와 함께 정한다.</summary>
    public void ShowDriveStrip(bool show)
    {
        _driveStripRequested = show;
        ApplyDriveStrip();
    }

    private bool _driveStripRequested; // 셸이 요청한 표시 여부 (A22)

    /// <summary>
    /// 드라이브 줄과 상태 텍스트는 같은 칸을 쓴다 — 상태 문구가 우선이다.
    /// 아카이브를 여는 중("Reading archive...")·만드는 중에는 아직 파일이 없어 셸은 표시를
    /// 요청하지만, 진행 문구를 가리면 안 되므로 문구가 있는 동안에는 줄을 내린다.
    /// (StatusText.Text는 여러 곳에서 바뀌므로 대입 지점마다 부르지 않고 속성 변경 알림으로 잡는다.)
    /// </summary>
    private void ApplyDriveStrip()
    {
        var show = _driveStripRequested && StatusText.Text.Length == 0;
        DriveStripHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private readonly SevenZipBackend _backend = new();
    private readonly KOTU.Core.Settings.ISettingsService _settings;
    private readonly string? _initialFile;
    private readonly IReadOnlyList<string> _initialPaths;
    private readonly IReadOnlyList<string> _initialArgs;
    private readonly Stack<ArchiveEntryNode> _navStack = new();

    private string? _archivePath;
    private string? _password;          // 마지막으로 성공/입력된 암호 (아카이브 단위로 유지)
    private ArchiveEntryNode? _root;
    private ArchiveEntryNode? _currentFolder;
    private CancellationTokenSource? _cts; // 화면에 속하는 목록 조회만 취소한다.
    private readonly ArchiveJobCoordinator _jobs;
    private CancellationTokenSource _viewLifetime = new();
    private int _viewGeneration;
    private volatile bool _attached;
    private Guid? _activeJobId;
    private readonly List<Guid> _batchJobIds = [];
    private ArchiveBatchPresentation? _batchPresentation;
    private bool _showBatchResults;
    public Guid? ActiveJobId => _jobs.Jobs.GetSnapshots()
        .FirstOrDefault(job => job.IsActive && _batchJobIds.Contains(job.Id))?.Id ?? _activeJobId;
    private ContentDialog? _viewDialog;
    private bool _busy;
    private bool _initialized;
    private ModuleWorker? _worker;      // 압축 목록/해제/생성 전용(A42) — 뷰별 분리

    /// <summary>지연 생성: Unloaded로 정리된 뒤 다시 로드돼도 되살아난다.</summary>
    private ModuleWorker Worker => _worker ??= new ModuleWorker("KOTU archive worker");

    public ObservableCollection<ArchiveRow> Rows { get; } = [];

    public ArchiveView(OpenContext context, KOTU.Core.Settings.ISettingsService settings, ArchiveJobCoordinator jobs)
    {
        InitializeComponent();
        SetupHotkeys(); // A34: 툴바·하단 바 버튼 핫키 + 툴팁 표기
        _settings = settings;
        _jobs = jobs;
        _initialFile = context.FilePath;
        _initialPaths = context.InputPaths.Count > 0 ? context.InputPaths : context.FilePath is { } input ? new[] { input } : [];
        _initialArgs = context.Arguments;
        // A22: 상태 문구가 생기거나 사라지면 드라이브 줄 표시를 다시 판정한다.
        StatusText.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => ApplyDriveStrip());
        // A201(키 감사 수리): 로드 시 자기 포커스 — 7개 모듈 뷰 중 이 뷰만 IsTabStop·자기 포커스가
        // 없어, 뷰 교체 직후(이전 뷰 철거로 포커스가 표류하면) 셸 전역 키(Enter·Esc·F11/F12)가
        // 죽을 수 있었다. 다른 뷰들과 같은 관용구(ImageViewerView 등 — IsTabStop은 XAML에서 설정).
        Loaded += (_, _) =>
        {
            _attached = true;
            _viewGeneration++;
            if (_viewLifetime.IsCancellationRequested)
            {
                _viewLifetime.Dispose();
                _viewLifetime = new CancellationTokenSource();
            }
            _jobs.Jobs.Changed -= OnJobsChanged;
            _jobs.Jobs.Changed += OnJobsChanged;
            UpdateObservedJob();
            if (_batchPresentation is { } presentation)
            {
                foreach (var item in presentation.Items)
                    _ = ObserveBatchCompletionAsync(item.Id, presentation, _viewGeneration, _viewLifetime.Token);
            }
            Focus(FocusState.Programmatic);
        };
        Loaded += OnLoaded;
        Unloaded += (_, _) =>
        {
            _attached = false;
            _viewGeneration++;
            _jobs.Jobs.Changed -= OnJobsChanged;
            _viewLifetime.Cancel(); // 관찰만 끝낸다. 앱 수명의 압축 작업은 취소하지 않는다.
            ClosePreview();
            _cts?.Cancel();
            _viewDialog?.Hide();
            _viewDialog = null;
            _password = null;
            if (_root is null && _activeJobId is null && _batchPresentation is null) _initialized = false;
            _busy = false;
            _worker?.Dispose(); // 화면 전용 조회가 끝나면 워커가 종료한다.
            _worker = null;
        };
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_attached || _initialized) return;
        _initialized = true;

        if (_initialFile is not { } path)
        {
            UpdateToolbarState();
            return;
        }

        // 탐색기 우클릭 동사 처리
        if (_initialArgs.Contains(KOTU.Core.Cli.LaunchRequest.CompressToken))
        {
            // 대상은 압축 파일이 아니라 압축할 원본 — 목록을 읽지 말고 바로 새 압축 흐름으로.
            UpdateToolbarState();
            await StartCreateFlowAsync(_initialPaths, use7z: null);
            return;
        }

        if (_initialArgs.Contains(KOTU.Core.Cli.LaunchRequest.ExtractHereToken) ||
            _initialArgs.Contains(KOTU.Core.Cli.LaunchRequest.ExtractToFolderToken))
        {
            _showBatchResults = true;
            await RunExtractManyAsync(_initialPaths,
                _initialArgs.Contains(KOTU.Core.Cli.LaunchRequest.ExtractToFolderToken));
            return;
        }
        await LoadArchiveAsync(path);
    }

    // ---------- 아카이브 열기 / 목록 ----------

    public event Action<OpenedArchiveDetails>? ArchiveDetailsAvailable;

    private async Task LoadArchiveAsync(string path)
    {
        if (_busy || !_attached) return;
        var generation = _viewGeneration;
        var backend = _backend;
        ClearOpenedArchive();

        while (true)
        {
            try
            {
                var password = _password;
                IReadOnlyList<ArchiveEntry> entries = [];
                ExplorerFileIdentity? identity = null;
                var ok = await RunOperationAsync("Reading archive...", (progress, cancellation) =>
                {
                    var before = ExplorerFileIdentity.ReadLocal(path, false, cancellation);
                    entries = backend.List(path, password);
                    cancellation.ThrowIfCancellationRequested();
                    var after = ExplorerFileIdentity.ReadLocal(path, false, cancellation);
                    if (before is not null && before == after) identity = before;
                    progress.Report(1);
                });
                if (!IsCurrent(generation)) return;
                if (!ok)
                {
                    CompleteOpenFailure(generation, "Canceled");
                    return;
                }

                _archivePath = path;
                _previewIdentity = identity;
                _root = ArchiveEntryTree.Build(entries);
                _navStack.Clear();
                _currentFolder = _root;
                RefreshRows();
                StatusText.Text = $"{Path.GetFileName(path)} · {ArchiveEntryTree.FormatSize(_root.Size)} total";
                ContentOpened?.Invoke(path); // 셸 동기화 (v0.25.0) — A22: 셸이 드라이브 줄을 내린다
                if (IsCurrent(generation) && identity is not null && _root.Size > 0)
                    ArchiveDetailsAvailable?.Invoke(new(path, identity, _root.Size));
                TrayStatusChanged?.Invoke(); // A54: 트레이 = 압축 종류 · 압축률
                return;
            }
            catch (ArchivePasswordException)
            {
                if (!IsCurrent(generation)) return;
                var entered = await PromptPasswordAsync();
                if (!IsCurrent(generation)) return;
                if (entered is null)
                {
                    CompleteOpenFailure(generation, "Canceled");
                    return;
                }
                _password = entered;
            }
            catch (Exception ex)
            {
                if (IsCurrent(generation))
                {
                    CompleteOpenFailure(generation, "Failed to open: " + ex.Message);
                }
                return;
            }
        }
    }

    /// <summary>현재 열기 시도의 실패 상태를 확정한 뒤 셸에 정확히 한 번 알린다.</summary>
    private void CompleteOpenFailure(int generation, string status)
    {
        if (!IsCurrent(generation)) return;
        StatusText.Text = status;
        ClearOpenedArchive();
        ContentOpenFailed?.Invoke();
    }

    /// <summary>열기에 실패하거나 사용자가 취소했을 때 열린 압축 상태와 도구를 빈 상태로 되돌린다.</summary>
    private void ClearOpenedArchive()
    {
        _archivePath = null;
        _password = null;
        _root = null;
        _currentFolder = null;
        _navStack.Clear();
        RefreshRows();
        TrayStatusChanged?.Invoke();
    }

    private void RefreshRows()
    {
        ClosePreview();
        Rows.Clear();
        ArchiveHeaderInfo? header = null;
        if (_currentFolder is { } folder)
        {
            var folders = 0;
            foreach (var child in folder.Children)
            {
                if (child.IsDirectory) folders++;
                Rows.Add(new ArchiveRow(child));
            }
            if (!_showBatchResults && _archivePath is { } path)
                header = ArchiveHeaderInfo.Create(path, folder, folders);
        }
        PlaceholderText.Visibility = _root is null ? Visibility.Visible : Visibility.Collapsed;
        SetArchiveHeader(header);
        UpdateToolbarState();
    }

    private void SetArchiveHeader(ArchiveHeaderInfo? header)
    {
        BreadcrumbText.Visibility = header is null ? Visibility.Visible : Visibility.Collapsed;
        if (!_showBatchResults) BreadcrumbText.Text = string.Empty;
        ArchiveLocationText.Text = header?.Location ?? string.Empty;
        ArchiveSummaryText.Text = header?.Summary ?? string.Empty;
        ToolTipService.SetToolTip(ArchiveHeader, header is null ? null : $"{header.Location}\n{header.Summary}");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ArchiveLocationText, ArchiveLocationText.Text);
        ArchiveHeader.Visibility = header is null ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---------- 폴더 탐색 ----------

    private void EnterFolder(ArchiveEntryNode folder)
    {
        if (_currentFolder is null) return;
        _navStack.Push(_currentFolder);
        _currentFolder = folder;
        RefreshRows();
    }

    /// <summary>
    /// A159(A296에서 하단 바로 이동): Back 버튼 클릭 — 폴더 안이면 한 층 위(NavigateBack),
    /// 루트(내부 백스택 소진)면 셸에 콘텐츠 닫기를 요청한다(Esc 말단 층과 같은 결과 —
    /// 아카이브가 없는 빈 상태에서는 셸 쪽 실행부가 무동작이라 요청을 그냥 흘려도 안전하다).
    /// U 키(A34)는 이 분기를 타지 않고 NavigateBack만 부른다 — '위로'는 루트 특례가 없는 것이
    /// 사양이라(스택이 비면 무동작) 클릭과 키의 말단 동작이 다르다.
    /// </summary>
    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (_previewRow is not null) ClosePreview();
        else if (_navStack.Count > 0) NavigateBack();
        else ContentCloseRequested?.Invoke();
    }

    /// <summary>상위 폴더로. U 키(A34)와 폴더 안에서의 Back 클릭이 공유한다(루트 분기는 OnBackClick).</summary>
    private void NavigateBack()
    {
        if (_navStack.Count == 0) return;
        _currentFolder = _navStack.Pop();
        RefreshRows();
    }

    private async void OnEntryDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if ((e.OriginalSource as FrameworkElement)?.DataContext is not ArchiveRow row) return;
        e.Handled = true;

        if (row.Node.IsDirectory)
            EnterFolder(row.Node);
        else
            await OpenEntryExternallyAsync(row.Node);
    }

    /// <summary>파일 항목 더블클릭: 임시 폴더에 그 항목만 풀고 OS 기본 앱으로 연다.</summary>
    private async Task OpenEntryExternallyAsync(ArchiveEntryNode node)
    {
        if (_busy || !_attached || _archivePath is null) return;

        var generation = _viewGeneration;
        var tempDir = Path.Combine(Path.GetTempPath(), "KOTU", "Archive", Guid.NewGuid().ToString("N"));
        var extracted = Path.Combine(tempDir, node.FullPath.Replace('/', Path.DirectorySeparatorChar));
        if (!await ExtractWithRetryAsync(tempDir, [node.FullPath], "Opening...", extracted, openEntry: true) ||
            !IsCurrent(generation)) return;
        try
        {
            var opened = await Task.Run(() =>
            {
                if (!IsCurrent(generation) || !File.Exists(extracted)) return false;
                // 셸 연결 프로그램 호출도 워커에서 한다. 대기 중 내려간 화면은 실행하지 않는다.
                if (!IsCurrent(generation)) return false;
                Process.Start(new ProcessStartInfo(extracted) { UseShellExecute = true });
                return true;
            });
            if (!IsCurrent(generation)) return;
            StatusText.Text = opened ? "Opened with the default app: " + node.Name : "Extracted file not found: " + node.Name;
        }
        catch
        {
            if (IsCurrent(generation)) StatusText.Text = "Could not launch the default app. The extracted file remains available in Jobs.";
        }
    }

    // ---------- 해제 ----------

    private async void OnExtractToClick(object sender, RoutedEventArgs e) => await ExtractToAsync();

    /// <summary>"폴더를 골라 풀기" 실행. 버튼과 T 키(A34)가 공유한다.</summary>
    private async Task ExtractToAsync()
    {
        if (_busy || !_attached || _archivePath is null) return;

        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.Downloads };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, GetHwnd());
        var generation = _viewGeneration;
        var folder = await picker.PickSingleFolderAsync();
        if (!IsCurrent(generation)) return;
        if (folder is null) return;

        // 마지막 풀기(저장) 위치를 설정에 기억 (v0.55.0 사용자 요청)
        _settings.Set("archive.lastExtractDir", folder.Path);
        _settings.RequestSave();

        if (await ExtractWithRetryAsync(folder.Path, SelectedEntryPaths(), "Extracting..."))
        {
            StatusText.Text = "Extracted: " + folder.Path;
            // 성공한 일반 해제는 작업 조정자가 결과 위치를 탐색기로 한 번 연다.
        }
    }

    private async void OnExtractHereClick(object sender, RoutedEventArgs e) => await ExtractHereAsync();

    /// <summary>"여기에 풀기" 실행. 버튼과 탐색기 우클릭 동사가 공유한다.</summary>
    private async Task ExtractHereAsync(bool forceFolder = false)
    {
        if (_busy || !_attached || _archivePath is null || _root is null) return;
        await RunExtractManyAsync([_archivePath], forceFolder, _password);
    }

    private async void OnExtractFolderClick(object sender, RoutedEventArgs e) => await ExtractHereAsync(forceFolder: true);

    private async Task RunExtractManyAsync(IReadOnlyList<string> paths, bool forceFolder, string? password = null)
    {
        if (!_attached || _busy) return;
        var generation = _viewGeneration;
        try
        {
            // await 전에 모두 등록한다. 특정 파일의 암호·실패가 나머지 선택을 지우지 않는다.
            var handles = _jobs.StartExtractMany(paths, forceFolder, password);
            _batchJobIds.Clear();
            _batchJobIds.AddRange(handles.Select(handle => handle.Id));
            var presentation = new ArchiveBatchPresentation(handles, paths);
            _batchPresentation = presentation;
            if (_showBatchResults)
            {
                SetArchiveHeader(null);
                BreadcrumbText.Text = presentation.Summary;
                EntryHeaders.Visibility = Visibility.Collapsed;
                EntryList.Visibility = Visibility.Collapsed;
                PlaceholderText.Visibility = Visibility.Collapsed;
                BatchResults.ItemsSource = presentation.Items;
                BatchResults.Visibility = Visibility.Visible;
            }
            _activeJobId = handles.FirstOrDefault()?.Id;
            SetBusy(true, "Extracting...");
            UpdateObservedJob();
            await Task.WhenAll(handles.Select(handle => ObserveBatchCompletionAsync(handle.Id, presentation,
                generation, _viewLifetime.Token)));
            if (IsCurrent(generation)) UpdateObservedJob();
        }
        catch (OperationCanceledException) { }
        catch (InvalidOperationException ex)
        {
            if (IsCurrent(generation)) StatusText.Text = ex.Message;
        }
    }
    private async Task ObserveBatchCompletionAsync(Guid id, ArchiveBatchPresentation presentation,
        int generation, CancellationToken observation)
    {
        try
        {
            // 서비스 이력 제한과 무관하게 각 task의 최종 스냅샷을 보존한다.
            var result = await presentation.WaitForCompletionAsync(id, observation);
            if (IsCurrent(generation) && ReferenceEquals(_batchPresentation, presentation))
            {
                presentation.Update([result]);
                if (_showBatchResults) BreadcrumbText.Text = presentation.Summary;
            }
        }
        catch (OperationCanceledException) { }
    }

    private void OnBatchCancel(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ArchiveBatchItem item } && item.CanCancel &&
            _batchPresentation?.Items.Contains(item) == true)
            _jobs.Jobs.Cancel(item.Id);
    }

    private async void OnBatchOpenFolder(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ArchiveBatchItem item } || !item.CanOpen ||
            _batchPresentation?.Items.Contains(item) != true) return;
        var presentation = _batchPresentation;
        var generation = _viewGeneration;
        var path = item.ResultPath;
        try
        {
            await Task.Run(() =>
            {
                if (!IsCurrent(generation)) return;
                var folder = Directory.Exists(path) ? path : File.Exists(path) ? Path.GetDirectoryName(path) : null;
                if (folder is null) throw new DirectoryNotFoundException();
                if (IsCurrent(generation)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            });
        }
        catch
        {
            if (IsCurrent(generation) && ReferenceEquals(_batchPresentation, presentation)) item.ReportOpenError();
        }
    }
    /// <summary>선택된 항목 경로 목록. 선택이 없으면 null(=전체).</summary>
    private IReadOnlyCollection<string>? SelectedEntryPaths()
    {
        var selected = EntryList.SelectedItems.OfType<ArchiveRow>()
            .Select(r => r.Node.FullPath)
            .ToList();
        return selected.Count > 0 ? selected : null;
    }

    /// <summary>앱 작업으로 해제하고 이 화면에서만 완료를 관찰한다. 암호 입력은 공용 작업 패널이 맡는다.</summary>
    private Task<bool> ExtractWithRetryAsync(string targetDirectory,
        IReadOnlyCollection<string>? entryPaths, string label, string? resultPath = null, bool openEntry = false)
    {
        if (!_attached || _archivePath is not { } archivePath) return Task.FromResult(false);
        var password = _password;
        return RunBackgroundJobAsync(() => _jobs.StartExtract(archivePath, targetDirectory,
            entryPaths, password, resultPath, openEntry), label);
    }
    // ---------- 새 압축 ----------

    private async void OnCreateZipClick(object sender, RoutedEventArgs e) =>
        await PickSourcesAndCreateAsync(use7z: false);

    private async void OnCreate7zClick(object sender, RoutedEventArgs e) =>
        await PickSourcesAndCreateAsync(use7z: true);

    private async Task PickSourcesAndCreateAsync(bool use7z)
    {
        if (_busy) return;

        var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.DocumentsLibrary };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, GetHwnd());
        var generation = _viewGeneration;
        var files = await picker.PickMultipleFilesAsync();
        if (!IsCurrent(generation)) return;
        if (files is null || files.Count == 0) return;

        await StartCreateFlowAsync(files.Select(f => f.Path).ToList(), use7z);
    }

    /// <summary>
    /// 새 압축 공통 흐름: 대화상자 하나에서 대상 목록 확인 + 형식/암호 + 저장 위치까지 정하고 생성한다.
    /// 저장 위치 기본값은 원본과 같은 폴더이며, 같은 이름이 있으면 "(2)"를 붙인다.
    /// </summary>
    private async Task StartCreateFlowAsync(IReadOnlyList<string> sourcePaths, bool? use7z)
    {
        if (_busy || !_attached || sourcePaths.Count == 0) return;

        var generation = _viewGeneration;
        var options = await PromptCreateOptionsAsync(use7z, sourcePaths);
        if (!IsCurrent(generation)) return;
        if (options is null) return;
        var (sevenZ, password, targetPath) = options.Value;

        try
        {
            var ok = await RunBackgroundJobAsync(
                () => _jobs.StartCreate(sourcePaths, targetPath, sevenZ, password), "Compressing...");
            if (ok)
            {
                StatusText.Text = "Archive created: " + targetPath;
                // 결과 위치 열기는 어느 모듈에서든 작업 패널의 명시적 조작으로 제공한다.
            }
        }
        catch (Exception ex)
        {
            if (IsCurrent(generation)) StatusText.Text = "Compress failed: " + ex.Message;
        }
    }

    // ---------- 드래그&드롭: 외부 파일을 떨어뜨리면 새 압축 흐름 ----------

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.Handled = true; // 압축 뷰의 드롭은 '새 압축' — 창 수준 파일 라우팅으로 넘기지 않는다.
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        e.Handled = true; // 창 수준 라우팅과의 이중 처리 방지 (await 전에 동기로 지정해야 유효)
        var generation = _viewGeneration;
        var items = await e.DataView.GetStorageItemsAsync();
        if (!IsCurrent(generation)) return;
        var paths = items.Select(i => i.Path).Where(p => !string.IsNullOrEmpty(p)).ToList();
        if (paths.Count == 0) return;

        await StartCreateFlowAsync(paths, use7z: null); // 형식은 대화상자에서 선택
    }

    // ---------- 대화상자 ----------

    /// <summary>암호 입력 대화상자. 취소하면 null.</summary>
    private async Task<string?> PromptPasswordAsync()
    {
        if (!_attached || _viewDialog is not null) return null;
        var generation = _viewGeneration;
        var box = new PasswordBox();
        var dialog = new ContentDialog
        {
            Title = "Password required",
            Content = box,
            PrimaryButtonText = "OK",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        _viewDialog = dialog;
        try
        {
            var result = await dialog.ShowAsync();
            return IsCurrent(generation) && result == ContentDialogResult.Primary && box.Password.Length > 0 ? box.Password : null;
        }
        finally
        {
            box.Password = string.Empty;
            if (ReferenceEquals(_viewDialog, dialog)) _viewDialog = null;
        }
    }

    /// <summary>
    /// 새 압축 옵션 대화상자: 무엇을(대상 목록), 어떤 형식/암호로, 어디에(저장 위치) 만드는지
    /// 전부 이 자리에서 보여주고 정한다. 취소하면 null.
    /// </summary>
    private async Task<(bool Use7z, string? Password, string TargetPath)?> PromptCreateOptionsAsync(
        bool? use7z, IReadOnlyList<string> sourcePaths)
    {
        if (!_attached || _viewDialog is not null) return null;
        var generation = _viewGeneration;
        var saveDir = Path.GetDirectoryName(sourcePaths[0]);
        if (string.IsNullOrEmpty(saveDir)) saveDir = ".";
        var baseName = Path.GetFileNameWithoutExtension(sourcePaths[0]);
        using var targetProbe = new KOTU.Core.Threading.LatestRequest();
        var targetActive = true;

        var sourceList = new ItemsControl
        {
            ItemsSource = sourcePaths.Select(Path.GetFileName).ToList(),
        };
        var sourcePanel = new StackPanel { Spacing = 4 };
        sourcePanel.Children.Add(new TextBlock
        {
            Text = $"{sourcePaths.Count} item(s)",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        sourcePanel.Children.Add(new ScrollViewer
        {
            Content = sourceList,
            MaxHeight = 140,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });

        var formatBox = new ComboBox
        {
            Header = "Format",
            ItemsSource = new[] { "zip", "7z" },
            SelectedIndex = use7z == true ? 1 : 0,
        };
        var passwordBox = new PasswordBox { Header = "Password (optional)" };

        var locationText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
        };
        Task<string> CurrentTargetAsync(CancellationToken cancellation)
        {
            var ext = formatBox.SelectedIndex == 1 ? ".7z" : ".zip";
            var candidate = Path.Combine(saveDir!, baseName + ext);
            return Worker.Run(ctx => ExtractHerePlanner.UniquePath(candidate, p =>
            {
                ctx.Cancellation.ThrowIfCancellationRequested();
                return File.Exists(p) || Directory.Exists(p);
            }), cancellation);
        }
        async void UpdateLocationText()
        {
            var request = targetProbe.Begin();
            try
            {
                var target = await CurrentTargetAsync(request);
                if (targetActive && IsCurrent(generation) && !request.IsCancellationRequested)
                    locationText.Text = "Save to: " + target;
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                if (targetActive && IsCurrent(generation) && !request.IsCancellationRequested)
                    locationText.Text = "Could not check the save location.";
            }
        }
        UpdateLocationText();
        formatBox.SelectionChanged += (_, _) => UpdateLocationText();

        var changeLocation = new Button { Content = "Change location..." };
        changeLocation.Click += async (_, _) =>
        {
            var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.Downloads };
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, GetHwnd());
            if (await picker.PickSingleFolderAsync() is { } folder && IsCurrent(generation))
            {
                saveDir = folder.Path;
                UpdateLocationText();
            }
        };

        var panel = new StackPanel { Spacing = 12, MinWidth = 380 };
        panel.Children.Add(sourcePanel);
        panel.Children.Add(formatBox);
        panel.Children.Add(passwordBox);
        panel.Children.Add(locationText);
        panel.Children.Add(changeLocation);

        var dialog = new ContentDialog
        {
            Title = "New archive",
            Content = panel,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        _viewDialog = dialog;
        try
        {
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || !IsCurrent(generation)) return null;
            var password = passwordBox.Password.Length > 0 ? passwordBox.Password : null;
            var selected7z = formatBox.SelectedIndex == 1;
            var target = await CurrentTargetAsync(targetProbe.Begin());
            return IsCurrent(generation) ? (selected7z, password, target) : null;
        }
        finally
        {
            targetActive = false;
            passwordBox.Password = string.Empty;
            if (ReferenceEquals(_viewDialog, dialog)) _viewDialog = null;
        }
    }
    // ---------- 공통: 백그라운드 실행 / 진행률 / 취소 ----------

    private bool IsCurrent(int generation) => _attached && generation == Volatile.Read(ref _viewGeneration);

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        if (_batchJobIds.Count > 0)
        {
            foreach (var jobId in _batchJobIds) _jobs.Jobs.Cancel(jobId);
        }
        else if (_activeJobId is { } id) _jobs.Jobs.Cancel(id);
        else _cts?.Cancel();
    }

    private void OnJobsChanged()
    {
        var generation = Volatile.Read(ref _viewGeneration);
        DispatcherQueue.TryEnqueue(() =>
        {
            if (IsCurrent(generation)) UpdateObservedJob();
        });
    }

    private void UpdateObservedJob()
    {
        if (_attached && _batchPresentation is { } presentation)
        {
            presentation.Update(_jobs.Jobs.GetSnapshots());
            if (_showBatchResults) BreadcrumbText.Text = presentation.Summary;
        }
        if (!_attached || ActiveJobId is not { } id) return;
        _activeJobId = id;
        var job = _jobs.Jobs.GetSnapshots().FirstOrDefault(item => item.Id == id);
        if (job is null)
        {
            _activeJobId = null;
            SetBusy(false, null);
            return;
        }
        if (_busy != job.IsActive) SetBusy(job.IsActive, null);
        _operationProgress = job.Progress;
        OperationProgress.Value = job.Progress * 100;
        CancelButton.IsEnabled = _batchJobIds.Count > 0
            ? _jobs.Jobs.GetSnapshots().Any(item => _batchJobIds.Contains(item.Id) &&
                item.IsActive && item.State != BackgroundJobState.Canceling)
            : job.IsActive && job.State != BackgroundJobState.Canceling;
        StatusText.Text = job.State switch
        {
            BackgroundJobState.WaitingForPassword => "Password required. Open Jobs to continue or cancel.",
            BackgroundJobState.Canceling => "Canceling after the current file. Created files remain.",
            BackgroundJobState.Succeeded => "Completed: " + job.ResultPath,
            BackgroundJobState.Canceled => "Canceled. Already-created files remain.",
            BackgroundJobState.Failed => job.Error ?? "Operation failed. See Jobs for the result.",
            _ => job.Title + " — progress and cancel are also available in Jobs."
        };
        TrayStatusChanged?.Invoke();
    }

    private async Task<bool> RunBackgroundJobAsync(Func<BackgroundJobHandle> start, string label)
    {
        if (!_attached || _busy) return false;
        _batchPresentation = null;
        if (_showBatchResults)
        {
            _showBatchResults = false;
            BatchResults.ItemsSource = null;
            BatchResults.Visibility = Visibility.Collapsed;
            EntryHeaders.Visibility = Visibility.Visible;
            EntryList.Visibility = Visibility.Visible;
            RefreshRows();
        }
        var generation = _viewGeneration;
        var observation = _viewLifetime.Token;
        BackgroundJobHandle handle;
        try { handle = start(); }
        catch (InvalidOperationException ex)
        {
            StatusText.Text = ex.Message;
            return false;
        }
        _batchJobIds.Clear();
        _activeJobId = handle.Id;
        SetBusy(true, label);
        UpdateObservedJob();
        try
        {
            // 화면을 떠나면 이 대기만 끝낸다. 서비스는 작업과 결과를 계속 보관한다.
            var result = await handle.Completion.WaitAsync(observation);
            if (!IsCurrent(generation) || _activeJobId != handle.Id) return false;
            UpdateObservedJob();
            return result.State == BackgroundJobState.Succeeded;
        }
        catch (OperationCanceledException) { return false; }
    }

    /// <summary>목록 조회만 화면 수명의 워커에서 실행한다. 화면 해제 뒤 UI·암호 대화상자는 갱신하지 않는다.</summary>
    private async Task<bool> RunOperationAsync(string label, Action<IProgress<double>, CancellationToken> work)
    {
        if (!_attached) return false;
        var generation = _viewGeneration;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(_viewLifetime.Token);
        _cts = cts;
        var dispatcher = DispatcherQueue;
        var progress = new DelegateProgress(v => dispatcher.TryEnqueue(() =>
        {
            if (!IsCurrent(generation) || !ReferenceEquals(_cts, cts) || !double.IsFinite(v)) return;
            _operationProgress = Math.Clamp(v, 0, 1);
            OperationProgress.Value = _operationProgress * 100;
            TrayStatusChanged?.Invoke();
        }));
        SetBusy(true, label);
        try
        {
            await Worker.Run(ctx => work(ctx.Progress, ctx.Cancellation), cts.Token, progress).WaitAsync(cts.Token);
            return IsCurrent(generation);
        }
        catch (OperationCanceledException)
        {
            if (IsCurrent(generation)) StatusText.Text = "Canceled";
            return false;
        }
        finally
        {
            if (ReferenceEquals(_cts, cts)) _cts = null;
            if (IsCurrent(generation)) SetBusy(false, null);
        }
    }
    private void SetBusy(bool busy, string? label)
    {
        if (busy) ClosePreview();
        _busy = busy;
        OperationProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        // A249(v0.246.0) 확정 예외: "숨김 금지·비활성만" 정책에서 이 취소 버튼은 예외로 존치한다
        // (2026-08-27 사용자 답변) — 진행 중(busy)에만 존재하는 버튼이라 평시에는 비활성이 아니라
        // 숨김이 맞다(진행 막대와 한 몸으로 뜨고 진다).
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = busy;
        if (busy)
        {
            _operationProgress = 0;
            OperationProgress.Value = 0;
            if (label is not null) StatusText.Text = label;
        }
        UpdateToolbarState();
        TrayStatusChanged?.Invoke(); // A54: 진행률 표기 ↔ 압축률 표기 전환
    }

    private void UpdateToolbarState()
    {
        // A296: 상단 툴바의 잔여 버튼(Back·Extract 2종)도 하단 바로 옮겨 갔다(A271의 CreateButton에
        // 이어 전부) — 이 판정은 자리와 무관하므로 그대로다(같은 x:Name·같은 활성 조건).
        // A271이 신설했던 Print·Fit(영구 비활성)은 A296에서 제거됐다(갱신 코드가 처음부터 없던
        // 버튼들이라 여기서는 지울 줄도 없었다 — XAML 주석 참고).
        // BackButton은 A159부터 **항상 활성**이라 여기서 갱신하지 않는다(XAML 초기값 = 기본 활성) —
        // 루트·빈 상태의 클릭은 닫기 요청(무해)이고, busy 중 닫기도 Esc가 이미 허용하는 동작과
        // 같다(OnBackClick 주석).
        CreateButton.IsEnabled = !_busy;
        var hasArchive = !_busy && _root is not null;
        ExtractToButton.IsEnabled = hasArchive;
        ExtractHereButton.IsEnabled = hasArchive;
        UpdatePreviewButton();
    }

    // ---------- 창 핸들 ----------
    // A99: 열기 버튼·O 키·열기 대화상자(PickAndOpenAsync)는 제거 — 아카이브 열기는
    // 셸 S4 'Open file'(A90)로 일원화됐다(풀기·새 압축 피커는 그대로).

    /// <summary>피커 초기화용 창 핸들. Window 객체 없이 XamlRoot 경유로 얻는다.</summary>
    private nint GetHwnd()
    {
        var environment = XamlRoot?.ContentIslandEnvironment
            ?? throw new InvalidOperationException("Cannot determine the window handle.");
        return Win32Interop.GetWindowFromWindowId(environment.AppWindowId);
    }

    // A151: 전체화면 토글(ToggleFullScreen·⛶ 버튼·F11/Esc 액셀러레이터, v0.40.0)은 전부 제거 —
    // 전체화면은 셸의 3단 모드 체계(MainWindow — Enter 순환·Alt+Enter·Esc·모드 버튼)가 담당한다.

    // ---------- 툴바·하단 바 버튼 핫키 (A34) ----------

    /// <summary>
    /// A34: 버튼에 단독 문자 키를 걸고 툴팁 "(키)" 표기까지 같은 호출에서 만든다.
    /// E(Extract here)가 이 모듈의 주 동작이라 첫 글자를 먼저 가져가고, 폴더를 고르는 쪽은
    /// "Extract to"의 T를 쓴다. C(새 압축)는 형식 선택 플라이아웃을 여는 키다.
    /// 항목 목록(EntryList)은 통과 대상이 아니다 — 리스트에서 항목을 고른 뒤 바로 E를 눌러야
    /// 하고, 행이 표시 전용 객체(ArchiveRow)라 첫 글자 점프 대상도 아니기 때문
    /// (통과는 셸 탐색기 파일 리스트·폴더 트리 한정).
    /// 버튼이 비활성(작업 중·아카이브 없음)이면 키도 아무 일도 하지 않는다 — HotkeySupport가 판정한다.
    /// Cancel(진행 중에만 뜨는 버튼)에는 키를 주지 않았다: 스치듯 눌린 한 글자로 긴 작업이
    /// 중단되는 편이 손해가 크다.
    /// A271(v0.269.0) → A296: 키가 걸린 버튼 전부(C·E·T·U)가 상단 툴바에서 하단 바로 옮겨 갔지만
    /// 등록은 그대로다 — 키 스코프가 창 전체(XamlRoot)라 하단 바가 셸로 넘어간 뒤에도 그대로
    /// 듣는다(HotkeySupport.Bind 주석). U는 계속 NavigateBack(순수 '위로')에 묶인다 — Back 버튼
    /// 클릭의 루트 분기(닫기 요청, A159)는 키에 얹지 않았다(OnBackClick 주석).
    /// A271이 신설했던 Print·Fit은 키 배정 없이 A296에서 제거됐다(키 누출 0 그대로).
    /// </summary>
    private void SetupHotkeys()
    {
        HotkeySupport.Bind(this, ExtractHereButton, VirtualKey.E,
            "Extract here automatically; right-click for a new folder", () => _ = ExtractHereAsync());
        HotkeySupport.Bind(this, ExtractToButton, VirtualKey.T,
            "Choose a folder to extract into (only selected items, if any)", () => _ = ExtractToAsync());
        HotkeySupport.Bind(this, CreateButton, VirtualKey.C,
            "Create a new archive (ZIP or 7z)", () => CreateButton.Flyout?.ShowAt(CreateButton));
        HotkeySupport.Bind(this, BackButton, VirtualKey.U, "Up one level", NavigateBack);
    }

    /// <summary>SynchronizationContext에 의존하지 않는 IProgress 구현(명시적 디스패처 마샬링용).</summary>
    private sealed class DelegateProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
