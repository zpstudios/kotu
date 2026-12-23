using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation; // A355: IAsyncOperation·IAsyncAction — 워커 동기 대기(ShellWait)
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.System;
using KOTU.Core.Contracts;
using KOTU.Core.Diagnostics; // A352 배치 1: 트레이스 로그(DiagTrace)
using KOTU.Core.IO; // A353: 쓰기 잠금을 가진 파일도 읽는 공유 열기(SharedRead)
using KOTU.Core.Routing;
using KOTU.Core.Threading;
using KOTU.Input;
using KOTU.Ui;

namespace KOTU.Module.Image;

/// <summary>
/// 이미지 뷰어 화면. 폴더 내 ←/→ 탐색, 줌/팬(A148 마우스 드래그), 회전(R), 휴지통 삭제(Delete),
/// 전체화면 더블클릭 토글, 하단 상태바를 제공한다(F11·⛶ 버튼은 A151에서 셸 모드 체계로 이관).
/// 폴더 스캔·파일 읽기·디코드(WIC 메타데이터/Magick)는 뷰 전용 워커(A42)에서 직렬로 돌고
/// UI 스레드는 비트맵 표시만 한다 — 빠른 ←/→ 연타의 낡은 결과는 적용 직전의 현재 파일
/// 재검증이 버린다(A194 — 이웃 선읽기 캐시 히트는 대기 없이 완료돼 직렬 순서만으로는 부족).
/// A194: 표시 완료 후 양옆 이웃 각 1장을 같은 워커로 선읽기해 항해 체감 지연을 줄인다.
/// A211 배치 2(v0.221.0): 인쇄 공급자(<see cref="IPrintPageProvider"/>) — 보고 있는 사진 1장을
/// 인쇄 가능 영역 안 contain으로 담은 1페이지를 셸 PrintHost에 넘긴다(Ctrl+P·하단 바 버튼).
/// A346: ←/→ 순서는 <b>탐색기 좌 리스트가 표시 중인 순서</b>를 따른다
/// (<see cref="IBrowseOrderConsumer"/> 주입 — 정렬 키·확장자 필터가 그대로 반영된다).
/// 주입이 없거나 다른 폴더의 파일을 열면(명령줄·드래그&amp;드롭) 종전대로 자체 열거로 폴백한다.
/// A348: 항해로 "보여 주려는 파일"이 바뀌는 즉시 <see cref="ICurrentPathSource"/>를 쏜다 —
/// 로드 완료(ContentOpened)를 기다리지 않으므로 오토리피트로 중간 로드가 폐기돼도 셸의 좌 리스트
/// 표시는 매 스텝 따라온다.
/// </summary>
public sealed partial class ImageViewerView : UserControl, IContentStateSource, IContentInfoProvider,
    IBottomBarProvider, IDriveStripHost, ITrayStatusProvider, IPrintPageProvider, IBrowseOrderConsumer,
    ICurrentPathSource, IImageCopyTarget, IContentInfoChangedSource, IFullscreenToggleSource
{
    /// <summary>트레이 아이콘 표시 값이 바뀌었다(A54) — 파일 열기/전환/실패, 회전(A191) 시점.</summary>
    public event Action? TrayStatusChanged;
    public event Action? ContentInfoChanged;
    public event Action<FullscreenToggleRequest>? FullscreenToggleRequested;

    /// <summary>
    /// 트레이 아이콘 내용: 열림 = <b>해상도 2줄</b>(위 = 가로 px, 아래 = 세로 px — 예 "4032"/"3024"),
    /// 유휴 = "IMG".
    /// <para>
    /// A191(A54 원안 교체): 원안의 확장자 · 용량은 A137 ②가 작업표시줄 32px 아이콘에 같은 값을
    /// 그리게 되면서 중복이 됐다. 32px 값은 셸이 경로에서 직접 계산하므로(MainWindow.OpenFileIconInfo)
    /// 이 메서드를 바꿔도 그쪽은 종전 그대로다 — 중복만 사라진다.
    /// </para>
    /// 값은 <b>지금 화면에 보이는 축</b> 기준이다: EXIF 보정 후 크기에 R 키 누적 회전이
    /// 90°/270°면 가로·세로를 맞바꾼다(<see cref="RotationSwapsAxes"/> — 레이아웃과 같은 축).
    /// 아직 해상도를 못 구했으면(로드 실패·메타데이터 미지원) 그 줄이 "—"가 된다.
    /// </summary>
    public TrayStatus GetTrayStatus()
    {
        if (_navigator?.Current is null) return TrayStatus.Idle("IMG");
        var (width, height) = RotationSwapsAxes
            ? (_pixelHeight, _pixelWidth)
            : (_pixelWidth, _pixelHeight);
        return TrayStatus.Open(TrayFormat.Pixels(width), TrayFormat.Pixels(height));
    }

    /// <summary>
    /// 전체화면은 더블클릭 토글(뷰 고유)과 셸 모드 체계(A151 — F11·⛶ 버튼 대체)가 담당한다.
    /// 상태바를 뷰에서 떼어 셸 하단 바 한 줄에 얹는다(v0.27.0 — 동영상 v0.21.0과 같은 통합).
    /// 셸 바가 배경·여백을 제공하므로 자체 배경과 패딩은 걷어낸다. 컨트롤 필드 참조는 유효 유지.
    /// </summary>
    public object? TakeBottomBar()
    {
        RootGrid.Children.Remove(StatusBar);
        StatusBar.Background = null;
        StatusBar.Padding = new Thickness(0, 2, 0, 2);
        return StatusBar;
    }

    /// <summary>
    /// A22(v0.108.0): 셸이 만든 공용 드라이브 줄을 하단 바 슬롯에 끼운다.
    /// v0.47.0의 모듈별 드라이브 텍스트(DriveInfoText)를 대체한다.
    /// </summary>
    public void AttachDriveStrip(object strip) => DriveStripHost.Content = strip as UIElement;

    /// <summary>
    /// 드라이브 줄과 파일명·메타는 같은 칸을 나눠 쓴다 — 줄이 뜨는 동안(파일 없음)에는 비켜준다.
    /// </summary>
    public void ShowDriveStrip(bool show)
    {
        DriveStripHost.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        FileInfoPanel.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>이미지를 열거나 ←/→로 바꿀 때 셸에 알린다(v0.25.0 — 탐색기·오버레이 동기화).</summary>
    public event Action<string>? ContentOpened;

    /// <summary>
    /// A348: 항해로 "지금 보여 주려는 파일"이 바뀐 즉시 알린다(<see cref="ICurrentPathSource"/>) —
    /// <see cref="ContentOpened"/>와 달리 <b>로드 완료를 기다리지 않는다</b>. 발화 지점은
    /// <see cref="MoveAsync"/>(◀/▶)와 <see cref="DeleteCurrentAsync"/>(삭제 후 이웃 이동) 둘뿐이다.
    /// 셸은 이걸로 좌 리스트의 현재 파일 표시만 옮긴다(무거운 동기는 종전대로 ContentOpened가).
    /// </summary>
    public event Action<string>? CurrentPathChanged;

    private ImageFolderNavigator? _navigator;
    // A346: 셸이 주입한 "탐색기 좌 리스트의 표시 순서"와 그 목록이 속한 폴더. 열려 있는 파일이
    // 이 폴더의 것이면 항해 목록의 정본이 된다(주입 전·다른 폴더면 자체 열거로 폴백).
    private string? _browseFolder;
    private IReadOnlyList<string> _browseFiles = [];
    private int _openSeq;        // OpenPath 경쟁 방지: 느린 폴더 스캔이 최신 열기를 덮지 않게
    private int _userRotation;   // R 키 누적 회전 (0/90/180/270)
    private uint _pixelWidth;   // EXIF 방향 보정 후, 수동 회전 전의 가로 픽셀
    private uint _pixelHeight;  // EXIF 방향 보정 후, 수동 회전 전의 세로 픽셀
    // A149: A9의 미리 조립된 한 덩어리(_metaText)를 조각으로 쪼갰다 — 표시 순서(해상도·확장자·용량·
    // 순번·EXIF)가 조립 순서와 달라졌고, 순번은 탐색 때마다 바뀌어 조립 시점에 확정할 수 없다.
    private string _sizeText = string.Empty; // 용량 (예: "2.41 MB")
    private string _kindText = string.Empty; // 종류 = 확장자 + 비트뎁스 (예: "JPG 24-bit")
    private string _exifText = string.Empty; // A9 EXIF 요약 — 순번 뒤에 이어 붙인다(정보 손실 금지)
    private ModuleWorker? _worker; // 폴더 스캔·파일 읽기·디코드 전용(A42) — 뷰별 분리

    /// <summary>
    /// A211 배치 2: 인쇄 페이지의 비트맵 재료 = <b>지금 표시 중인 이미지의 인코딩 바이트</b>
    /// (PNG는 필요 시 메모리에서 방향을 보정하고, psd는 Magick이 만든 PNG를 사용한다). 표시 상태와 한 몸이라
    /// <c>ImageControl.Source</c>와 <b>같은 자리에서 함께 세우고 함께 비운다</b>.
    /// <para>
    /// 표시용 <c>BitmapImage</c>를 인쇄 페이지의 Image에 그대로 물리지 않는 이유(소스 공유 판정):
    /// ① 저장소에 <b>하나의 ImageSource를 두 Image가 나눠 쓰는 선례가 0건</b>이다 — BitmapImage
    ///    생성 지점 전수(PdfPane·ThumbnailExplorer·ExplorerPane·BrandAssets·BrandSpinner·
    ///    SponsorAds·이 파일)가 소비처마다 새로 만든다. CLAUDE.md §3 "저장소 안에 실제로 쓰이고
    ///    있는 형태만 복제한다"에 걸린다. ② WinUI DependencyObject 공유 실패는 <b>런타임에만</b>
    ///    드러난다(v0.174.1 실사례 — 공유 Geometry를 PathIcon.Data에 걸어 앱이 죽었고 CI는 컴파일만
    ///    하므로 못 잡았다). 인쇄 경로는 실기기에서만 검증되므로 같은 종류의 도박을 하지 않는다.
    /// </para>
    /// <para>
    /// 인쇄 시점에 파일을 다시 읽지 않는 이유: psd(Magick 경로)는 원본 바이트를 WIC가 못 읽어
    /// 재현이 안 되고, 보던 파일이 그새 지워졌을 수도 있다. 메모리는 인코딩 바이트 1장분 —
    /// A194 선읽기 캐시가 이미 같은 성질로 2장분을 허용한 예산 안이다.
    /// </para>
    /// </summary>
    private byte[]? _printBytes;

    /// <summary>지연 생성: Unloaded로 정리된 뒤 다시 로드돼도 되살아난다.</summary>
    private ModuleWorker Worker => _worker ??= new ModuleWorker("KOTU image worker");

    /// <summary>
    /// A355: 워커에서 WinRT 셸 비동기 호출을 동기 대기하되 시한을 건다.
    /// KOTU.App의 <c>ShellFetch.WaitOrThrow</c>와 같은 규약이지만 그쪽은 App 어셈블리 전용이고
    /// KOTU.Core는 net8.0(윈도우 TFM이 아님)이라 <c>Windows.Foundation</c>을 못 본다 —
    /// 그래서 모듈에는 인라인한다. 시한이 지나도 원래 작업은 계속 돈다(취소는 최선 노력).
    /// </summary>
    private static readonly TimeSpan ShellTimeout = TimeSpan.FromSeconds(5);

    private static T ShellWait<T>(IAsyncOperation<T> operation)
    {
        try
        {
            return operation.AsTask().WaitAsync(ShellTimeout).GetAwaiter().GetResult();
        }
        catch (TimeoutException)
        {
            try { operation.Cancel(); } catch { /* 되찾을 것은 스레드뿐 */ }
            throw;
        }
    }

    /// <summary>결과 없는 셸 호출용(<c>DeleteAsync</c> 등) — 위와 같은 시한·같은 예외.</summary>
    private static void ShellWait(IAsyncAction action)
    {
        try
        {
            action.AsTask().WaitAsync(ShellTimeout).GetAwaiter().GetResult();
        }
        catch (TimeoutException)
        {
            try { action.Cancel(); } catch { /* 되찾을 것은 스레드뿐 */ }
            throw;
        }
    }

    /// <summary>
    /// 이웃 선읽기 캐시 (A194): 경로 → ReadImageFile 결과의 Task. <b>현재 파일의 양옆 각 1장,
    /// 최대 2건</b>만 담고 양옆을 벗어나면 즉시 버린다(PrunePreloadCache) — 메모리는 인코딩
    /// 표시용 바이트로 대형 이미지 2장 분량까지 허용(등재 확정). Task를 담는 이유:
    /// 선읽기가 아직 워커 큐에 있을 때 항해가 오면 표시 경로가 <b>같은 Task를 await</b>해
    /// 중복 디코드 없이 결과를 받는다(직렬 큐라 표시보다 먼저 완료된다). 표시는 항상
    /// LoadCurrentAsync가 캐시를 조회하는 단방향 — 선읽기 완료가 화면을 직접 만지지 않는다.
    /// 모든 접근은 UI 스레드에서만(항해·선읽기 후속부 전부 UI 문맥 — 경쟁 없음).
    /// </summary>
    private sealed record LoadedImage(byte[] Data, uint Width, uint Height,
        string Size, string Kind, string Exif, ApngImage? Animation);
    private readonly ImagePreloadCache<LoadedImage> _preloadCache = new();
    private ImageFileWatch? _fileWatch;
    private string? _displayedPath;
    private bool _refreshPending;

    public ImageViewerView(OpenContext context)
    {
        InitializeComponent();
        // A310: 플라이아웃 "Original" 항목의 아이콘도 본체 1:1 상자와 같은 파일(Shared/FitIcons)이
        // 그린다 — 종전에는 XAML 인라인 도형이라 본체와 미세하게 다른 그림이었다(사용자 보고).
        // MenuFlyoutItem.Icon은 IconElement만 받아 본체의 Border를 못 꽂으므로, 같은 치수표로
        // 그린 PathIcon 판본을 받는다. 호출마다 새 인스턴스라 v0.174.1의 공유 크래시와 무관하다.
        FitIcons.ConfigureMenu(FitOriginalItem, FitContainItem, FitWidthItem, FitHeightItem);
        SetupHotkeys(); // A34: 하단 바 버튼 핫키 + 툴팁 표기

        // 키 입력을 받기 위해 로드 시 포커스 확보 (IsTabStop은 XAML에서 설정)
        Loaded += (_, _) =>
        {
            Focus(FocusState.Programmatic);
            UpdateImageCopyMenuState();
            if (!_imageLoading && !_copyReady && _navigator?.Current is not null)
                _ = LoadCurrentAsync();
        };
        KeyDown += OnImageCopyKeyDown;
        Unloaded += (_, _) =>
        {
            StopAnimation();
            _copyGate.Invalidate();
            _copyReady = false;
            UpdateImageCopyMenuState();
            _imageLoading = false;
            _loadSequence++;
            _openSeq++;
            _fileWatch?.SetFolder(null);
            _fileWatch = null;
            _displayedPath = null;
            _refreshPending = false;
            _preloadCache.Clear(); // A194 — 뷰 언로드 = 선읽기 캐시 무효화(대형 바이트를 붙들지 않는다)
            _worker?.Dispose(); // 진행 중 작업은 워커가 마저 끝내고 스레드 종료
            _worker = null;
            _printBytes = null;    // A211 — 인쇄 재료도 같은 이유로 놓는다(뷰가 내려가면 인쇄 대상도 없다)
        };

        // A98: 휠 = 줌(사진 특례 — Ctrl 없이 휠 단독으로도, Ctrl+휠도 동일). 내장 Ctrl+휠 줌은
        // ScrollViewer 자신이 처리하므로 그보다 먼저(버블 경로상 앞서는 콘텐츠 프레젠터에서)
        // 가로채야 막고 대체할 수 있다 — 프레젠터는 템플릿 적용 후에야 존재하므로 Loaded에서 배선한다.
        // 구 휠 이전/다음 탐색(v0.41.0)은 휠 단독=줌이 대체 — 탐색은 ←/→ 키·하단 바 버튼으로 유지.
        Scroller.Loaded += (_, _) => HookZoomWheel();

        // A149: 줌 레벨 표시(ZoomText)의 단일 출처는 Scroller.ZoomFactor다 — 휠 줌·Fit·핀치·
        // ChangeView 어느 경로로 바뀌든 여기서 한 번에 받는다(모듈 최초의 ViewChanged 구독).
        // 팬(A148)은 매 프레임 ChangeView를 걸어 이 이벤트가 폭주하므로 UpdateZoomText가
        // "직전 표시 문자열과 같으면 조기 반환"으로 과다 대입을 막는다.
        Scroller.ViewChanged += OnScrollerViewChanged;

        // 포커스 가능한 뷰에 걸어 이미지 우클릭과 키보드 컨텍스트 요청이 같은 메뉴를 연다.
        // 셸로 분리된 하단 바와 탐색기는 이 뷰의 자손이 아니므로 영향을 받지 않는다.
        ContextFlyout = MakeSurfaceMenu();

        if (context.FilePath is { } path)
        {
            OpenInitialPathAsync(path);
        }
        else
        {
            PlaceholderText.Visibility = Visibility.Visible;
            UpdateStatusBar();
        }
    }

    // ---------- 탐색 순서 주입 (A346) ----------

    /// <summary>
    /// A346: 셸이 탐색기 좌 리스트의 표시 순서를 준다(뷰 생성 직후 1회 + 정렬·필터·재스캔·폴더 이동마다).
    /// 지금 열려 있는 파일이 그 폴더의 것이면 항해자를 새 순서로 갈아 끼운다 — 화면은 다시 그리지
    /// 않고(같은 파일이다) 인덱스만 새 목록에서 경로로 다시 찾는다. 열린 파일이 없거나 폴더가 다르면
    /// 값만 저장해 두고, 그 폴더의 파일을 열 때 <see cref="OpenPath"/>가 꺼내 쓴다.
    /// </summary>
    public void SetBrowseOrder(string folder, IReadOnlyList<string> files)
    {
        _browseFolder = folder;
        _browseFiles = files;

        var current = _navigator?.Current;
        if (current is null || !SameFolder(folder, Path.GetDirectoryName(current))) return;

        _navigator = ImageFolderNavigator.FromOrdered(files, current);
        // A194 선읽기 캐시는 "옛 목록의 이웃" 기준이다 — 순서가 바뀌면 이웃이 달라지므로 비운다.
        _preloadCache.Clear();
        // A348: 여기서는 CurrentPathChanged를 쏘지 않는다 — 항해자만 갈아 끼웠을 뿐
        // 보여 주는 파일은 그대로다(current로 인덱스를 다시 찾았다).
    }

    /// <summary>
    /// 두 폴더 경로가 같은가 — 끝 구분자 유무만 다른 경우를 흡수한다(셸이 주는 폴더 경로와
    /// <c>Path.GetDirectoryName</c> 결과의 표기가 갈릴 수 있다). 셸에 같은 성격의 헬퍼가 있으나
    /// 모듈은 셸(KOTU.App)을 참조할 수 없어 여기에 따로 둔다.
    /// </summary>
    private static bool SameFolder(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b),
            StringComparison.OrdinalIgnoreCase);

    // ---------- 파일 열기 (버튼/드래그&드롭/초기 컨텍스트) ----------

    private async void OpenInitialPathAsync(string path)
    {
        var seq = ++_openSeq;
        try
        {
            var exists = await Worker.Run(_ => File.Exists(path));
            if (seq != _openSeq) return;
            if (exists) OpenPath(path);
            else { PlaceholderText.Visibility = Visibility.Visible; UpdateStatusBar(); }
        }
        catch (OperationCanceledException) { }
    }

    private async void OpenPath(string path)
    {
        DiagTrace.Write("image", "OpenPath " + path); // A352 배치 1
        StopAnimation();
        var seq = ++_openSeq;
        _loadSequence++;
        _preloadCache.Clear(); // 새 폴더의 스캔이 폐기한 이웃 읽기 뒤에서 기다리지 않게 한다.
        _imageLoading = true;
        _copyReady = false;
        UpdateImageCopyMenuState();
        _copyGate.Invalidate();
        ImageFolderNavigator navigator;
        // A346: 셸이 주입한 좌 리스트 순서가 이 파일의 폴더 것이면 그것이 정본이다 —
        // 폴더를 다시 열거하지 않으므로 대기도 없다.
        var injected = SameFolder(_browseFolder, Path.GetDirectoryName(path));
        if (injected)
        {
            navigator = ImageFolderNavigator.FromOrdered(_browseFiles, path);
        }
        else
        {
            // 폴더 스캔 + 자연 정렬은 대형 폴더·네트워크 드라이브에서 느릴 수 있다 — 워커에서.
            try
            {
                navigator = await Worker.Run(_ => ImageFolderNavigator.Create(path));
            }
            catch (OperationCanceledException)
            {
                return; // 뷰가 내려가며 워커가 닫힘
            }
            catch (Exception ex)
            {
                PlaceholderText.Text = "Cannot read the folder: " + ex.Message;
                PlaceholderText.Visibility = Visibility.Visible;
                return;
            }
        }

        if (seq != _openSeq) return; // 그새 다른 파일이 열렸다 — 이 결과는 버린다.

        // A346 두 시점 검사: 워커를 기다리는 동안 셸의 SetBrowseOrder가 도착했을 수 있다.
        // 그 시점에는 _navigator가 아직 없거나 옛 폴더의 것이라 SetBrowseOrder 쪽 "갈아 끼우기"가
        // 무동작이었다 — 여기서 폴더를 다시 대조해 주입 목록을 채택한다. 빠뜨리면 탐색기에서 연
        // 첫 파일만 옛(자체 열거) 순서가 되고 그 뒤 정렬을 건드려야 고쳐지는 증상이 된다.
        if (!injected && SameFolder(_browseFolder, Path.GetDirectoryName(path)))
            navigator = ImageFolderNavigator.FromOrdered(_browseFiles, path);

        _navigator = navigator;
        _preloadCache.Clear(); // 스캔 중 기존 목록에서 추가된 요청이 있으면 함께 버린다.
        PlaceholderText.Visibility = Visibility.Collapsed;
        // A348: 이 경로는 CurrentPathChanged를 쏘지 않는다 — 셸이 연 파일이라 셸의 기준 경로는
        // 이미 그 파일이다(뷰 내부 항해만이 셸 몰래 파일을 옮긴다). 로드가 끝나면 ContentOpened가
        // 종전대로 전부 동기화한다.
        _ = LoadCurrentAsync();
    }

    // A99: 모듈 열기 버튼·O 키·파일 대화상자(PickAndOpenAsync)는 제거 — 파일 열기는
    // 셸 S4 'Open file'(A90)로 일원화됐다.
    // 드래그&드롭은 종전대로 창 수준(MainWindow)에서 확장자 라우팅으로 일괄 처리한다.

    // ---------- 휠 줌 (A98 — 휠 단독·Ctrl+휠, A84 Shift+휠 대체) ----------

    private ScrollContentPresenter? _zoomPresenter; // 휠·팬 가로채기 지점 (Scroller 템플릿 로드 후 탐색)

    /// <summary>
    /// ScrollViewer 콘텐츠 프레젠터에 휠 핸들러를 단다. 버블 순서상 프레젠터가
    /// ScrollViewer보다 먼저 이벤트를 받으므로 여기서 Handled 처리하면 내장 Ctrl+휠 줌 대신
    /// 우리 수동 줌(노치당 10%)이 일관되게 적용된다. 핀치 줌은 ZoomMode=Enabled 그대로 유지된다.
    /// 뷰어 콘텐츠 위에서만 동작한다는 규칙(리스트/그리드 무동작 — A84에서 확립,
    /// A98도 유지)은 배선 지점 자체가 보장한다.
    /// A148: 드래그 팬도 같은 요소에 건다 — 배선 지점이 같아야 "콘텐츠 위에서만" 규칙이
    /// 두 제스처에 똑같이 적용되고, 캡처 대상과 좌표 기준이 흩어지지 않는다.
    /// </summary>
    private void HookZoomWheel()
    {
        if (_zoomPresenter is not null) return; // Loaded 재진입(전체화면 왕복 등) 중복 배선 방지
        _zoomPresenter = FindPresenter(Scroller);
        if (_zoomPresenter is null) return;
        _zoomPresenter.PointerWheelChanged += OnContentWheel;
        _zoomPresenter.PointerPressed += OnContentPointerPressed;
        _zoomPresenter.PointerMoved += OnContentPointerMoved;
        // 놓기와 캡처 상실은 같은 종료 처리로 모은다(VideoPlayerView.xaml.cs:237-240 선례) —
        // 창 비활성화·다른 요소의 캡처 탈취 등으로 Released가 아예 안 오는 경로가 있다.
        _zoomPresenter.PointerReleased += OnContentPointerReleased;
        _zoomPresenter.PointerCaptureLost += OnContentPointerReleased;
    }

    /// <summary>
    /// 뷰어 콘텐츠 위 휠(A98): 휠 단독·Ctrl+휠 = 줌(사진 특례 — Ctrl 없이도 줌).
    /// Shift+휠 줌(A84)은 폐기 — Shift는 기본 처리에 양보한다.
    /// </summary>
    private void OnContentWheel(object sender, PointerRoutedEventArgs e)
    {
        if (e.KeyModifiers.HasFlag(Windows.System.VirtualKeyModifiers.Shift)) return;
        e.Handled = true; // ScrollViewer 기본 처리(스크롤·내장 Ctrl+휠 줌)보다 먼저 소비
        ZoomAtPointer(e);
    }

    /// <summary>포인터 위치를 고정점으로 노치당 10% 줌. 범위는 XAML MinZoomFactor 0.1~MaxZoomFactor 8 그대로.</summary>
    private void ZoomAtPointer(PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(Scroller).Properties.MouseWheelDelta;
        if (delta == 0) return;
        var oldZoom = Scroller.ZoomFactor;
        var newZoom = (float)Math.Clamp(oldZoom * Math.Pow(1.1, delta / 120.0),
            Scroller.MinZoomFactor, Scroller.MaxZoomFactor);
        if (Math.Abs(newZoom - oldZoom) < 0.0001f) return;

        // 포인터 아래 콘텐츠 지점이 화면에서 움직이지 않게 오프셋을 배율 변화만큼 이동
        var pt = e.GetCurrentPoint(Scroller).Position;
        var ratio = newZoom / oldZoom;
        Scroller.ChangeView(
            (Scroller.HorizontalOffset + pt.X) * ratio - pt.X,
            (Scroller.VerticalOffset + pt.Y) * ratio - pt.Y,
            newZoom, disableAnimation: true);
    }

    /// <summary>Scroller 템플릿에서 콘텐츠 프레젠터를 찾는다(휠 가로채기 지점).</summary>
    private static ScrollContentPresenter? FindPresenter(DependencyObject root)
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(root, i);
            if (child is ScrollContentPresenter presenter) return presenter;
            if (FindPresenter(child) is { } nested) return nested;
        }
        return null;
    }

    // ---------- 드래그 투 스크롤 / 팬 (A148) ----------

    /// <summary>
    /// 이만큼(px) 넘게 움직이기 전에는 "클릭"으로 본다 — 더블클릭 전체화면(OnDoubleTapped)을
    /// 손떨림으로 잃지 않게 하는 임계. 넘는 순간부터 팬이 활성화된다.
    /// </summary>
    private const double PanThresholdPixels = 4;

    /// <summary>
    /// 팬이 끝난 뒤 이 시간(ms) 안에 오는 더블탭은 삼킨다. 팬 중에는 Pressed/Released를
    /// Handled 처리하지 않으므로(셸 경로 보존) 제스처 인식기가 더블탭을 만들어 낼 수 있는데,
    /// 밀어서 보다가 손을 뗀 직후의 전체화면 전환은 사고에 가깝다. 값은 A131 더블클릭 창(500ms)
    /// 보다 약간 짧게 잡아 "드래그 후 곧바로 의도한 더블클릭"까지 막지는 않는다.
    /// </summary>
    private const int PanDoubleTapSuppressMs = 400;

    private bool _panTracking;  // 좌버튼 눌림으로 캡처를 잡았다(임계 미만이면 아직 클릭 취급)
    private bool _panActive;    // 임계를 넘겨 실제로 팬 중이다
    private double _panOriginX; // 눌림 시점 포인터 좌표(Scroller 기준)
    private double _panOriginY;
    private double _panStartHorizontal; // 눌림 시점 오프셋 — 이동량은 여기에 더해 계산한다
    private double _panStartVertical;
    private DateTime _panEndedAt = DateTime.MinValue; // 실제 팬이 끝난 시각(억제 창 기준, A131 관용구)

    /// <summary>
    /// 좌버튼 드래그로 확대된 이미지를 밀어서 본다(A148). 마우스 전용 —
    /// 터치·펜은 ScrollViewer 내장 패닝이 이미 처리하므로 뺏지 않는다.
    /// 스크롤 여지가 없으면(축소·창맞춤 상태) 캡처조차 하지 않고 빠져 더블클릭 전체화면 경로를
    /// 원형 그대로 남긴다. Handled는 세우지 않는다 — 셸의 마우스 뒤로가기(A112)·홀드 취소(A58)·
    /// 경계 버튼 이동(A86)이 handledEventsToo로 살아 있긴 하지만, 더블탭 제스처 인식은
    /// Pressed/Released를 보므로 여기서 소비하면 예측이 어려워진다.
    /// <para>
    /// 커서를 grab/grabbing으로 바꾸는 것은 이번 배치에서 하지 않는다(후속 등재 후보):
    /// ProtectedCursor가 protected라 컨트롤 상속이 필요하고(MainWindow.xaml.cs:1013-1014 주석 —
    /// SponsorCard가 그래서 Grid를 상속한다), 저장소에 grab 계열 InputSystemCursorShape 선례가
    /// 없다. 여기서는 프레젠터가 ScrollViewer 템플릿 요소라 상속으로 감쌀 수도 없다.
    /// </para>
    /// </summary>
    private void OnContentPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_zoomPresenter is null) return;
        if (e.Pointer.PointerDeviceType != Microsoft.UI.Input.PointerDeviceType.Mouse) return;
        // 왼쪽 눌림 "전이"만 태운다 — A112(MainWindow.xaml.cs:1880-1881)·A131(ExplorerPane.xaml.cs:1047-1048)과 같은 관용구.
        var point = e.GetCurrentPoint(Scroller);
        if (point.Properties.PointerUpdateKind
            != Microsoft.UI.Input.PointerUpdateKind.LeftButtonPressed) return;
        Focus(FocusState.Pointer); // 이미지 클릭은 탐색기에서 이미지로 복사 대상을 돌린다.
        // 밀 여지가 없으면 무동작(등재문 ⓒ) — 창맞춤·축소 상태에서 클릭이 팬으로 오인되지 않는다.
        if (Scroller.ScrollableWidth <= 0 && Scroller.ScrollableHeight <= 0) return;
        if (!_zoomPresenter.CapturePointer(e.Pointer)) return; // 캡처 실패 = 상태를 만들지 않는다

        _panTracking = true;
        _panActive = false;
        _panOriginX = point.Position.X;
        _panOriginY = point.Position.Y;
        _panStartHorizontal = Scroller.HorizontalOffset;
        _panStartVertical = Scroller.VerticalOffset;
    }

    /// <summary>
    /// 콘텐츠가 손을 따라오게 오프셋을 반대로 민다. 임계를 넘긴 뒤에만 Handled를 세운다 —
    /// 그 전엔 아직 "클릭"이라 아무 것도 소비하지 않는다.
    /// 좌표 기준은 Scroller(뷰포트) — 팬 중에도 위치가 변하지 않는 요소여야 이동량이 누적되지 않는다.
    /// </summary>
    private void OnContentPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_panTracking) return;
        var position = e.GetCurrentPoint(Scroller).Position;
        var dx = position.X - _panOriginX;
        var dy = position.Y - _panOriginY;
        if (!_panActive)
        {
            // 맨해튼 거리 — 임계 판정에 제곱근을 쓸 이유가 없다(4px는 손떨림 상한일 뿐).
            if (Math.Abs(dx) + Math.Abs(dy) <= PanThresholdPixels) return;
            _panActive = true;
        }

        e.Handled = true;
        // 배율은 null = 무변경. 애니메이션을 끄지 않으면 이동이 손보다 늦게 따라와 미끄러진다.
        Scroller.ChangeView(_panStartHorizontal - dx, _panStartVertical - dy, null,
            disableAnimation: true);
    }

    /// <summary>
    /// 놓기·캡처 상실 공용 종료. 실제로 팬이 일어났을 때만 더블탭 억제 창을 켠다 —
    /// 임계 미만의 단순 클릭은 종전대로 더블클릭 전체화면이 그대로 성립해야 한다.
    /// Handled는 세우지 않는다(셸 경로 보존).
    /// </summary>
    private void OnContentPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_panTracking) return;
        if (_panActive) _panEndedAt = DateTime.UtcNow;
        _panTracking = false;
        _panActive = false;
        _panOriginX = 0;
        _panOriginY = 0;
        _panStartHorizontal = 0;
        _panStartVertical = 0;
        // 캡처가 이미 풀린 뒤(PointerCaptureLost)라면 무동작이다 — 두 경로를 나눌 필요가 없다.
        _zoomPresenter?.ReleasePointerCapture(e.Pointer);
    }

    /// <summary>방금 팬으로 끝난 제스처인가 — 시간 비교는 A131(ExplorerPane.xaml.cs:1060-1062) 관용구 그대로.</summary>
    private bool IsPanSuppressingDoubleTap() =>
        (DateTime.UtcNow - _panEndedAt).TotalMilliseconds < PanDoubleTapSuppressMs;

    // ---------- 표면 우클릭 메뉴 / 바탕화면 배경 지정 (A161) ----------

    /// <summary>
    /// 이미지 표면의 복사와 배경 지정 메뉴. 열릴 때 최신 상태로 활성 여부를 다시 판정한다.
    /// <para>
    /// 뷰 자신에 연결하므로 포커스가 뷰에 있는 Shift+F10과 메뉴 키도 같은 메뉴를 연다.
    /// 이미지가 없으면 복사를 비활성화한다. 탐색기와 분리된 바의 메뉴는 건드리지 않는다.
    /// </para>
    /// <para>
    /// A148 팬과 충돌하지 않는다: 팬은 <b>좌버튼 눌림 전이</b>만 태우므로(OnContentPointerPressed의
    /// PointerUpdateKind 검사) 캡처 중에 우버튼 눌림이 프레젠터로 와도 그냥 흘러간다. 더블탭
    /// 전체화면(OnDoubleTapped)도 좌버튼 경로라 무관하고, 셸의 마우스 뒤로가기(A112)는 XButton1이라 겹치지 않는다.
    /// </para>
    /// </summary>
    private MenuFlyout MakeSurfaceMenu()
    {
        _copyImageMenuItem = new MenuFlyoutItem
        {
            Text = "Copy image",
            Icon = new FontIcon { Glyph = "\uE8C8" },
            IsEnabled = false,
        };
        ToolTipService.SetToolTip(_copyImageMenuItem, "Copy image (Ctrl+C)");
        _copyImageMenuItem.Click += OnCopyImageMenuClick;
        var setWallpaper = new MenuFlyoutItem
        {
            Text = "Set as desktop background",
            Icon = new FontIcon { Glyph = "\uE8B9" }, // Picture — ImageModule.IconGlyph와 같은 값
        };
        setWallpaper.Click += async (_, _) => await SetAsWallpaperAsync();

        var flyout = new MenuFlyout();
        flyout.Items.Add(_copyImageMenuItem);
        flyout.Items.Add(setWallpaper);
        // 훅 배선 여부는 보지 않는다(A124 선례와 같다): 셸이 첫 창보다 먼저 배선하므로 미배선은
        // 이론상 도달 불가이고, 만약 비어 있어도 TrySet이 false를 돌려 실패 문구로 접힌다.
        flyout.Opening += (_, _) =>
        {
            UpdateImageCopyMenuState();
            setWallpaper.IsEnabled = _navigator?.Current is not null;
        };
        return flyout;
    }

    /// <summary>
    /// 현재 이미지를 바탕화면 배경으로 건다(A161).
    /// <para>
    /// 변환은 <b>항상 PNG</b>다 — SPI_SETDESKWALLPAPER가 못 읽는 형식(psd·webp·ico 등)이 있어
    /// 원본을 그대로 넘길 수 없다. 변환기는 이 모듈이 이미 쓰는 Magick.NET(MagickImageDecoder와
    /// 같은 MagickFormat.Png)이라 형식을 가리지 않는다.
    /// </para>
    /// <para>
    /// 화면에서 보고 있는 <b>회전(R 키)·EXIF 회전·줌은 반영하지 않는다 — 원본 그대로</b> 건다
    /// (A161 확정). 그 값들은 뷰의 표시 변환일 뿐 파일 내용이 아니기 때문이다.
    /// </para>
    /// 변환·파일 쓰기는 뷰 전용 워커(A42)에서 돌고, 셸 훅이 하는 레지스트리 쓰기·P/Invoke도
    /// 같은 워커에서 이어진다 — UI 스레드는 결과 문구만 대입받는다.
    /// 안내는 이 모듈의 기존 관용구인 하단 바 파일명 칸(DeleteCurrentAsync의 실패 표기와 같다).
    /// 다음 열기·탐색에서 UpdateStatusBar가 파일명으로 되돌린다.
    /// </summary>
    private async Task SetAsWallpaperAsync()
    {
        if (_navigator?.Current is not { } path) return;

        bool applied;
        try
        {
            applied = await Worker.Run(_ =>
                KOTU.Core.Integration.DesktopWallpaperHook.TrySet(WriteWallpaperPng(path)));
        }
        catch (OperationCanceledException)
        {
            return; // 뷰가 내려가며 워커가 닫혔다 — 안내할 화면도 없다
        }
        catch (Exception ex)
        {
            // 훅은 던지지 않으므로 여기 오는 것은 변환·파일 쓰기 실패뿐이다(손상 파일·디스크·권한).
            FileNameText.Text =
                $"Failed to set as desktop background: {Path.GetFileName(path)} ({ex.Message})";
            return;
        }

        FileNameText.Text = applied
            ? $"Set as desktop background: {Path.GetFileName(path)}"
            : $"Failed to set as desktop background: {Path.GetFileName(path)}";
    }

    /// <summary>
    /// 워커 스레드: 원본을 PNG로 변환해 <c>%AppData%\KOTU\wallpaper.png</c>에 덮어쓰고 그 경로를 돌려준다.
    /// 파일명이 고정이라 누적되지 않는다 — Windows가 지정 시점에 자체 캐시로 복사해 두므로
    /// 다음 지정에서 이 파일을 다시 써도 현재 배경이 깨지지 않는다.
    /// 경로 조립은 설정 파일(KOTU.Core.Settings.JsonSettingsService.DefaultPath)과 같은 관용구이고,
    /// 폴더명은 <b>현재 브랜드 "KOTU"만</b> 쓴다(구 브랜드 폴더는 청소 대상일 뿐 쓰기 대상이 아니다).
    /// 바이트 변환은 MagickImageDecoder가 쓰는 ToByteArray(MagickFormat.Png) 그대로다.
    /// </summary>
    private static string WriteWallpaperPng(string sourcePath)
    {
        var target = Path.Combine(
            KOTU.Core.Integration.DistributionPolicy.IsStandalone ? Path.GetTempPath() :
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            KOTU.Core.Integration.DistributionPolicy.ProductId, "wallpaper.png");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var magick = new ImageMagick.MagickImage(sourcePath);
        File.WriteAllBytes(target, magick.ToByteArray(ImageMagick.MagickFormat.Png));
        return target;
    }

    // ---------- 이미지 로드 ----------

    private void OnImageFilesChanged(WatchChanges changes)
    {
        foreach (var path in _preloadCache.Keys.Where(path => changes.Contains(Path.GetFullPath(path))).ToArray())
            _preloadCache.Remove(path);
        if (_navigator?.Current is not { } current || !changes.Contains(Path.GetFullPath(current))) return;
        if (_imageLoading) _refreshPending = true;
        else _ = LoadCurrentAsync(externalChange: true);
    }

    private async Task LoadCurrentAsync(bool externalChange = false)
    {
        var path = _navigator?.Current;
        // 새 표시가 기다리기 전에 이전 방향의 불필요한 읽기를 큐에서 취소한다.
        // 이제 표시 대상으로 승격된 이웃은 같은 Task를 기다릴 수 있게 유지한다.
        PrunePreloadCache(path);
        var preserveView = externalChange && path is not null &&
            string.Equals(path, _displayedPath, StringComparison.OrdinalIgnoreCase);
        if (!preserveView)
        {
            StopAnimation();
            _displayedPath = null;
            _copyReady = false;
        }
        _refreshPending = false;
        var loadSequence = ++_loadSequence;
        UpdateImageCopyMenuState();
        _copyGate.Invalidate();
        _imageLoading = true;
        if (path is null)
        {
            _fileWatch?.SetFolder(null);
            _imageLoading = false;
            ImageControl.Source = null;
            _printBytes = null; // A211 — 표시가 비면 인쇄 재료도 비운다(CanPrintNow false)
            PlaceholderText.Visibility = Visibility.Visible;
            UpdateStatusBar();
            TrayStatusChanged?.Invoke(); // A54: 볼 파일이 없어졌다 → 유휴("IMG")로
            return;
        }

        try
        {
            var queue = DispatcherQueue;
            _fileWatch ??= new ImageFileWatch(Worker, action => queue.TryEnqueue(() => action()), OnImageFilesChanged);
            _fileWatch.SetFolder(Path.GetDirectoryName(Path.GetFullPath(path)));
            var prepared = await PrepareCurrentImageAsync(path, loadSequence, externalChange);
            if (prepared is null || loadSequence != _loadSequence ||
                !string.Equals(_navigator?.Current, path, StringComparison.OrdinalIgnoreCase)) return;
            var (image, bitmap) = prepared.Value;
            var (data, width, height, size, kind, exif, animation) = image;
            StopAnimation();

            // 디코드가 끝난 소스와 크기를 함께 교체해 인쇄가 이전 바이트와 새 크기를 섞지 않게 한다.
            _pixelWidth = width;
            _pixelHeight = height;
            _sizeText = size;
            _kindText = kind;
            _exifText = exif;
            ImageControl.Source = bitmap;
            _copyReady = true;
            _displayedPath = path;
            _printBytes = data; // A211 — 인쇄 재료(표시 소스와 한 몸으로 세운다)
            PlaceholderText.Visibility = Visibility.Collapsed;
            if (!preserveView) _userRotation = 0;
            ApplyRotation();
            if (!preserveView) Scroller.ChangeView(0, 0, 1.0f, disableAnimation: true);
            UpdateStatusBar();
            if (preserveView) ContentInfoChanged?.Invoke();
            else ContentOpened?.Invoke(path); // 새 항해만 셸 선택을 동기화한다.
            // A54 → A191: 트레이 = 해상도 2줄. EXIF 보정 후 크기와 수동 회전이 모두 확정된
            // 뒤 발화한다(위 대입 순서 유지 — 앞서 쏘면 직전 파일 해상도가 그려진다).
            TrayStatusChanged?.Invoke();
            if (animation is not null) StartAnimation(animation, path);
            SchedulePreloads(); // A194 — 표시 완료 후에야 이웃 선읽기(표시 로드보다 후순위)
        }
        catch (Exception ex)
        {
            if (loadSequence != _loadSequence) return;
            if (preserveView)
            {
                FileNameText.Text = $"Could not refresh {Path.GetFileName(path)}. Showing the previous image.";
                return;
            }
            _copyReady = false;
            ImageControl.Source = null;
            _printBytes = null; // A211 — 로드 실패도 "인쇄할 그림 없음"이다(표시 소스와 같은 처리)
            FileNameText.Text = $"Failed to load: {Path.GetFileName(path)} ({ex.Message})";
            // 이전 이미지 메타가 남지 않게 조각을 전부 비운다. A149에서 해상도가 MetaText로
            // 옮겨졌으므로 픽셀 크기도 함께 비워야 실패한 파일에 직전 파일의 해상도가 붙지 않는다.
            _sizeText = string.Empty;
            _kindText = string.Empty;
            _exifText = string.Empty;
            _pixelWidth = 0;
            _pixelHeight = 0;
            var failedMeta = BuildMetaText(); // 남는 건 순번뿐 — 실패해도 "몇 번째"는 유효하다
            MetaText.Text = failedMeta;
            ToolTipService.SetToolTip(MetaText, failedMeta.Length > 0 ? failedMeta : null);
            UpdateZoomText(); // A149: 보여 줄 이미지가 없으니 배율 표기도 비운다(위에서 Source=null)
            UpdatePrintButton(); // A211 — 이 경로는 UpdateStatusBar를 타지 않는다(파일명 칸에 오류 문구를 남겨야 해서)
            TrayStatusChanged?.Invoke();
        }
        finally
        {
            if (loadSequence == _loadSequence)
            {
                _imageLoading = false;
                if (_refreshPending) _ = LoadCurrentAsync(externalChange: true);
            }
        }
    }

    private async Task<(LoadedImage Image, BitmapImage Bitmap)?> PrepareCurrentImageAsync(
        string path, int sequence, bool externalChange)
    {
        var worker = Worker;
        LoadedImage? image = null;
        if (!externalChange && _preloadCache.Find(path) is { } preloaded)
        {
            try { image = await preloaded; }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // An explicit open retries a failed preload or a neighbor that has become local.
            }
        }

        for (var attempt = 0; sequence == _loadSequence; attempt++)
        {
            try
            {
                // 직접 열기는 유지한다. 자동 갱신은 대기 전·후 목록과 요청 직전 속성을 모두 확인한다.
                if (externalChange && _navigator?.BlocksAutomaticRead(path) == true) return null;
                image ??= await worker.Run(ctx => externalChange
                    ? CloudFileAccess.ReadLocal(path, Volatile.Read(ref _navigator)?.BlocksAutomaticRead(path) == true,
                        ctx.Cancellation, () => ReadImageFile(path))
                    : ReadImageFile(path));
                if (image is null || sequence != _loadSequence) return null;
                var bitmap = new BitmapImage();
                using var stream = new MemoryStream(image.Data);
                await bitmap.SetSourceAsync(stream.AsRandomAccessStream());
                return (image, bitmap);
            }
            catch (Exception ex) when (externalChange && attempt < 2 && sequence == _loadSequence &&
                ex is not (OperationCanceledException or OutOfMemoryException))
            {
                // An editor may still be writing bytes or holding an exclusive handle after notification.
                image = null;
                await Task.Delay(TimeSpan.FromMilliseconds(250 * (attempt + 1)));
            }
        }
        return null;
    }

    // ---------- Magick.NET 디코드 경로 (v0.34.0) ----------

    /// <summary>WIC(BitmapImage)가 못 읽어 Magick.NET으로 디코드해야 하는 포맷.</summary>
    private static bool NeedsMagickDecode(string path) =>
        Path.GetExtension(path).Equals(".psd", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// psd 등을 Magick.NET으로 PNG 바이트로 변환해 표시한다. psd는 첫 이미지가
    /// 병합(composite) 미리보기라 레이어 펼침 없이 그대로 쓴다. 디코드는 워커에서(A42).
    /// </summary>
    private static LoadedImage ReadMagickImage(string path)
    {
        var decoded = MagickImageDecoder.Read(path);
        return new(decoded.Png, decoded.Width, decoded.Height, FormatSize(decoded.SourceLength),
            FormatKind(path, decoded.BitDepth), string.Empty, null);
    }

    /// <summary>
    /// 워커 스레드: 파일 전체를 읽고 WIC로 EXIF 보정 후 해상도와 하단 바 메타 조각(A9 —
    /// 용량·종류(확장자·비트뎁스)·EXIF 요약)을 뽑는다. WinRT 비동기는
    /// 전용 스레드라 동기 대기해도 UI 교착이 없다. 메타데이터 실패는 0으로 두고 표시는 계속.
    /// A149: 조립된 한 줄 대신 조각으로 돌려준다 — 표시 순서에 순번이 끼어들고(탐색마다 변한다)
    /// 해상도는 이미 별도 필드라, 조립은 표시 시점(BuildMetaText)에서만 한다.
    /// </summary>
    private static LoadedImage ReadImageFile(string path)
    {
        if (NeedsMagickDecode(path)) return ReadMagickImage(path);
        // A353: File.ReadAllBytes는 FileShare.Read라 다른 프로세스가 쓰기로 잡고 있으면
        // 열기 자체가 실패한다 — 공유 읽기로 열고 길이만큼 한 번에 채운다(DocumentView와 같은 관용구).
        byte[] data;
        using (var file = SharedRead.OpenReplaceable(path))
        {
            data = new byte[file.Length];
            file.ReadExactly(data);
        }

        uint width = 0, height = 0;
        var size = FormatSize(data.LongLength);
        var animation = ApngImage.Parse(data);
        data = (animation is null ? PngExifOrientation.NormalizeAsync(data) : animation.FirstFrameAsync())
            .GetAwaiter().GetResult();
        string kind;
        var exifSummary = string.Empty;
        try
        {
            using var stream = new MemoryStream(data).AsRandomAccessStream();
            var decoder = BitmapDecoder.CreateAsync(stream).AsTask().GetAwaiter().GetResult();
            width = decoder.OrientedPixelWidth;
            height = decoder.OrientedPixelHeight;
            kind = FormatKind(path, ReadBitDepth(decoder));
            exifSummary = ReadExifSummary(decoder);
        }
        catch
        {
            // 메타데이터를 못 읽어도 표시는 계속 시도한다 — 용량·확장자만이라도 보여준다.
            kind = FormatKind(path, 0);
        }
        return new(data, width, height, size, kind, exifSummary, animation);
    }

    // ---------- 이웃 선읽기 (A194) ----------

    /// <summary>
    /// 표시 완료 후 현재 파일의 양옆 각 1장을 선읽기한다 — 워커 큐에 표시 로드 <b>뒤</b>에 들어가
    /// 자연히 후순위다(직렬 큐 성질). 먼저 양옆을 벗어난 캐시를 즉시 버린다(등재 확정: 최대 2건).
    /// 다음 파일을 이전보다 먼저 넣는다 — 앞으로 넘기는 항해가 더 흔하다.
    /// </summary>
    private void SchedulePreloads()
    {
        PrunePreloadCache();
        if (_navigator is not { } nav) return;
        if (nav.PeekNext is { } next) _ = PreloadAsync(next);
        if (nav.PeekPrevious is { } previous) _ = PreloadAsync(previous);
    }

    /// <summary>
    /// 이웃 1장의 선읽기: ReadImageFile을 워커에 넣고 <b>Task째</b> 캐시에 담는다(캐시 doc 참고).
    /// 화면은 절대 만지지 않는다 — 결과 소비는 LoadCurrentAsync의 캐시 조회 단방향뿐이다.
    /// 제외: 이미 캐시에 있는 경로(중복 디코드 방지), Magick 디코드 경로(psd — 표시가 다른
    /// 경로라 조회처가 없다), 클라우드 전용 placeholder(A175 — 내용을 읽는 순간 하이드레이션.
    /// 열거 시점에 차단한 경로는 건너뛰며 나머지는 워커가 속성을 다시 확인한다).
    /// 실패(디코드 예외·취소)는 조용히 캐시에서 걷어낸다(등재 확정 — 캐시에 안 남김).
    /// 완료 후 재검증: 그새 항해가 진행돼 양옆이 아니게 됐으면 낡은 결과를 즉시 버린다.
    /// </summary>
    private async Task PreloadAsync(string path)
    {
        if (_navigator?.BlocksAutomaticRead(path) == true) return;
        if (_preloadCache.Find(path) is not null) return;
        if (NeedsMagickDecode(path)) return;
        var task = _preloadCache.Queue(Worker, path, ReadImageFile);
        try
        {
            if (await task is not null)
            {
                if (ReferenceEquals(_preloadCache.Find(path), task))
                    PrunePreloadCache(_imageLoading ? _navigator?.Current : null);
                return;
            }
        }
        catch
        {
            // A failed background read must not prevent an explicit open.
        }
        if (ReferenceEquals(_preloadCache.Find(path), task))
            _preloadCache.Remove(path);
    }

    /// <summary>양옆(PeekNext·PeekPrevious)이 아닌 캐시 항목을 전부 버린다 — 진행 중 Task도 함께
    /// (결과는 도착해도 담기지 않는다). 항해 불능 상태(목록 없음)면 전부 버린다.</summary>
    private void PrunePreloadCache(string? displaying = null)
    {
        if (_preloadCache.Count == 0) return;
        if (_navigator is not { } nav || nav.Current is null)
        {
            _preloadCache.Clear();
            return;
        }
        var next = nav.PeekNext;
        var previous = nav.PeekPrevious;
        foreach (var stale in _preloadCache.Keys
                     .Where(k => !string.Equals(k, displaying, StringComparison.OrdinalIgnoreCase) &&
                                 !string.Equals(k, next, StringComparison.OrdinalIgnoreCase) &&
                                 !string.Equals(k, previous, StringComparison.OrdinalIgnoreCase))
                     .ToList())
            _preloadCache.Remove(stale);
    }

    // ---------- 하단 바 메타 요약 구성 (A9) ----------

    /// <summary>파일 크기를 자릿수에 맞는 단위로. (예: 812 B / 34.2 KB / 2.41 MB / 1.2 GB)</summary>
    private static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / 1024.0 / 1024.0 / 1024.0:0.##} GB",
        >= 1L << 20 => $"{bytes / 1024.0 / 1024.0:0.##} MB",
        >= 1L << 10 => $"{bytes / 1024.0:0.#} KB",
        _ => $"{bytes} B",
    };

    /// <summary>종류 표기: 확장자 대문자 + 비트뎁스. (예: "JPG 24-bit", 뎁스 없으면 "JPG")</summary>
    private static string FormatKind(string path, uint bitDepth)
    {
        var ext = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        return bitDepth > 0 ? $"{ext} {bitDepth}-bit" : ext;
    }

    /// <summary>픽셀당 비트 수(System.Image.BitDepth). 코덱이 지원 안 하면 0.</summary>
    private static uint ReadBitDepth(BitmapDecoder decoder)
    {
        try
        {
            var props = decoder.BitmapProperties.GetPropertiesAsync(
                new[] { "System.Image.BitDepth" }).AsTask().GetAwaiter().GetResult();
            if (props.TryGetValue("System.Image.BitDepth", out var v) && v.Value is uint depth)
                return depth;
        }
        catch
        {
            // BMP/GIF 등 속성 저장소 미지원 코덱은 무시.
        }
        return 0;
    }

    /// <summary>
    /// EXIF 요약 한 줄: 촬영일 · 카메라(제조사 모델) · 노출(셔터 f/조리개 ISO 초점거리).
    /// 정보 오버레이(ImageQuickInfo.BuildRows — A200에서 단일 빌더로 이관)의 여러 줄 표기를
    /// 하단 바용 인라인으로 압축한 것.
    /// EXIF 미지원 포맷·손상 파일은 빈 문자열.
    /// </summary>
    private static string ReadExifSummary(BitmapDecoder decoder)
    {
        try
        {
            var props = decoder.BitmapProperties.GetPropertiesAsync(new[]
            {
                "System.Photo.DateTaken", "System.Photo.CameraManufacturer",
                "System.Photo.CameraModel", "System.Photo.ExposureTime",
                "System.Photo.FNumber", "System.Photo.ISOSpeed", "System.Photo.FocalLength",
            }).AsTask().GetAwaiter().GetResult();

            var parts = new List<string>();
            if (Get(props, "System.Photo.DateTaken") is DateTimeOffset taken)
                parts.Add(taken.LocalDateTime.ToString("yyyy-MM-dd HH:mm"));

            var maker = Get(props, "System.Photo.CameraManufacturer") as string;
            var model = Get(props, "System.Photo.CameraModel") as string;
            var camera = $"{maker} {model}".Trim();
            if (camera.Length > 0) parts.Add(camera);

            var exposure = new List<string>();
            if (Get(props, "System.Photo.ExposureTime") is double sec and > 0)
                exposure.Add(sec >= 1 ? $"{sec:0.#}s" : $"1/{Math.Round(1 / sec)}s");
            if (Get(props, "System.Photo.FNumber") is double f and > 0)
                exposure.Add($"f/{f:0.#}");
            if (Get(props, "System.Photo.ISOSpeed") is ushort iso)
                exposure.Add($"ISO {iso}");
            if (Get(props, "System.Photo.FocalLength") is double mm and > 0)
                exposure.Add($"{mm:0.#}mm");
            if (exposure.Count > 0) parts.Add(string.Join(" ", exposure));

            return string.Join("  ·  ", parts);
        }
        catch
        {
            return string.Empty; // EXIF 미지원 포맷(BMP/GIF 등)·손상 파일
        }
    }

    // ---------- 회전 / 창맞춤 ----------

    /// <summary>
    /// EXIF 보정된 이미지 위에 추가하는 R 키 누적 회전(도, 0/90/180/270).
    /// 표시·복사·인쇄와 축 교환이 같은 값을 사용한다. PNG 보정 또는 네이티브 디코더가
    /// 이미 처리한 EXIF 회전·반전은 여기에 더하지 않는다.
    /// </summary>
    private int TotalRotation => _userRotation;

    private void ApplyRotation()
    {
        RotationTransform.Angle = TotalRotation;
        ImageLayoutHost.SwapsAxes = RotationSwapsAxes;
        UpdateFit();
    }

    /// <summary>
    /// 표시 축이 EXIF 보정 후 축과 뒤바뀐 상태인가 = R 키 누적 회전이 90°/270°인가.
    /// 레이아웃 제한(<see cref="UpdateFit"/>)과 트레이 해상도 2줄(A191), 인쇄 맞춤 계산
    /// (A211 배치 2)이 <b>같은 한 판정</b>을 봐야 "보이는 모양"과 "표기"가 어긋나지 않는다.
    /// </summary>
    private bool RotationSwapsAxes => TotalRotation % 180 != 0;

    // ---------- 보기 모드 (A83: 100% / Contain / Fit width / Fit height — 3모듈 공통) ----------

    /// <summary>
    /// Contain = 긴 변이 잘리지 않게 창에 맞춤(기본). <b>축소만</b> 한다 — 뷰포트보다 클 때만
    /// 줄이고 작은 이미지는 원본 크기 그대로다(A83 확정. MaxWidth/MaxHeight 제한이므로
    /// 확대 경로가 애초에 없다 — 구 이름 Fit에서 의미 변화 없음).
    /// FitWidth/FitHeight = 해당 축을 꽉 채움(반대 축은 스크롤, 확대·축소 양방향).
    /// ActualSize = 실제 픽셀 1:1. ←/→ 탐색 간에도 선택한 모드를 유지한다.
    /// </summary>
    private enum FitMode { Contain, FitWidth, FitHeight, ActualSize }

    private FitMode _fitMode = FitMode.Contain;

    /// <summary>
    /// A30 규격(A111에서 이미지에도 도입): Fit 버튼 본체가 표시·재적용할 마지막 옵션.
    /// A83 이후 100%도 플라이아웃 옵션이라 ActualSize까지 들어온다(1:1 별도 버튼은 없어졌다).
    /// 영속화하지 않는다 — 이미지 모듈은 종전대로 세션 안에서만 유지한다(A83 5항: 현행 유지).
    /// </summary>
    private FitMode _lastFitOption = FitMode.Contain;

    /// <summary>현재 보기 모드를 이미지 레이아웃에 적용한다(창맞춤은 뷰포트 크기로 제한).</summary>
    private void UpdateFit()
    {
        if (Scroller.ViewportWidth <= 0 || Scroller.ViewportHeight <= 0) return;

        var vw = Scroller.ViewportWidth;
        var vh = Scroller.ViewportHeight;
        // 90°/270° 회전 시 레이아웃 축이 바뀌므로 가로·세로 제한을 맞바꿔 적용한다.
        var swapped = RotationSwapsAxes;

        ImageControl.ClearValue(FrameworkElement.WidthProperty);
        ImageControl.ClearValue(FrameworkElement.HeightProperty);
        ImageControl.MaxWidth = double.PositiveInfinity;
        ImageControl.MaxHeight = double.PositiveInfinity;

        // WriteableBitmap의 네이티브 DesiredSize는 고배율에서 반복 확대되거나 MaxHeight를
        // 넘길 수 있다. 애니메이션은 두 축을 함께 지정하고 수동 회전 전 크기로 맞춘다.
        if (ImageControl.Source is WriteableBitmap && _pixelWidth > 0 && _pixelHeight > 0)
        {
            var scale = XamlRoot?.RasterizationScale ?? 1.0;
            var naturalWidth = _pixelWidth / scale;
            var naturalHeight = _pixelHeight / scale;
            var widthLimit = swapped ? vh : vw;
            var heightLimit = swapped ? vw : vh;
            var ratio = _fitMode switch
            {
                FitMode.Contain => Math.Min(1, Math.Min(widthLimit / naturalWidth, heightLimit / naturalHeight)),
                FitMode.FitWidth => swapped ? heightLimit / naturalHeight : widthLimit / naturalWidth,
                FitMode.FitHeight => swapped ? widthLimit / naturalWidth : heightLimit / naturalHeight,
                _ => 1,
            };
            ImageControl.Width = naturalWidth * ratio;
            ImageControl.Height = naturalHeight * ratio;
            return;
        }

        switch (_fitMode)
        {
            case FitMode.Contain:
                // 상한만 건다 = 큰 이미지는 줄고 작은 이미지는 그대로(A83 "축소만").
                ImageControl.MaxWidth = swapped ? vh : vw;
                ImageControl.MaxHeight = swapped ? vw : vh;
                break;
            case FitMode.FitWidth:
                // 명시 크기(Uniform이 비율 유지)로 작은 이미지도 좌우를 채운다.
                if (swapped) ImageControl.Height = vw;
                else ImageControl.Width = vw;
                break;
            case FitMode.FitHeight:
                if (swapped) ImageControl.Width = vh;
                else ImageControl.Height = vh;
                break;
            case FitMode.ActualSize:
                // 논리 픽셀 = 물리 픽셀 / 배율 → 화면에서 실제 픽셀 1:1로 보인다.
                if (_pixelWidth > 0 && _pixelHeight > 0)
                {
                    var scale = XamlRoot?.RasterizationScale ?? 1.0;
                    ImageControl.Width = _pixelWidth / scale;
                    ImageControl.Height = _pixelHeight / scale;
                }
                break;
        }
    }

    /// <summary>
    /// 보기 모드를 바꾼다. Fit은 ZoomFactor가 아니라 이미지의 Width/MaxWidth로 구현되므로
    /// 여기서 배율을 1.0으로 되돌린다 — 그래서 A149 줌 표시(ZoomText)는 어떤 Fit 모드에서든
    /// 100%가 정상이다(자세한 이유는 UpdateZoomText 주석).
    /// </summary>
    private void SetFitMode(FitMode mode)
    {
        _fitMode = mode;
        Scroller.ChangeView(0, 0, 1.0f, disableAnimation: true); // 줌 초기화 후 모드 적용
        UpdateFit();
    }

    /// <summary>
    /// A30 규격: Fit 버튼 본체 내용(4옵션 아이콘)과 툴팁을 마지막 옵션에 맞춘다.
    /// A144: 본체가 SplitButton에서 일반 Button(32×32)이 됐다 — 화살표는 별도
    /// DropDownButton(FitOptionsButton, 플라이아웃 전담·A34 키 없음·툴팁은 XAML 고정)이라
    /// 이 메서드는 종전대로 본체(FitButton)만 만진다.
    /// A143: 100%도 아이콘이 됐다 — 종전 "1:1" 텍스트(FontSize 13) 대신 PathIcon(부록 B 69).
    /// A184: 그 PathIcon 도형을 글자 "1:1" 형상에서 꺾쇠 프레임으로 바꿨다.
    /// A231(3차): 도형 자체를 폐기하고 <b>소형 텍스트 "100%"</b>로 갔다 — 2026-08-25
    /// "무슨 아이콘인지 알 수 없다"는 사용자 재보고 때문이다. 본체는 Button이라 Content에
    /// TextBlock을 넣을 수 있다(문서 모듈 A145의 비활성 표시와 같은 방식 — IconElement만 받는
    /// MenuFlyoutItem.Icon과 다르다).
    /// A253(4차): 옵션 이름을 "100%" → <b>"Original"</b>로 바꾸고(플라이아웃 항목 텍스트),
    /// 본체 상태 표시는 그 약자 "OR" 두 글자로 갔다(2026-08-27 사용자 지시).
    /// A260(5차·확정): 그 "OR"을 <b>테두리 상자 안의 "1:1"</b>로 바꾼다(2026-08-27 사용자 지시 —
    /// 약자보다 배율 기호가 즉시 읽힌다. A143의 "1:1" 글자가 상자를 얻어 돌아온 형태다).
    /// 조립은 <see cref="FitIcons.BuildOriginalRatioBox"/> 한 곳 — 본체는 Button이라 Content에 임의
    /// UIElement를 넣을 수 있다(IconElement만 받는 MenuFlyoutItem.Icon과 다르다).
    /// 툴팁 "Original size"·항목 이름 "Original"·A 키 표기는 A253 그대로 무변경.
    /// A298: 그 조립을 세 모듈이 복제해 갖던 것을 공용 파일 하나로 모았다(Shared/FitIcons.cs —
    /// csproj Compile Link 공유. HotkeySupport와 같은 방식). 디자인을 고칠 곳은 이제 그 한 곳이다.
    /// A299: 비활성일 때 테두리도 글자와 함께 회색이 된다(수리 내용은 그 팩토리 주석).
    /// A310: 플라이아웃 "Original" 항목도 같은 파일의 PathIcon 판본
    /// (<see cref="FitIcons.BuildOriginalRatioIcon"/>)을 쓴다 — 대입은 생성자 한 줄이다.
    /// </summary>
    private void UpdateFitButton()
    {
        (object content, string tip) = _lastFitOption switch
        {
            FitMode.FitWidth =>
                ((object)ToolbarIcons.Build(ToolbarIconKind.FitWidth), "Fit width"),
            FitMode.FitHeight =>
                (ToolbarIcons.Build(ToolbarIconKind.FitHeight), "Fit height"),
            FitMode.ActualSize =>
                (FitIcons.BuildOriginalRatioBox(), "Original size"),
            _ => (ToolbarIcons.Build(ToolbarIconKind.FitContain),
                "Contain - the whole image fits, never enlarged"),
        };
        FitButton.Content = content;
        ToolTipService.SetToolTip(FitButton, FitTip(tip)); // A34: 표기는 키 상수에서
    }

    /// <summary>
    /// 본체 툴팁 = "지금 표시 중인 옵션 (F) · Original (A)" — 1:1 버튼이 사라져도 A 키 표기가
    /// 남게 병합한다(A111). 두 표기 모두 키 상수에서 조립한다(A34 표기 규칙).
    /// A253: 뒤쪽 표기어가 "100%" → "Original"(플라이아웃 항목 이름과 같은 말로 통일).
    /// </summary>
    private static string FitTip(string description) =>
        $"{HotkeySupport.Tip(description, FitKey)} · {HotkeySupport.Tip("Original", ActualSizeKey)}";

    /// <summary>
    /// A230(v0.234.0) → A249(v0.246.0, 정면 반전): Fit 조절기 2개(본체 + 화살표)를 빈 상태에서
    /// 접던 것을 되돌려 <b>표시는 늘 유지하고 활성만</b> 여닫는다(2026-08-27 사용자 지시 —
    /// "현재 모듈에서 쓰는 버튼류는 항상 표시, 사용 불가면 비활성으로만"). A145의 "항상 보이되
    /// 비활성" 원칙이 이 조절기에도 다시 적용된 상태다.
    /// 판정 축은 A230 그대로 = "볼 파일이 있는가"(<c>_navigator.Current</c>), 유일한 호출 지점도
    /// 그대로 <see cref="UpdateStatusBar"/>의 두 분기다.
    /// A·F 키 차단은 가시성이 아니라 여기서 세우는 IsEnabled가 진다 — HotkeySupport의 통과
    /// 게이트가 버튼의 <c>IsEnabled</c>와 <c>Visibility</c>를 <b>둘 다</b> 보기 때문에
    /// (Shared/HotkeySupport.cs:61) 비활성만으로도 키가 새지 않는다. 그래서 A230이 "부모가 아니라
    /// 버튼 각각을 접는다"고 못 박았던 근거(가시성 게이트)는 IsEnabled 게이트가 그대로 대체한다.
    /// </summary>
    private void SetFitControlEnabled(bool enabled)
    {
        FitButton.IsEnabled = enabled;
        FitOptionsButton.IsEnabled = enabled;
    }

    /// <summary>
    /// A251(v0.246.0): 회전 버튼 활성 = <b>볼 그림이 있는가</b>(Fit 조절기와 같은 축 —
    /// <c>_navigator.Current</c>). 종전에는 IsEnabled 관리가 전무해 빈 상태(중앙 = 셸 썸네일
    /// 탐색기)에서도 활성이었고, 클릭·R 키가 <c>_userRotation</c>만 무의미하게 돌렸다
    /// (다음 로드에서 리셋되는 죽은 활성 버튼). A249 정책의 이미지 적용분이다.
    /// R 키는 <see cref="HotkeySupport"/>의 IsEnabled 게이트가 자동으로 막는다(Bind 등록 —
    /// 비활성이면 args.Handled를 false로 되돌려 그대로 흘려보낸다).
    /// 두 분기(파일 있음·없음)에 공통이라 <see cref="UpdatePrintButton"/>과 나란히 분기 앞에서
    /// 한 번만 부른다 — 판정은 이 메서드가 같은 축을 직접 읽는다.
    /// </summary>
    private void UpdateRotateButton() => RotateButton.IsEnabled = _navigator?.Current is not null;

    /// <summary>A30 규격: 플라이아웃에서 옵션 선택 — 즉시 적용하고 버튼 표시를 그 옵션으로 바꾼다.</summary>
    private void SelectFitOption(FitMode option)
    {
        _lastFitOption = option;
        SetFitMode(option);
        UpdateFitButton();
    }

    /// <summary>A30 규격: 본체 클릭 = 버튼에 표시된 마지막 옵션 재적용
    /// (A144: SplitButton 본체 → 일반 Button — 시그니처만 RoutedEventArgs로 바뀌었다).</summary>
    private void OnFitClick(object sender, RoutedEventArgs e) => SetFitMode(_lastFitOption);

    private void OnFitActualSizeClick(object sender, RoutedEventArgs e) => SelectFitOption(FitMode.ActualSize);

    private void OnFitContainClick(object sender, RoutedEventArgs e) => SelectFitOption(FitMode.Contain);

    private void OnFitWidthClick(object sender, RoutedEventArgs e) => SelectFitOption(FitMode.FitWidth);

    private void OnFitHeightClick(object sender, RoutedEventArgs e) => SelectFitOption(FitMode.FitHeight);

    private void OnScrollerSizeChanged(object sender, SizeChangedEventArgs e) => UpdateFit();

    private void RotateClockwise()
    {
        _copyGate.Invalidate();
        _userRotation = (_userRotation + 90) % 360;
        ApplyRotation();
        // A191: 한 번 돌 때마다 트레이의 가로·세로 표기가 뒤바뀐다(수동 회전 90°/270° ↔ 0°/180°).
        // 두 번 눌러 180°가 된 경우처럼 표기가 그대로면 셸의 ComposeKey 선비교가 재합성을 막는다 —
        // 여기서 조건을 따지지 않는 이유다(정사각 이미지도 같은 방어에 걸린다).
        TrayStatusChanged?.Invoke();
    }

    // ---------- 탐색 / 삭제 ----------

    private async Task MoveAsync(bool forward)
    {
        if (_navigator is null) return;
        var moved = forward ? _navigator.MoveNext() : _navigator.MovePrevious();
        if (!moved) return; // 끝에서는 순환하지 않고 멈춤
        // A348: 로드 시작 **전에** 셸에 새 현재 파일을 알린다 — 오토리피트로 이 로드가 다음 스텝에
        // 폐기되더라도(LoadCurrentAsync의 현재 파일 재검증) 좌 리스트 표시는 한 칸도 건너뛰지 않는다.
        if (_navigator.Current is { } moving) CurrentPathChanged?.Invoke(moving);
        await LoadCurrentAsync();
    }

    private async Task DeleteCurrentAsync()
    {
        var path = _navigator?.Current;
        if (_navigator is null || path is null) return;

        try
        {
            // A355: 파일 취득·삭제를 워커에서 한다 — UI 스레드에서 WinRT 셸 호출을 await하면
            // await 앞의 호출 구간이 동기로 COM을 왕복하고, 그 대기가 메시지를 펌프해 XAML의
            // 큐된 작업을 재진입시켜 프로세스가 죽는다(A352가 힙 덤프로 확정). StorageFile은
            // agile이라 워커 안에서 만들어 그 자리에서 쓰는 이 형태가 가장 안전하다.
            // 시한 초과·실패는 종전과 같은 catch(아래 실패 문구)로 접힌다.
            await Worker.Run(_ =>
            {
                var file = ShellWait(StorageFile.GetFileFromPathAsync(path));
                ShellWait(file.DeleteAsync(StorageDeleteOption.Default)); // 휴지통으로
            });
            // A346: 주입 목록을 쓰고 있어도 여기서는 종전대로 즉시 제거한다 — 탐색기 감시 재스캔이
            // 곧 SetBrowseOrder로 새 목록을 주지만 그 사이의 ◀/▶가 지워진 파일을 가리키면 안 된다.
            // 재주입 시점에는 아래 LoadCurrentAsync가 이미 이웃으로 옮겨 간 뒤라 새 현재 파일이
            // 목록에 있고, 인덱스는 FromOrdered가 경로로 다시 찾는다.
            _navigator.Remove(path);
            _preloadCache.Remove(path); // A194 — 삭제된 파일의 선읽기 잔재 제거(이어지는 표시는
                                        // 이웃 캐시 히트가 그대로 통한다 — LoadCurrentAsync 조회)
            // A348: 삭제로 옮겨 간 이웃도 "보여 주려는 파일" 변경이다 — 로드 전에 알린다.
            // 마지막 한 장을 지웠으면 Current가 null이라(볼 파일 없음) 쏘지 않는다.
            if (_navigator.Current is { } neighbor) CurrentPathChanged?.Invoke(neighbor);
            await LoadCurrentAsync(); // 다음(마지막이었다면 이전) 이미지 표시
        }
        catch (Exception ex)
        {
            FileNameText.Text = $"Failed to delete: {Path.GetFileName(path)} ({ex.Message})";
        }
    }

    // ---------- 전체화면 ----------
    // A151: F11/Esc 액셀러레이터·⛶ 버튼은 제거 — 전체화면은 셸의 3단 모드 체계
    // (Enter 순환·Alt+Enter·Esc·모드 버튼)가 담당한다. 이 뷰에는 더블클릭 토글만 남는다
    // A442: 더블클릭도 셸의 전환 경로로 요청해 정상 위치·크기 복원과 같은 가드를 쓴다.
    // 중첩 All Readable은 요청 수명을 전달하며, 해제된 이미지의 늦은 입력은 무효다.

    private void ToggleFullScreen()
    {
        if (!IsLoaded || XamlRoot is null) return;
        FullscreenToggleRequested?.Invoke(new(() => IsLoaded && XamlRoot is not null));
    }

    // ---------- 상태바 ----------

    private void UpdateStatusBar()
    {
        // A211: 인쇄 버튼 활성은 아래 두 분기(파일 있음·없음)에 공통이라 분기 앞에서 한 번 갱신한다.
        // 이 메서드는 표시 상태가 확정된 뒤에만 불린다(Source·_printBytes 대입 다음) — 호출 지점
        // 생성자 빈 상태와 LoadCurrentAsync 성공/빈 상태에서 호출한다.
        // 예외는 로드 실패 경로 하나뿐이고 거기서는 직접 부른다(그쪽 주석 참조).
        // A230 → A249: Fit 조절기의 활성 전환도 이 메서드의 두 분기가 겸한다 — 판정 축은 이미
        // 여기 있는 "현재 파일 경로"(_navigator.Current) 하나뿐이라 전환 지점을 새로 만들지 않는다.
        // (A230은 같은 자리에서 Visibility를 여닫았고, A249가 그것을 IsEnabled로 되돌렸다.)
        // 로드 실패(위 예외 경로)는 파일 자체는 열려 있고 ←/→ 탐색도 유효하므로 조절기를 끄지
        // 않는다 — 인쇄 버튼(CanPrintNow = 표시 중인 비트맵 축)과 판정 축이 다른 자리다.
        // A251: 회전 버튼도 두 분기 공통이라 인쇄 버튼과 나란히 여기서 한 번 갱신한다.
        UpdatePrintButton();
        UpdateRotateButton();
        var path = _navigator?.Current;
        if (path is null)
        {
            SetFitControlEnabled(false); // A249: 빈 상태 = 중앙이 셸 썸네일 탐색기 — 보이되 비활성
            FileNameText.Text = "No file open";
            ZoomText.Text = string.Empty;
            MetaText.Text = string.Empty;
            ToolTipService.SetToolTip(MetaText, null);
            return;
        }

        SetFitControlEnabled(true); // A249: 볼 파일이 있다 — 조절기 활성
        FileNameText.Text = Path.GetFileName(path);
        // A149: 파일명 오른쪽에 나머지 정보를 한 덩어리로. 좁으면 말줄임되므로 전체는 툴팁으로.
        var meta = BuildMetaText();
        MetaText.Text = meta;
        ToolTipService.SetToolTip(MetaText, meta.Length > 0 ? meta : null);
        // ChangeView가 실제 변화를 만들지 않으면(이미 100%였다) ViewChanged가 안 올 수 있어
        // 파일이 바뀔 때는 여기서도 한 번 맞춘다.
        UpdateZoomText();
        // A22(v0.108.0): 드라이브 표시는 파일이 열려 있을 때가 아니라 없을 때만 —
        // 여기서 조회하던 v0.47.0 텍스트는 셸이 주입하는 공용 드라이브 줄로 대체됐다.
    }

    /// <summary>
    /// A149 확정 순서: 해상도 · 확장자(비트뎁스) · 용량 · 순번, 그 뒤에 A9의 EXIF 요약.
    /// 파일명은 별도 TextBlock(FileNameText)이라 여기 들어오지 않는다 — 좁은 폭에서 파일명이
    /// 먼저 살아남아야 하기 때문(XAML의 Auto/* 배분).
    /// 빈 조각은 건너뛴다 = 구분자만 남는 "  ·    ·  " 같은 모양이 생기지 않는다.
    /// </summary>
    private string BuildMetaText()
    {
        var parts = new List<string>();
        if (_pixelWidth > 0) parts.Add($"{_pixelWidth}×{_pixelHeight}");
        if (_kindText.Length > 0) parts.Add(_kindText);
        if (_sizeText.Length > 0) parts.Add(_sizeText);
        if (PositionText() is { Length: > 0 } position) parts.Add(position);
        if (_exifText.Length > 0) parts.Add(_exifText);
        return string.Join("  ·  ", parts);
    }

    /// <summary>
    /// A149: 현재 배율 표시. 출처는 Scroller.ZoomFactor 하나뿐이다(전용 필드를 두지 않는다).
    /// <para>
    /// Fit 버튼 본체 표기와 겹쳐 보이지만 역할이 다르다 — 버튼은 <b>모드</b>(1:1 / Contain /
    /// Fit width / Fit height), 여기는 <b>실제 배율</b>이다. Fit이 ZoomFactor가 아니라
    /// Width/MaxWidth로 구현돼 있어(UpdateFit) SetFitMode가 배율을 1.0으로 되돌리므로
    /// "Fit width인데 100%"가 정상이다 — 모순이 아니니 뒤집지 말 것.
    /// </para>
    /// 팬(A148)·휠 줌은 매 프레임 ViewChanged를 부르므로 값이 같으면 대입하지 않는다.
    /// </summary>
    private void UpdateZoomText()
    {
        // 판정 기준은 "표시 중인 비트맵이 있는가" — 파일 없음(경로 null)과 로드 실패를 한 조건으로
        // 덮는다(둘 다 Source를 null로 만든다). 실패 뒤 창 크기 변경 같은 늦은 ViewChanged가
        // 배율을 되살리지 않게 하려면 경로가 아니라 이 상태를 봐야 한다.
        var text = ImageControl.Source is null
            ? string.Empty
            : $"{Scroller.ZoomFactor * 100:0}%";
        if (ZoomText.Text == text) return;
        ZoomText.Text = text;
    }

    private void OnScrollerViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) =>
        UpdateZoomText();

    private string PositionText() =>
        _navigator is { Count: > 0 } nav ? $"{nav.CurrentIndex + 1}/{nav.Count}" : string.Empty;

    // ---------- 입력 핸들러 ----------

    private async void OnPreviousInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await MoveAsync(forward: false);
    }

    private async void OnNextInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await MoveAsync(forward: true);
    }

    private async void OnDeleteInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await DeleteCurrentAsync();
    }

    /// <summary>
    /// 더블클릭 = 전체화면 토글. 이 핸들러는 UserControl <b>루트</b>에 걸려 있어(XAML) 팬을
    /// 배선한 콘텐츠 프레젠터와 층이 다르다 — 프레젠터에서 Handled를 세워도 여기까지 오므로
    /// 방금 팬이 있었으면 시간 창으로 막는다(A148). 삼킬 때도 Handled는 세운다:
    /// 여기서 통과시키면 상위(셸)의 다른 더블탭 해석이 뒤늦게 붙을 수 있다.
    /// </summary>
    private void OnDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        e.Handled = true;
        if (IsPanSuppressingDoubleTap()) return; // 밀어서 보다 손 뗀 직후 — 전체화면 전환은 사고다
        ToggleFullScreen();
    }

    private void OnRotateButtonClick(object sender, RoutedEventArgs e) => RotateClockwise();

    // ---------- 하단 바 버튼 핫키 (A34) ----------

    /// <summary>Fit 키 — 툴팁 표기(UpdateFitButton)와 액셀러레이터가 이 한 값을 함께 쓴다.</summary>
    private const VirtualKey FitKey = VirtualKey.F;

    /// <summary>
    /// 100%(1:1) 키 — A111에서 1:1 버튼이 사라진 뒤로도 A는 그대로 100% 적용이다(A107 확정:
    /// 문자 핫키 전부 유지). 대상만 Fit 버튼의 100% 옵션 적용 액션으로 옮겼다.
    /// </summary>
    private const VirtualKey ActualSizeKey = VirtualKey.A;

    /// <summary>
    /// A34: 하단 바 버튼에 단독 문자 키를 걸고 툴팁 "(키)" 표기까지 같은 호출에서 만든다 —
    /// 키와 표기가 어긋날 수 없다. 텍스트 입력·탐색기 파일 리스트에 포커스가 있으면
    /// HotkeySupport가 키를 삼키지 않고 통과시킨다(A32/A84 통과 규칙 재사용).
    /// R(회전)은 v0.29.0부터 있던 키를 XAML 액셀러레이터에서 여기로 옮긴 것 — 의미는 그대로다.
    /// A(100%)·F(Fit)는 영상·문서 모듈과 같은 뜻으로 통일한 키 — A111부터 둘 다 Fit 버튼에 건다
    /// (버튼이 하나로 합쳐졌을 뿐, 키 동작은 무변경). 툴팁은 상태를 따라가므로 UpdateFitButton()이
    /// 두 키 표기를 함께 만든다(Bind 대신 Register + 자체 툴팁).
    /// <para>
    /// A249/A251: 세 키(R·A·F) 모두 빈 상태에서 <b>버튼 비활성</b>만으로 차단된다 —
    /// HotkeySupport의 통과 게이트가 버튼의 IsEnabled와 Visibility를 둘 다 보기 때문이다
    /// (Shared/HotkeySupport.cs:61). 버튼을 접지 않아도 키는 새지 않는다.
    /// </para>
    /// </summary>
    private void SetupHotkeys()
    {
        HotkeySupport.Bind(this, RotateButton, VirtualKey.R,
            "Rotate 90° clockwise", RotateClockwise);
        HotkeySupport.Register(this, FitButton, ActualSizeKey,
            () => SelectFitOption(FitMode.ActualSize));
        HotkeySupport.Register(this, FitButton, FitKey, () => SetFitMode(_lastFitOption));
        UpdateFitButton(); // Fit 툴팁은 표시 상태를 따라가므로 초기값도 여기서 만든다
    }

    // ---------- 인쇄 (A211 배치 2, v0.221.0 — 계약 = IPrintPageProvider, 소비자 = 셸 PrintHost) ----------
    // 사양 단일 원본 = docs/A211-print-research.md §3-2 + 부록 B 78(이미지 = contain 고정·배치 옵션 없음).
    // 이 절이 하는 일은 셋뿐이다: ① "지금 인쇄 가능한가"를 표시 상태에서 답한다 ② 1페이지짜리
    // 인쇄 전용 요소를 매 호출 새로 조립한다 ③ 하단 바 버튼 클릭을 셸로 흘린다.
    // 대화상자·미리보기·페이지 수명은 전부 셸(PrintHost)이 갖는다 — 여기서 인쇄 API를 만지지 않는다.

    /// <summary>
    /// 모듈 하단 바 인쇄 버튼(PrintButton) → 셸 인쇄 단일 경로(MainWindow.RequestPrint).
    /// 셸이 ShowModule에서 구독한다 — 뷰는 셸을 모른 채 신호만 쏜다(계약 규정).
    /// </summary>
    public event Action? PrintRequested;

    /// <summary>
    /// 지금 인쇄할 그림이 있는가 = <b>표시 중인 비트맵</b>(첫 항)과 <b>그 재료</b>(둘째 항)가 함께 있는가.
    /// 첫 항의 기준은 <see cref="UpdateZoomText"/>가 쓰는 것과 같다(<c>ImageControl.Source</c>) —
    /// "파일 없음"과 "로드 실패"를 한 조건으로 덮는 이 뷰의 관용구다. 둘째 항은 페이지를 실제로
    /// 만들 수 있는지(<see cref="_printBytes"/>)이고, 두 값은 늘 같은 자리에서 함께 세워지고 비워진다.
    /// 빈 뷰(파일 없음)는 false — 셸 Ctrl+P·하단 바 버튼 둘 다 잠잠해진다.
    /// </summary>
    public bool CanPrintNow => ImageControl.Source is not null && _printBytes is { Length: > 0 };

    /// <summary>OS 인쇄 큐·대화상자에 뜰 작업 이름 = 파일 이름. 비면 셸이 앱 이름으로 대체한다.</summary>
    public string PrintJobName =>
        _navigator?.Current is { } path ? Path.GetFileName(path) : string.Empty;

    /// <summary>
    /// 이미지는 언제나 <b>1페이지</b>다(부록 B 78 — 배치 옵션 UI 없음, 여러 장 모아 찍기 없음).
    /// 규격(용지·해상도)에 따라 달라질 여지가 없어 <paramref name="spec"/>은 보지 않는다.
    /// 인쇄할 그림이 없으면 0 — 셸이 안내 페이지 1장으로 대체한다(계약).
    /// </summary>
    public int GetPrintPageCount(PrintPageSpec spec) => CanPrintNow ? 1 : 0;

    /// <summary>
    /// 인쇄 페이지 1장을 새로 조립한다 — 용지 크기의 <c>Canvas</c>(흰 배경) 위에 새 <c>Image</c> 하나.
    /// 미리보기(GetPreviewPage)와 본인쇄(AddPages)가 <b>같은 이 메서드</b>를 타므로 호출마다
    /// 새 인스턴스를 만든다(v0.174.1 교훈 — WinUI 요소는 부모가 하나뿐이다. 넘긴 참조는 셸이 쓰고 버린다).
    /// <para>
    /// 맞춤(contain)은 <b>용지 전체가 아니라 인쇄 가능 영역(Imageable)</b> 기준이다 — 용지 기준으로
    /// 잡으면 프린터가 물리적으로 못 찍는 가장자리에서 그림이 잘린다. 배율은 상한을 두지 않는다:
    /// 부록 B 78의 "여백 안 최대"가 확정 사양이고, 원본 크기(DPI 반영) 배치는 그 자리에서 기각됐다.
    /// 화면 Contain(A83)이 "축소만"인 것과 다른데, 그쪽은 작은 그림이 화면에서 뭉개지지 않게 하는
    /// 화면 전용 결정이라 종이에는 그대로 옮기지 않는다(의도된 차이 — 뒤집지 말 것).
    /// </para>
    /// <para>
    /// 회전은 화면과 <b>같은 한 값</b>(<see cref="TotalRotation"/>)을 그대로 옮긴다. 90°/270°에서는
    /// 종이 위에서 차지하는 축이 뒤바뀌므로(<see cref="RotationSwapsAxes"/>) 맞춤 계산의 폭·높이를
    /// 맞바꾼다 — 이 교환을 빼먹으면 세로 사진이 잘리는 고전 버그가 된다.
    /// 요소의 <b>레이아웃</b> 크기는 회전 전 축 그대로다(RotateTransform은 RenderTransform이라
    /// 레이아웃을 바꾸지 않는다). 그래서 회전 후 축으로 구한 배율을 원본 축에 곱해 크기를 주고,
    /// 배치는 <b>Canvas 절대 좌표</b>로 한다: 90°/270°에서는 회전 전 상자가 영역보다 넓을 수 있는데
    /// (예: 가로 사진을 세로 용지에 눕혀 찍을 때) Canvas는 자식을 항상 <b>원하는 크기 그대로</b>
    /// 배치해 잘림 여지가 없다(Grid의 정렬 배치는 슬롯보다 큰 자식에서 레이아웃 잘림 규칙에
    /// 걸릴 수 있다 — 그 규칙에 기대지 않는다). 좌표는 회전 중심(요소 중앙)이 영역 중앙에 오도록
    /// 잡으므로, 회전 후 그림은 인쇄 가능 영역 한가운데에 앉는다.
    /// </para>
    /// <para>
    /// 비동기: 계약이 Task를 돌려주는 이유가 여기 있다 — <b>디코드가 끝난 뒤에야</b> 반환한다.
    /// 먼저 반환하면 미리보기·인쇄물이 빈 페이지가 된다. 디코드 폭은 줄이지 않는다(DecodePixelWidth
    /// 미지정 = 원본 해상도) — 종이 해상도는 프린터가 정하고, 여기서 줄이면 되돌릴 수 없다.
    /// 그래서 <paramref name="spec"/>의 DpiX/DpiY도 보지 않는다(그 값은 PDF처럼 <b>우리가</b>
    /// 래스터화하는 공급자용이다 — 조사 §1-ⓒ).
    /// </para>
    /// null을 돌려주면 셸이 안내 페이지로 대체한다(인쇄 파이프는 계속 간다) — 예외를 던지지 않는다.
    /// </summary>
    public async Task<object?> CreatePrintPageAsync(int pageNumber, PrintPageSpec spec)
    {
        if (pageNumber != 1) return null;                       // 1페이지 고정 — 그 밖의 요청은 규격 위반
        if (_printBytes is not { Length: > 0 } bytes) return null;
        // 대기 중 탐색·회전이 일어나도 이 페이지는 같은 표시 상태의 바이트·크기·각도를 사용한다.
        var pixelWidth = _pixelWidth;
        var pixelHeight = _pixelHeight;
        var rotation = TotalRotation;

        // 매 호출 새 BitmapImage — 표시용 소스를 나눠 쓰지 않는다(_printBytes 주석의 공유 판정).
        // 스트림 → BitmapImage 변환은 LoadCurrentAsync와 같은 관용구다(dispose 시점 포함).
        var bitmap = new BitmapImage();
        using (var stream = new MemoryStream(bytes))
            await bitmap.SetSourceAsync(stream.AsRandomAccessStream());

        // EXIF 보정 후 크기: 표시 경로가 확정해 둔 값이 정본이고, 그걸 못 읽은 파일
        // (메타데이터 미지원·손상)은 방금 디코드한 비트맵 크기로 대신한다.
        var sourceWidth = pixelWidth > 0 ? (double)pixelWidth : bitmap.PixelWidth;
        var sourceHeight = pixelHeight > 0 ? (double)pixelHeight : bitmap.PixelHeight;
        if (sourceWidth <= 0 || sourceHeight <= 0) return null;

        // 인쇄 가능 영역. 규격이 영역을 안 주면(0 이하 — 이상 규격 방어) 용지 전체를 영역으로 본다
        // (셸 PrintHost의 예비 규격도 같은 형: 용지 = 영역).
        var areaWidth = spec.ImageableWidth > 0 ? spec.ImageableWidth : spec.PageWidth;
        var areaHeight = spec.ImageableHeight > 0 ? spec.ImageableHeight : spec.PageHeight;
        var areaX = spec.ImageableWidth > 0 ? spec.ImageableX : 0;
        var areaY = spec.ImageableHeight > 0 ? spec.ImageableY : 0;
        if (areaWidth <= 0 || areaHeight <= 0) return null;

        // 종이 위에서 차지하는 축(회전 반영) 기준으로 배율을 구한다 — 90°/270°면 폭·높이 교환.
        var swapped = rotation % 180 != 0;
        var printedWidth = swapped ? sourceHeight : sourceWidth;
        var printedHeight = swapped ? sourceWidth : sourceHeight;
        var scale = Math.Min(areaWidth / printedWidth, areaHeight / printedHeight);
        if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0) return null;

        var layoutWidth = sourceWidth * scale;   // 회전 전(레이아웃) 크기
        var layoutHeight = sourceHeight * scale;
        // 타입 이름 주의: 이 네임스페이스(KOTU.Module.Image) 안에서 `Image`는 네임스페이스로 먼저
        // 해석되므로 XAML 요소 타입은 반드시 완전 이름으로 적는다(SponsorAds.Apply와 같은 형).
        var image = new Microsoft.UI.Xaml.Controls.Image
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            Width = layoutWidth,
            Height = layoutHeight,
            RenderTransformOrigin = new Windows.Foundation.Point(0.5, 0.5), // 요소 중앙을 회전 중심으로
            RenderTransform = new RotateTransform { Angle = rotation },
        };
        // 회전 중심(= 요소 중앙)을 인쇄 가능 영역 중앙에 맞춘다 → 회전 후 그림이 영역 한가운데.
        Canvas.SetLeft(image, areaX + ((areaWidth - layoutWidth) / 2));
        Canvas.SetTop(image, areaY + ((areaHeight - layoutHeight) / 2));

        // 색은 명시 지정(흰 종이) — 테마 브러시는 다크 테마에서 검정으로 풀려 온 페이지가 잉크가 된다(계약 규칙).
        var page = new Canvas
        {
            Width = spec.PageWidth,
            Height = spec.PageHeight,
            Background = new SolidColorBrush(Microsoft.UI.Colors.White),
        };
        page.Children.Add(image);
        return page;
    }

    /// <summary>
    /// 인쇄 버튼 활성 = <see cref="CanPrintNow"/>(부록 B 78 규격 — 인쇄할 콘텐츠가 없으면 비활성).
    /// 셸 Ctrl+P는 이 버튼을 보지 않고 같은 속성을 직접 물으므로(MainWindow.RequestPrint)
    /// 버튼 표기와 키 동작이 어긋날 수 없다.
    /// </summary>
    private void UpdatePrintButton()
    {
        PrintButton.IsEnabled = CanPrintNow;
        UpdateImageCopyMenuState();
    }

    /// <summary>버튼 클릭 = 셸에 인쇄 요청 신호 1발(배선은 셸이 — 계약 문서 규정).</summary>
    private void OnPrintButtonClick(object sender, RoutedEventArgs e) => PrintRequested?.Invoke();

    // ---------- Ctrl 정보 오버레이 (v0.25.0) ----------

    /// <summary>
    /// 파일·해상도 + EXIF. A150에서 라벨·값 행 목록으로 이식했고, A200에서 행 구성 전체를
    /// <see cref="ImageQuickInfo.BuildRows"/>(단일 빌더)로 이관했다 — 셸의 썸네일 선택 조회와
    /// 같은 출력을 내기 위함(두 경로 표시 불일치 금지). EXIF는 표시 키 전부 나열·값 없으면
    /// 빈칸(A150 "행 생략"의 반전 — 상세 규칙은 ImageQuickInfo 주석), 미지원 포맷은 기본 정보만.
    /// 해상도는 빌더가 원본 디코더 헤더에서 읽으며, 방향 보정 후 화면 기준인 _pixelWidth와 다를 수 있다.
    /// </summary>
    public async Task<IReadOnlyList<ContentInfoItem>?> GetContentInfoAsync()
    {
        var path = _navigator?.Current;
        if (path is null) return null;

        // 파일 크기·EXIF 조회는 파일 I/O — 워커에서 만들어 결과 목록만 받는다(A42).
        try
        {
            return await Worker.Run(_ => ImageQuickInfo.BuildRows(path));
        }
        catch
        {
            return null; // 오버레이 정보는 부가 기능
        }
    }

    private static object? Get(IDictionary<string, Windows.Graphics.Imaging.BitmapTypedValue> props, string key) =>
        props.TryGetValue(key, out var v) ? v.Value : null;
}
