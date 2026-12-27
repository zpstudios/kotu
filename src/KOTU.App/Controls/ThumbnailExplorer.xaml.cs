using Microsoft.UI.Xaml.Controls.Primitives;
using KOTU.Core.Collections;
using System.Text;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.System;
using KOTU.Core.Diagnostics; // A352 배치 1: 트레이스 로그(DiagTrace)
using KOTU.Core.IO; // A353: 쓰기 잠금을 가진 파일도 읽는 공유 열기(SharedRead)
using KOTU.Core.Routing;
using KOTU.Core.Threading;
using KOTU.Input;

namespace KOTU.App.Controls;

/// <summary>
/// 중앙 썸네일 탐색기 뷰 (A93) — S1(콘텐츠 없음·모듈만 실행)의 중앙 구획.
/// A81(v0.101.0)의 "좌 도크 열림 시 중앙 탐색기 숨김"을 대체한다 — S1 중앙은 항상 이 뷰다.
/// 목록은 좌 도크 리스트(ExplorerPane)가 원본: 정렬(A5)·필터(A7)가 적용된 표시 목록을
/// 셸이 ShowEntries로 밀어 넣는다(ExplorerPane.ViewChanged 경유) — 어느 쪽에서 폴더를 바꿔도
/// 둘 다 같은 목록을 그린다. 더블클릭 열기·새 인스턴스 이벤트도 ExplorerPane과 같은 배선이라
/// 셸의 기존 라우팅(OpenFileRouted·A24)을 그대로 쓴다.
/// 열 수 = 12 − 3×(열린 패널 수), 즉 6/9/12(A417). A433 정정은 열 수를 고정하고
/// 타일 폭에 맞춰 체크·배지와 그 여백만 축소한다. 충분히 넓으면 원래 조작부 크기를 쓴다.
/// <para>
/// A345 배치 3(UI 가상화): 이 표면은 더 이상 타일 컨테이너를 직접 만들지 않는다 —
/// <c>ShowEntries</c>가 뷰모델 목록(<see cref="ExplorerEntryVm"/>)을 <c>ItemsSource</c>로
/// 대입하면 XAML이 <b>화면에 보이는 타일만</b> 실체화한다(DataTemplate + x:Bind +
/// ContainerContentChanging — 정본 선례는 PdfPane, 좌 리스트 판본은 배치 2). 그와 함께
/// 사라진 것: 분할 조립 루프(A192)·실체화 상한과 안내 타일·뷰포트 지연 미리보기(A339
/// DeferPreview). 미리보기 갈래는 위상 0(폴백 타일을 동기로) → 위상 1(비동기 요청)로 옮겼다.
/// </para>
/// <para>
/// <b>미리보기 2갈래 (A352 배치 4 개정)</b>: ① 폴더 = 글리프(위상 0에서 끝)
/// ② <b>그 외 전 파일 = 워커 셸 썸네일</b>(A242 — 로컬 이미지 원본도 클라우드 전용
/// (placeholder) 파일도 같은 길이다. placeholder는 워커의 cachedOnly로 캐시·클라우드 제공
/// 썸네일만 요청해 A175 하이드레이션 금지를 지킨다. 텍스트 프리뷰 A233만 그 앞에 끼어든다).
/// 배치 2에서 로컬 이미지 원본 직접 디코드(<c>BitmapImage.UriSource</c>)를, 배치 4에서
/// placeholder 전용 UI 스레드 갈래(FillCachedThumbnailAsync)를 차례로 없앤 결과다.
/// </para>
/// <para>
/// <b>불가침 규칙(A352 배치 4 — 확정 원인)</b>: <b>UI 스레드에서 WinRT 셸 API
/// (<c>StorageFile</c> 취득 · <c>GetThumbnailAsync</c> · 속성 조회)를 부르지 않는다.</b>
/// 힙 포함 크래시 덤프의 stowed 스택 46프레임이 원인을 확정했다: 관리 코드 →
/// windows.storage.dll → combase(교차 아파트 COM 호출) → rpcrt4 → combase 대기 →
/// user32 메시지 펌프(<c>CoWaitForMultipleHandles</c>가 <b>메시지를 펌프한다</b>) →
/// CoreMessaging 디스패치 → Microsoft.UI.Xaml.dll 내부 작업 → RoFailFast(E_UNEXPECTED).
/// 즉 UI 스레드의 셸 호출은 그 대기 동안 XAML의 큐된 작업(레이아웃·컨테이너 준비·바인딩)을
/// <b>재진입</b>시키고, XAML은 자기 상태 불일치를 만나 관리 예외 없이 프로세스를 죽인다
/// (WinUI 3는 STA라 이 재진입이 가능하다 — UWP의 ASTA와 다른 점이다). <c>await</c> 앞의
/// 호출 자체가 UI 스레드에서 동기로 COM을 왕복하므로 async라는 사실은 방어가 되지 않는다.
/// 짝 규칙: <b>XAML 콜백(ContainerContentChanging · 위상 콜백 · SizeChanged · Loaded) 안에서는
/// 비동기 발사도 시작하지 않는다</b> — 발사 함수의 첫 <c>await</c> 앞 동기 구간이 곧 XAML
/// 작업 안이기 때문이다. 발사는 <c>DispatcherQueue.TryEnqueue</c>로 한 틱 미룬다.
/// </para>
/// <para>
/// <b>이 표면의 전제가 뒤집힌 지점</b>: 종전 주석이 곳곳에서 근거로 삼던 "타일은 재사용되지
/// 않는다 · ShowEntries가 전량 새로 만든다"는 이제 거짓이다. 컨테이너는 스크롤하는 동안
/// 다른 파일의 타일로 <b>재활용</b>된다. 그래서 낡음 방어가 두 겹이다:
/// ① 폴더 전환은 종전대로 <c>_showSeq</c> 대조, ② <b>같은 폴더 안 재활용</b>은
/// <c>ReferenceEquals(item.Content, vm)</c> 대조 — seq는 후자를 못 막는다(폴더가 안 바뀌었으니).
/// 비동기 완료가 화면을 만지기 전에는 반드시 둘 다 통과해야 하고, 통과하지 못한 결과도
/// <b>뷰모델 캐시에는 남긴다</b>(그 항목이 다시 실체화될 때 IO 없이 즉시 그려진다).
/// </para>
/// </summary>
public sealed partial class ThumbnailExplorer : UserControl
{
    /// <summary>
    /// 미리보기 요청 폭 상한(물리 px) — 원본 크기 디코드로 메모리가 폭주하지 않게.
    /// 미리보기 요청이 한 경로(워커 FetchTilePreview)로 통일된 A352 배치 4부터는 그 한 곳이
    /// 쓰는 값이다 — placeholder도 같은 폭으로(옵션만 ReturnOnlyIfCached) 요청하므로 같은 파일이
    /// 경로에 따라 다른 선명도로 뜨는 일이 없다.
    /// (A352 배치 2 이전에는 세 번째로 이미지 실디코드 StartImagePreview의
    /// BitmapImage.DecodePixelWidth가 있었다 — 그 갈래를 폐기하면서 로컬 이미지도 ②를 쓴다.
    /// 요청 폭이 같으므로 화질은 종전과 동일하다.)
    /// <b>A275(v0.272.0): 256 → 768.</b> 타일 한 변 = floor(중앙 실폭 ÷ 열수)라 큰 창·고DPI에서
    /// 256은 업스케일이었다(예: 2560px 폭·4열이면 타일 640 → 256을 2.5배 늘려 그린다).
    /// 768은 셸 썸네일 캐시가 실제로 굽는 버킷 상단(1024 아래 최대 상용 버킷)이라 요청이
    /// 버킷에 맞아떨어지고, 3열~4열 배치의 타일 실크기를 대부분 덮는다. 메모리는 픽셀 수 기준
    /// 대략 9배(768² ÷ 256²)로 늘지만 타일은 화면에 보이는 수십 장 규모라 수용한다.
    /// 화면 폭·RasterizationScale로 매번 계산하는 동적 산식은 기각했다 — 요청 폭이 폴더·창마다
    /// 흔들리면 셸 썸네일 캐시가 버킷마다 새로 구워져 첫 표시가 느려지고, 캐시 적중률이 떨어진다.
    /// ※ 앱 .ico 자산(16~256 7종)과는 무관하다 — 이 상수는 파일 미리보기 전용이다.
    /// ※ 창 아이콘 2프레임(16/32)의 DPI 추종은 이 항목 범위 밖(A275 ② 별건 후보).
    /// A385: 셸 요청 버킷은 유지하되 반환 이미지의 디코드·Fant 축소는 워커에서 수행한다.
    /// UI 반영 크기 = 실제 미리보기 영역에서 여백을 뺀 물리 픽셀 크기이며 상한은 768이다.
    /// </summary>
    private const int PreviewDecodeWidth = 768;
    private XamlRoot? _previewXamlRoot;
    private double _previewRasterScale;

    /// <summary>A233: 텍스트 프리뷰가 파일 앞에서 읽는 상한(바이트) — 타일에 이 이상 안 보이므로
    /// 전체 읽기는 낭비다(대형 파일 보호 — File.ReadAllText 금지, FileStream 부분 읽기).</summary>
    private const int TextPreviewMaxBytes = 4096;

    /// <summary>A233: 텍스트 프리뷰 표시 줄 수 상한 — 읽기 상한과 같은 근거(타일 크기).</summary>
    private const int TextPreviewMaxLines = 12;

    /// <summary>A233: 텍스트 읽기 동시 상한 — ExplorerPane.FetchConcurrency(A194)와 같은 값·
    /// 같은 근거(수백 파일 폴더에서 IO 폭주 방지). 풀 워커 수와 게이트 초기값이 함께 쓴다.</summary>
    private const int TextPreviewConcurrency = 3;

    /// <summary>A242: 셸 썸네일 추출 동시 상한 — A233과 같은 A194 구조(풀 워커 수 = 게이트
    /// 초기값). 텍스트 풀과 분리한 이유: 셸 썸네일 추출(영상 프레임 디코드 등)은 건당 수백 ms까지
    /// 느릴 수 있어, 같은 풀에 섞으면 가벼운 텍스트 앞부분 읽기가 그 뒤에 줄을 선다.</summary>
    private const int ThumbFetchConcurrency = 3;

    /// <summary>더블클릭 판정 창 — ExplorerPane.DoubleClickMs와 같은 값(같은 감각).</summary>
    private const int DoubleClickMs = 500;

    /// <summary>DataTemplate 안 미리보기 자리(빈 Grid)의 x:Name — 조회는 이름 기반이다(A345 배치 3).
    /// XAML의 x:Name과 값이 어긋나면 미리보기가 <b>예외 없이</b> 한 장도 안 뜬다.</summary>
    private const string TilePreviewHostName = "TilePreviewHost";

    /// <summary>DataTemplate 안 캡션 TextBlock의 x:Name (A345 배치 3) — 이름변경 진입
    /// (BeginRenameOf)이 이것으로 찾는다. 종전 tile.Children[1] 인덱스 계약의 대체다.</summary>
    private const string TileCaptionName = "TileCaption";

    // A345 배치 3에서 사라진 수치·장치: 분할 조립 조각(TileChunkItems 60)·즉시 미리보기 앞
    // 구간(EagerPreviewCount)·뷰포트 선반입 거리(PreviewPrefetchDip 600)·뷰포트 지연 미리보기
    // (A339 DeferPreview = EffectiveViewportChanged 1회 구독)·실체화 상한(MaterializeLimit 500).
    // 넷의 목적이 전부 "다 만들면 비싸니 앞쪽만 만들자"였는데, 가상화는 애초에 보이는 것만
    // 만들므로 그 목적 자체가 소멸했다(A339의 뷰포트 판정도 이제 XAML 패널이 대신한다).
    // 상한이 사라져 10,000개 폴더도 마지막 항목까지 보인다.

    /// <summary>폴더 더블클릭 — 셸이 좌 리스트를 그 폴더로 항해시킨다(상태 공유의 되돌이 경로).</summary>
    public event Action<string>? FolderActivated;

    /// <summary>파일 더블클릭 열기 — 셸이 재사용 규칙(A24)을 적용해 라우팅한다.</summary>
    public event Action<string>? FileActivated;

    /// <summary>명시적 새 창 열기(A24: Shift+더블클릭·우클릭 메뉴) — 셸이 항상 새 창으로.</summary>
    public event Action<string>? FileActivatedNewWindow;

    /// <summary>
    /// 타일 선택 변경 (A200) — 셸이 우측 정보 패널의 "선택 우선" 표시에 쓴다. 인자 없음:
    /// 셸이 <see cref="SelectedEntry"/>를 질의한다(선택 상태의 원본은 그리드 하나 — A86/A90의
    /// 질의 API 관례). 목록 재구축(ShowEntries)·다중 선택 조작에서도 그리드가 알아서 발화한다.
    /// </summary>
    public event Action? SelectionChanged;

    /// <summary>
    /// 파일 경로 → 담당 모듈 ID (액센트 색 타일용). 셸이 라우터로 주입한다 —
    /// 이 컨트롤이 FileTypeRouter를 직접 알면 DI 없이 못 만드는 컨트롤이 된다.
    /// </summary>
    public Func<string, string?>? ModuleIdForFile { get; set; }

    private int _columns = 12; // 기본 = 전폭; 셸이 실제 보이는 패널 수로 SetColumns(6/9/12)를 준다
    private bool _tileSizeQueued;
    private double _tileMeasureWidth = double.NaN;

    /// <summary>A192: 재진입 가드 — ShowEntries·ShowLoading·Unloaded가 올 때마다 증가
    /// (ExplorerPane._loadSeq 관용구). A345 배치 3부터 이 값의 역할은 <b>폴더 전환</b> 한 가지다:
    /// 진행 중이던 미리보기 요청이 옛 폴더의 것이면 그 완료를 버린다. 같은 폴더 안에서 컨테이너가
    /// 다른 파일로 재활용되는 경우는 seq가 안 바뀌므로 <c>ReferenceEquals</c> 대조가 따로 막는다.</summary>
    private int _showSeq;
    private readonly CancellableBatch _previewBatch = new();

    /// <summary>
    /// 지금 그리고 있는 실제 파일 목록의 뷰모델. A416의 표시 목록은 앞에 탐색 버튼 하나를
    /// 더하지만 이 목록은 파일만 유지한다. 경로 조회·잘라내기 흐림 재적용이 컨테이너가 아니라 이
    /// 목록을 돈다: 가상화 뒤에는 컨테이너가 화면 분량뿐이라 순회 결과가 스크롤 위치에 따라
    /// 달라지지만, 이 목록은 화면 밖 항목까지 전부 들고 있다.
    /// </summary>
    private readonly InitialBatchCollection<ExplorerEntryVm> _vms = [];

    /// <summary>
    /// A233: 텍스트 프리뷰 읽기 전용 풀 — ExplorerPane._fetchPool과 같은 규칙(A194: 항목별
    /// 독립 작업만·지연 생성·Unloaded에서 Dispose 후 다시 로드되면 되살아난다). UI 스레드에서
    /// await하면 완료 시 UI 스레드로 복귀한다(ModuleWorker 계약 — 완료 반영의 seq 재대조가
    /// 디스패치 없이 성립하는 근거).
    /// </summary>
    private ModuleWorkerPool? _textPool;

    /// <summary>
    /// A233: 텍스트 읽기 발사 게이트 — 동시 TextPreviewConcurrency건까지만
    /// (ExplorerPane.LoadDetailInfoAsync의 SemaphoreSlim 게이트와 같은 A194 관용구.
    /// 그쪽은 발사 루프 지역 변수지만 여기는 타일 생성 시점마다 개별 예약이라 인스턴스 필드다 —
    /// 재스캔(A131 빈발)을 건너 상한이 유지되고, 낡은 예약은 게이트 통과 시점의 seq 대조로
    /// 발사 없이 접힌다 = 자연 배압. static 아님 — 뷰 수명과 함께 버려진다).
    /// </summary>
    private readonly SemaphoreSlim _textReadGate = new(TextPreviewConcurrency);

    /// <summary>A242: 셸 썸네일 추출 전용 풀 — _textPool과 같은 규칙(A194: 항목별 독립 작업만·
    /// 지연 생성·Unloaded에서 Dispose 후 다시 로드되면 되살아난다. ModuleWorker 계약: UI 스레드
    /// await 후속부는 UI 스레드 복귀 — 완료 반영의 seq 재대조가 디스패치 없이 성립).</summary>
    private ModuleWorkerPool? _thumbPool;

    /// <summary>A242: 셸 썸네일 발사 게이트 — _textReadGate와 같은 A194 관용구(타일 생성 시점마다
    /// 개별 예약이라 인스턴스 필드·낡은 예약은 게이트 통과 시점 seq 대조로 발사 없이 접힌다 =
    /// 자연 배압. static 아님 — 뷰 수명과 함께 버려진다).</summary>
    private readonly SemaphoreSlim _thumbFetchGate = new(ThumbFetchConcurrency);

    private (string Path, DateTime At)? _lastClick;
    private (string Path, DateTime At)? _lastActivation; // A85: ItemClick 쌍·DoubleTapped 겹침을 1회로 억제
    private (string Path, DateTime At)? _lastPress;      // A131: 원시 눌림 쌍 — 항목 재구축을 건너 살아남는 최후 폴백

    /// <summary>
    /// Ctrl+Shift+N(새 폴더) 직후의 편집 진입 예약 (A94 2차). 이 뷰의 재스캔은 좌 리스트 경유
    /// 비동기(FolderActivated → 셸 → ViewChanged → ShowEntries)라 완료 시점을 직접 기다릴 수 없다 —
    /// 다음 <see cref="ShowEntries"/>가 이 경로의 항목을 찾아 이름변경 편집으로 진입하고
    /// 지운다(1회성). A345 배치 3에서 소비 시점이 단순해졌다 — 조립이라는 개념이 사라져
    /// "완주한 조립을 기다린다"는 조건이 없어졌고(목록은 대입 즉시 전부 있다), 편집할 행의
    /// 컨테이너만 그때 실체화한다(BeginRenameByPath).
    /// </summary>
    private string? _pendingRenamePath;

    /// <summary>
    /// 지금 그리고 있는 폴더 경로 (A94 — 빈 영역 드랍·붙여넣기의 대상). ShowEntries가 좌 리스트의
    /// ViewChanged에서 받은 폴더로 갱신한다 — 이 컨트롤은 폴더 상태의 원본이 아니다(A93).
    /// </summary>
    public string? CurrentFolder { get; private set; }

    private string? ParentFolderPath()
    {
        try { return CurrentFolder is { Length: > 0 } folder ? Directory.GetParent(folder)?.FullName : null; }
        catch (ArgumentException) { return null; }
    }

    private void UpdateParentFolderButton() =>
        _parentTile.CanNavigate = !_parentNavigationPending && ParentFolderPath() is not null;

    private void OnParentFolderClick(object sender, RoutedEventArgs e)
    {
        if (!_parentTile.CanNavigate || ParentFolderPath() is not { } parent) return;
        KeepGridFocusBeforeRemovingTiles();
        _parentNavigationPending = true;
        UpdateParentFolderButton();
        FolderActivated?.Invoke(parent);
    }

    /// <summary>
    /// 선택된 파일 타일의 경로 — 폴더·무선택이면 null (A86: 셸 Enter "선택 파일 있으면 열기").
    /// A94(Extended)부터 다중 선택이 가능하지만 이 속성은 첫 선택(SelectedItem) 기준을 유지한다.
    /// ※ A94 6차(v0.153.0)부터 일괄 열기는 <see cref="OpenSelectedFiles"/> —
    /// 이 속성은 "첫 선택 파일" 질의 API로만 남았다(A86 서술의 원형).
    /// </summary>
    public string? SelectedFilePath =>
        VmOf(ActiveItems.SelectedItem) is { IsFolder: false } vm ? vm.Path : null; // A345 배치 3 — VmOf 단일 해석

    /// <summary>선택된 항목(파일·폴더 불문) — 없으면 null (A90: S4 Enter "선택 열기 우선" 판정).</summary>
    public ExplorerListing.Entry? SelectedEntry =>
        VmOf(ActiveItems.SelectedItem)?.Entry; // A345 배치 3 — 반환은 종전대로 Entry

    // ---------- 항목 해석의 단일 지점 (A345 배치 3) ----------

    /// <summary>
    /// 어떤 "항목 객체"에서든 뷰모델을 꺼낸다 — <b>이 배치의 최대 함정을 막는 단일 깔때기</b>다
    /// (좌 리스트의 같은 이름 함수와 같은 역할·같은 근거). ItemsSource로 바뀌면서
    /// <c>SelectedItem</c>·<c>ClickedItem</c>·<c>SelectedItems</c>가 <b>뷰모델 자체</b>가 되고
    /// 컨테이너(SelectorItem)의 Content도 뷰모델이다 — 종전 <c>Tag</c> 패턴이 한 곳이라도 남으면
    /// Enter·F2·Del·Ctrl+C/X·드래그·정보 패널이 <b>예외 없이</b> 죽는다(컴파일도 통과한다).
    /// </summary>
    private static ExplorerEntryVm? VmOf(object? o) => o switch
    {
        ExplorerEntryVm vm => vm,
        SelectorItem { Content: ExplorerEntryVm vm } => vm,
        _ => null,
    };

    /// <summary>
    /// A336: 선택 표시를 걷는다 — 셸이 <b>다른 표면</b>(좌 리스트)에서 선택이 일어났을 때 부른다.
    /// 선택 축은 하나뿐이고(A200 _selectedBrowse) 우측 정보 패널도 한 파일만 보여 주므로,
    /// 표시도 한 표면에만 남아야 한다(사용자 확정 — "이 때 썸네일 뷰 속 선택 표시는 사라져야 함").
    /// <para>
    /// 이 대입은 GridView의 SelectionChanged를 발화시켜 셸의 <c>SelectionChanged</c> 중계까지
    /// 올라간다 — 그 되먹임은 <b>셸 쪽 표지</b>(MainWindow._syncingBrowseSelection)가 끊는다.
    /// 여기서 끊지 않는 이유: 두 표면을 동기화하는 주체가 셸이라 표지도 셸이 들고 있어야 축이
    /// 한 곳에서만 판정된다(표면끼리 직접 지우는 양방향 결선을 피한 A336의 설계 근거).
    /// </para>
    /// 이 표면에는 A323의 "열린 콘텐츠 표시"가 없다 — 중앙 썸네일 뷰는 콘텐츠가 없을 때(S1)만
    /// 뜨고, S4 그리드는 탐색 전용이다. 그래서 좌 리스트와 달리 되돌릴 표시가 없고 비우면 끝이다.
    /// </summary>
    internal void ClearSelection()
    {
        CancelBackgroundFocus();
        ++_surfaceFocusRevision;
        if (ActiveItems.SelectedItems.Count == 0) return; // 이미 없음 — 잉여 발화도 만들지 않는다
        ActiveItems.SelectedItems.Clear();
    }

    /// <summary>A233: 지연 생성 — Unloaded로 정리된 뒤 다시 로드돼도 되살아난다
    /// (ExplorerPane.FetchPool과 같은 규칙. 워커 수 = 동시 읽기 상한).
    /// A333: 우선순위 BelowNormal — 타일 내용은 이미 그려진 타일에 뒤늦게 얹히는 배경성 작업이다
    /// (근거·불변식은 ExplorerPane.FetchPool 주석 한 곳에 모아 뒀다).</summary>
    private ModuleWorkerPool TextPool =>
        _textPool ??= new ModuleWorkerPool(
            "KOTU tile text", TextPreviewConcurrency, ThreadPriority.BelowNormal);

    /// <summary>A242: 지연 생성 — TextPool과 같은 규칙(워커 수 = 동시 추출 상한, A333 우선순위 포함).</summary>
    private ModuleWorkerPool ThumbPool =>
        _thumbPool ??= new ModuleWorkerPool(
            "KOTU tile thumb", ThumbFetchConcurrency, ThreadPriority.BelowNormal);

    public ThumbnailExplorer()
    {
        _tileItems = new(_parentTile, _vms);
        InitializeComponent();
        InitializeExplorerTools();
        InitializeListSurface();
        InitializeColumnTools();
        // A34: 타일 그리드에 포커스가 있어도 모듈 버튼 핫키는 통과 — 타이핑 탐색(첫 글자 점프) 우선
        // (ExplorerPane의 IconGrid·ListPane과 같은 규칙). A90의 S4 키맵("A34 문자 핫키 = 무동작")도
        // 이 태그 하나로 충족된다 — S4 그리드에 포커스가 있는 동안 HotkeySupport가 전부 통과시킨다.
        ActiveItems.Tag = HotkeySupport.PassThroughTag;
        ActiveItems.PreviewKeyDown += OnParentTilePreviewKeyDown;
        // A90: Enter = 선택 항목 열기 (keymap S1 "선택 파일 있으면 열기"·S4 "선택 열기 우선"의
        // 그리드 쪽 구현). GridView의 기본 Enter 처리(ItemClick — 이 클래스에선 더블클릭 판정에만
        // 쓰여 단발 Enter로는 안 열린다)가 이벤트를 Handled로 만들 수 있어 handledEventsToo로 받는다
        // (MainWindow의 루트 KeyDown 구독과 같은 관용구).
        ActiveItems.AddHandler(UIElement.KeyDownEvent,
            new KeyEventHandler(OnGridKeyDown), handledEventsToo: true);
        // A131: 원시 눌림 쌍 폴백 — 아래 두 더블클릭 판정(ItemClick 쌍·DoubleTapped)은 둘 다 항목
        // 컨테이너 수명에 묶여 있어, 두 클릭 사이·클릭 도중에 목록 재구축(A94 5차 폴더 감시 재스캔
        // 등 — ShowEntries가 타일을 전부 새로 만든다)이 끼면 눌림·뗌이 다른 요소가 되어 클릭이
        // 성립하지 않고(ItemClick 침묵) 새 컨테이너에는 제스처 상태가 없어 DoubleTapped도 뜨지
        // 않는다 — 열기 요청이 셸에 도달하지 못한 채 완전 침묵(압축 모듈 zip 무반응으로 관측).
        // 눌림은 요소 교체와 무관하게 매번 도착하므로 경로 키 판정이 재구축을 건너 살아남는다.
        // handledEventsToo = 리스트가 눌림을 소비해도 판정은 돌아야 한다(셸 A58 홀드 취소 구독과
        // 같은 관용구). Handled는 건드리지 않는다 — 순수 관찰(선택·드래그·제스처 무간섭).
        // A212: 구독 지점을 ActiveItems → LayoutRoot로 올렸다. 타일 밖 빈 영역 눌림은 그리드에
        // 배경이 없으면 ActiveItems 서브트리에 히트되지 않고 배경 있는 LayoutRoot가 원본이 된다
        // (아래 ContextFlyout를 LayoutRoot에 거는 "히트 보장"과 같은 근거) — 종전 ActiveItems 구독은
        // 그 눌림을 아예 못 봤다. 타일 위 눌림은 버블링 + handledEventsToo로 종전과 동일하게
        // 도착하므로 A131 쌍 판정은 무변경이고, 빈 영역 눌림의 포커스 정착(A212 —
        // OnSurfacePointerPressed의 빈 영역 분기)이 이 구독으로 성립한다.
        LayoutRoot.AddHandler(UIElement.PointerPressedEvent,
            new PointerEventHandler(OnSurfacePointerPressed), handledEventsToo: true);
        // A94 4차: 잘라내기 표시(프로세스 전역 1벌)가 바뀌면 이미 그려 둔 타일의 흐림만 다시 맞춘다.
        // 구독을 Loaded/Unloaded로 묶는 이유 = 정적 이벤트가 닫힌 창의 컨트롤을 붙들지 않게
        // (ExplorerPane과 같은 수명 규칙). 중복 구독은 -= 선행으로 막는다.
        Loaded += (_, _) =>
        {
            StartRetrySurface();
            _previewXamlRoot = XamlRoot;
            if (_previewXamlRoot is not null)
            {
                _previewRasterScale = _previewXamlRoot.RasterizationScale;
                _previewXamlRoot.Changed -= OnPreviewRasterScaleChanged;
                _previewXamlRoot.Changed += OnPreviewRasterScaleChanged;
            }
            if (_previewBatch.Token.IsCancellationRequested)
            {
                _previewBatch.Restart();
                if (CurrentFolder is { } folder) ShowEntries(folder, _vms.Select(vm => vm.Entry).ToArray());
            }
            ExplorerFileOps.CutMarksChanged -= ApplyCutMarks;
            ExplorerFileOps.CutMarksChanged += ApplyCutMarks;
        };
        Unloaded += (_, _) =>
        {
            StopRetrySurface();
            if (_previewXamlRoot is not null) _previewXamlRoot.Changed -= OnPreviewRasterScaleChanged;
            _previewXamlRoot = null;
            ExplorerFileOps.CutMarksChanged -= ApplyCutMarks;
            // A233: 보류 텍스트 읽기 전부 무산 — seq를 올리면 게이트 대기 중이던 예약이 깨어나도
            // 발사 없이 접힌다(대조 실패). 풀을 먼저 닫으면 진행 중 읽기는 워커가 마저 끝내고
            // 스레드 종료(ModuleWorker 계약), 그 결과도 seq 대조가 버린다. 풀을 null로 두면
            // 재로드 시 TextPool이 지연 재생성한다(ExplorerPane Unloaded와 같은 정리 규칙).
            // seq 선증가가 중요: 닫힌 풀의 Run은 취소 Task라 어차피 무해지만, 낡은 예약이
            // 지연 재생성으로 새 풀을 되살리는 길을 이 한 줄이 막는다.
            _showSeq++;
            _previewBatch.Dispose();
            foreach (var vm in _vms) vm.Requests.Dispose();
            _textPool?.Dispose();
            _textPool = null;
            _thumbPool?.Dispose(); // A242 — 텍스트 풀과 같은 정리 규칙(보류 무산은 위 seq 선증가가 겸한다)
            _thumbPool = null;
        };
        // A200: 선택 변경을 셸로 중계 — 우측 정보 패널의 선택 우선 표시(파일 정보 직접 조회)용.
        // 그리드 자체 이벤트를 얇게 감싸기만 한다(선택 판정·해석은 셸 몫 — SelectedEntry 질의).
        TileGrid.SelectionChanged += OnTileSelectionChanged;
        ActiveItems.Loaded += (_, _) => ApplyTileSize();
        // A94 6차: 빈 영역(타일이 아닌 곳) 우클릭 메뉴 — New folder / Paste / Refresh.
        // 타일 메뉴와의 이중 발화는 ContextFlyout 규칙이 원천 차단한다: 컨텍스트 요청은 원본
        // 요소에서 위로 버블링하며 가장 안쪽 ContextFlyout 하나만 뜬다. A417의 도구행은 제외하고
        // 배경이 Transparent인 ActiveItems에 걸어 빈 폴더·스크롤 빈 영역의 히트도 보장한다.
        ActiveItems.ContextFlyout = MakeSurfaceMenu();
    }

    /// <summary>
    /// 잘라내기(Ctrl+X) 표시 반영 (A94 4차): 표시 목록의 흐림 값을 경로 매칭으로 다시 맞춘다 —
    /// 재스캔이 아니라 제자리 갱신이라 선택·스크롤이 보존된다.
    /// <para>
    /// A345 배치 3: 순회 대상이 컨테이너(ActiveItems.Items)에서 <b>뷰모델 목록</b>으로 바뀌었다 —
    /// 가상화 뒤에는 컨테이너가 화면 분량뿐이라 컨테이너를 돌면 화면 밖 항목의 흐림이 스크롤
    /// 위치에 따라 빠진다. 화면 반영은 DataTemplate의 x:Bind(ContentOpacity, OneWay)가 맡는다.
    /// </para>
    /// </summary>
    private void ApplyCutMarks()
    {
        foreach (var vm in _vms) ExplorerFileOps.ApplyCutMark(vm);
    }

    // A176: 구 UseTranslucentBackground(S4 중앙 반투명 — A33 아크릴/A129 스왑체인 폴백)는
    // 반투명 축과 함께 철거됐다. A316: S4 중앙 반투명이 돌아왔지만 이 API는 되살리지 않는다 —
    // 배경은 이제 호스트 몫이다(LayoutRoot = Transparent 공통 1벌, S1은 ExplorerHost 불투명 /
    // S4는 셸 S4CenterBackdrop 반투명 — XAML LayoutRoot 주석 참고). 인스턴스 상태 분기 0.

    /// <summary>썸네일 그리드로 포커스 이동 (A90: S4 진입 시) — 실패해도 무해(포커스만 안 옮겨진다).</summary>
    public void FocusGrid()
    {
        if (!TrySelectFirstRealEntry(replaceSelection: false)) FocusPresentationItem();
    }

    private void KeepGridFocusBeforeRemovingTiles()
    {
        // WinUI otherwise moves focus from a disabled/removed tile to the sidebar's Up button.
        // Transfer only our own current focus, synchronously before mutation; never reclaim focus
        // after async navigation, or from the footer, sidebar, editor, or a popup.
        if (XamlRoot is not { } root) return;
        var node = FocusManager.GetFocusedElement(root) as DependencyObject;
        for (var depth = 0; node is not null && depth < 64; depth++, node = VisualTreeHelper.GetParent(node))
        {
            if (!ReferenceEquals(node, ActiveItems)) continue;
            ActiveItems.Focus(FocusState.Programmatic);
            return;
        }
    }

    /// <summary>
    /// Enter = 선택 항목 열기 (A90 — 위 생성자 주석 참고. 선택이 없으면 셸 분배로 흘린다) +
    /// 클립보드 키 (A94): Ctrl+C/X/V/A + 2차(v0.125.0): F2 = 이름변경(첫 선택 타일만),
    /// Del = 휴지통 삭제, Ctrl+Shift+N = 새 폴더 — 이 그리드에 포커스가 있을 때만 온다
    /// (KeyDown 버블링이라 문서 에디터 등 텍스트 표면으로 새지 않고, A34 통과 규칙과도 겹치지 않는다).
    /// 4차(v0.151.0): Shift+Del = 영구 삭제(확인 대화상자 뒤), Esc = 잘라내기 표시 해제(비소비).
    /// 6차(v0.153.0): Enter가 **다중 선택이면 선택된 파일 전부**를 연다(폴더 제외 — 아래 주석).
    /// </summary>
    private async void OnGridKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (IsParentTileSource(e.OriginalSource) &&
            !(e.Key == VirtualKey.A && ExplorerFileOps.IsCtrlDown())) return;
        if (e.KeyStatus.WasKeyDown) return;
        // A94 2차: 이름변경 편집 상자(TextBox) 안의 키는 전부 편집 몫 — handledEventsToo 구독이라
        // 편집 상자가 Handled를 걸어도 여기까지 오므로 원본 요소로 걸러낸다
        // (Enter가 '항목 열기'로, Del·Ctrl+A/V가 파일 조작으로 새면 안 된다).
        if (e.OriginalSource is TextBox) return;
        if (e.Key == VirtualKey.Enter)
        {
            if (SelectedEntry is not { } entry) return; // 선택 없음 — 비소비(A151: 탐색기 표면 포커스의 Enter는 셸도 양보라 무동작)
            e.Handled = true; // 다른 버블 수신자 방지 — 셸(A274 터널링 OnShellEnter)은 ShouldPassThrough로 이 표면에 이미 양보했다
            _lastClick = null; // 같은 Enter가 만든 ItemClick 기록이 더블클릭 판정에 섞이지 않게
            if (CheckedPaths().Count > 0 && OpenFiles(WorkingFilePaths())) return;
            // A94 6차: 다중 선택이면 선택된 '파일' 전부를 연다(폴더는 일괄 열기에서 제외).
            // 선택에 파일이 하나도 없으면(폴더만 다중) 아래 현행 첫 항목 동작으로 떨어진다.
            if (ActiveItems.SelectedItems.Count > 1 && OpenFiles(SelectedFilePaths())) return;
            if (entry.IsFolder) FolderActivated?.Invoke(entry.Path);
            else FileActivated?.Invoke(entry.Path);
            return;
        }

        // A94 2차: F2 = 이름변경(첫 선택 타일 1개 — 다중 선택이어도 첫 항목만), Del = 휴지통 삭제.
        // A158: 셸 패널 키가 F1/F2에서 F11/F12로 옮겨가 F2 충돌은 소멸했다 — 이름변경은 F2 그대로
        // 유지하고(사용자 확정), "선택이 있을 때만 Handled"라는 기존 소비 규칙도 그대로 둔다.
        if (e.Key == VirtualKey.F2)
        {
            // A345 배치 3: 선택은 뷰모델이라 컨테이너를 먼저 실체화해야 편집 상자를 끼울 대상이
            // 생긴다(보수안 ⓐ). Handled는 그 컨테이너를 실제로 얻은 뒤에만 건다 — 못 얻었는데
            // 소비해 버리면 F2가 아무 데도 도달하지 않고 조용히 사라진다.
            if (VmOf(ActiveItems.SelectedItem) is not { } target) return;
            if (RealizeTileContainer(target) is not { } container) return;
            e.Handled = true;
            BeginRenameOf(container);
            return;
        }
        if (e.Key == VirtualKey.Delete)
        {
            // Del = 휴지통 / Shift+Del = 영구 삭제(A94 4차). Ctrl+Del은 우리 조합이 아니라 비켜 준다.
            if (ExplorerFileOps.IsCtrlDown()) return;
            var targets = WorkingPaths();
            if (targets.Count == 0) return;
            e.Handled = true;
            if (ExplorerFileOps.IsShiftDown()) await PermanentDeleteWithConfirmAsync(targets);
            else await DeleteWithNoticeAsync(targets);
            return;
        }
        if (e.Key == VirtualKey.Escape)
        {
            // A94 4차 — 잘라내기 표시 해제(탐색기 동등). A202 개정: **실제로 지운 표시가 있을
            // 때만 소비**한다(ExplorerPane.OnSurfaceKeyDown의 Esc와 같은 규칙 — 무조건 흘리면
            // 셸 Esc의 새 콘텐츠 닫기 층과 겹쳐 한 번에 두 층이 움직인다). 지울 게 없으면
            // 종전대로 흘려 셸 체인(전체화면 → S4 복귀 → 콘텐츠 닫기)이 받는다.
            // 클립보드 자체는 건드리지 않는다.
            if (ExplorerFileOps.ClearCutMarks()) e.Handled = true;
            return;
        }

        if (!ExplorerFileOps.IsCtrlDown()) return;
        switch (e.Key)
        {
            case VirtualKey.N: // Ctrl+Shift+N = 새 폴더 (Shift 없는 Ctrl+N 아님 —
                // 앱 전역 Shift+N 새 창(A84)과도 다른 조합. 판정 = Ctrl(위) && Shift && N)
                if (!ExplorerFileOps.IsShiftDown() || CurrentFolder is not { Length: > 0 }) return;
                e.Handled = true;
                await CreateFolderThenRenameAsync();
                break;
            case VirtualKey.A:
                e.Handled = true;
                ActiveItems.SelectAll(); // Extended 모드 전제
                break;
            case VirtualKey.C:
            case VirtualKey.X:
                var paths = WorkingPaths();
                if (paths.Count == 0) return;
                e.Handled = true;
                await CopyWithNoticeAsync(paths, cut: e.Key == VirtualKey.X);
                break;
            case VirtualKey.V:
                if (CurrentFolder is not { Length: > 0 } folder) return;
                e.Handled = true;
                await PasteIntoAsync(folder);
                break;
        }
    }

    /// <summary>
    /// Ctrl+Shift+N·빈 영역 메뉴 New folder (A94 2차 본문을 6차에서 메서드로 분리 — 동작 무변경):
    /// "New folder" 생성(충돌 = "New folder (2)") 후 재스캔을 예약하고, 그 결과가 돌아오면
    /// (ShowEntries) 그 타일로 이름변경 편집에 진입한다. 이 뷰의 재스캔은 좌 리스트 경유 비동기라
    /// 완료를 직접 기다릴 수 없어 <see cref="_pendingRenamePath"/> 예약 방식이다.
    /// </summary>
    private async Task CreateFolderThenRenameAsync()
    {
        if (CurrentFolder is not { Length: > 0 } parent) return;
        var (created, notice, denied) = ExplorerFileOps.CreateFolder(parent);
        if (notice is not null) await ExplorerFileOps.ReportAsync(notice, denied ? 1 : 0, MakeOpUi());
        if (created is null) return;
        _pendingRenamePath = created; // 재스캔 결과(ShowEntries)가 돌아오면 그 타일로 편집 진입
        FolderActivated?.Invoke(parent); // 단일 원본(좌 리스트) 경유 재스캔 — A93 경로
    }

    /// <summary>
    /// 빈 영역 메뉴 New file (A189 — 위 CreateFolderThenRenameAsync의 파일 판본, 흐름 동일):
    /// "New file.txt" 생성(충돌 = "New file (2).txt") 후 재스캔을 예약하고, 그 결과가 돌아오면
    /// 그 타일로 이름변경 편집에 진입한다. 감시(A94 5차) 재스캔·편집 중 보류(EditEnded)는
    /// New folder와 같은 경로를 그대로 타므로 별도 처리가 없다. 현재 목록이 모듈 확장자로
    /// 필터돼 .txt가 안 보이는 모듈에서는 파일만 만들어지고 편집 진입은 조용히 생략된다
    /// (_pendingRenamePath 미매칭 — New folder의 "그새 사라짐" 폴백과 같은 무해 경로).
    /// </summary>
    private async Task CreateFileThenRenameAsync()
    {
        if (CurrentFolder is not { Length: > 0 } parent) return;
        var (created, notice, denied) = ExplorerFileOps.CreateFile(parent);
        if (notice is not null) await ExplorerFileOps.ReportAsync(notice, denied ? 1 : 0, MakeOpUi());
        if (created is null) return;
        _pendingRenamePath = created; // 재스캔 결과(ShowEntries)가 돌아오면 그 타일로 편집 진입
        FolderActivated?.Invoke(parent); // 단일 원본(좌 리스트) 경유 재스캔 — A93 경로
    }

    /// <summary>
    /// 클립보드 적재 공용 (A94 6차 — Ctrl+C/X와 우클릭 메뉴 Cut/Copy가 같은 경로).
    /// 잘라내기 반투명 표시(4차)는 ExplorerFileOps가 적재 성공 시에만 갱신한다.
    /// </summary>
    private async Task CopyWithNoticeAsync(IReadOnlyList<string> paths, bool cut)
    {
        if (paths.Count == 0) return;
        if (await ExplorerFileOps.CopyToClipboardAsync(paths, cut) is { } notice) ShowNotice(notice);
    }

    /// <summary>
    /// 붙여넣기 공용 (A94 6차 — Ctrl+V·빈 영역 메뉴는 현재 폴더, 폴더 타일 메뉴는 그 폴더).
    /// 갱신은 종전대로 단일 원본(좌 리스트) 경유 재스캔 1회 — A93 경로.
    /// </summary>
    private async Task PasteIntoAsync(string targetFolder)
    {
        if (targetFolder.Length == 0) return;
        var ui = MakeOpUi(); // A94 3차 — 충돌 대화상자·진행 문구, 4차 — 접근 거부 안내
        var (didWork, result, notice) = await ExplorerFileOps.PasteFromClipboardAsync(targetFolder, ui);
        if (didWork) RefreshViaShell();
        await ExplorerFileOps.ReportAsync(notice, result.Denied, ui);
    }

    /// <summary>선택 타일 경로 전부(폴더 포함) — A345 배치 3부터 SelectedItems가 <b>뷰모델</b>이다(A94).</summary>
    private IReadOnlyList<string> SelectedPaths() =>
        ActiveItems.SelectedItems
            .OfType<ExplorerEntryVm>()
            .Select(vm => vm.Path)
            .ToList();

    /// <summary>선택 타일 중 **파일**만의 경로 (A94 6차 — 일괄 열기 대상. 폴더는 제외한다).</summary>
    private IReadOnlyList<string> SelectedFilePaths() =>
        ActiveItems.SelectedItems
            .OfType<ExplorerEntryVm>() // A345 배치 3 — 선택 항목 자체가 뷰모델
            .Where(vm => !vm.IsFolder)
            .Select(vm => vm.Path)
            .ToList();

    /// <summary>
    /// 잡은 타일의 조작 대상 — A416부터 좌 리스트와 같은 체크 우선 작업 집합이다.
    /// 그 타일이 작업 집합에 포함돼 있으면 집합 전부, 아니면 그 타일 하나.
    /// </summary>
    private IReadOnlyList<string> PathsFor(ExplorerListing.Entry entry)
    {
        var working = WorkingPaths();
        return working.Contains(entry.Path, StringComparer.OrdinalIgnoreCase) ? working : [entry.Path];
    }

    /// <summary>
    /// 선택 파일 일괄 열기 (A94 6차) — 종전 "SelectedFilePath 하나를 OpenFileRouted"를 대체한다.
    /// 그리드 자체 Enter·더블클릭과 같은 규칙(아래 OpenFiles).
    /// ※ A151: 셸 Enter가 모드 순환이 되면서 셸 호출부는 사라졌다 — 그리드 자체 Enter 처리와
    /// 대칭인 공개 실행 API로 남긴다(외부 소비자 0인 상태 유지 무해).
    /// </summary>
    public bool OpenSelectedFiles() => OpenFiles(WorkingFilePaths());

    /// <summary>
    /// 일괄 열기 실행 (A94 6차): 상한(10) 적용 뒤 **첫 파일 = 기존 단일 열기 경로**
    /// (newWindowFirst면 Shift+더블클릭과 같은 새 인스턴스, 아니면 셸이 재사용 규칙 A24 적용),
    /// **나머지 = 전부 새 인스턴스**. 창 생성은 기존 이벤트(FileActivated·FileActivatedNewWindow)로만
    /// 나가므로 이 컨트롤은 창 규칙을 알지 않는다. 루프를 동기로 도는 근거 = 창 생성·파일 열기가
    /// 단일 UI 스레드에서 동기 완결이라는 A124 복원 루프의 전례(WindowManager.TryRestoreSession).
    /// 반환 = 하나라도 열었는지.
    /// </summary>
    private bool OpenFiles(IReadOnlyList<string> files, bool newWindowFirst = false)
    {
        if (files.Count == 0) return false;
        var batch = ExplorerFileOps.TakeBatchOpen(files, ShowNotice);
        if (newWindowFirst) FileActivatedNewWindow?.Invoke(batch[0]);
        else FileActivated?.Invoke(batch[0]);
        for (var i = 1; i < batch.Count; i++) FileActivatedNewWindow?.Invoke(batch[i]);
        return true;
    }

    /// <summary>고정 열 수 지정(A417: 둘 다 6 / 하나 9 / 없음 12). 창 크기는 열 수를 바꾸지 않는다.</summary>
    public void SetColumns(int columns)
    {
        // 같은 열 수도 새 패널이나 복원된 호스트의 첫 측정에 다시 적용한다.
        if (_columns != columns) PreserveLogicalAnchor();
        _columns = columns;
        // 도크 폭과 열 수를 같은 측정에서 반영한다. 이전 ActualWidth로 먼저 줄이지 않는다.
        InvalidateMeasure();
    }

    /// <summary>
    /// 표시 목록 교체 — 좌 리스트(ExplorerPane)가 정렬·필터를 적용해 넘긴 결과를 그대로 그린다.
    /// folder = 그 목록의 폴더 경로(A94 — 드랍·붙여넣기 대상으로 기억한다).
    /// <para>
    /// A345 배치 3: 조립이 사라졌다 — 뷰모델 목록을 만들어 <c>ItemsSource</c>에 대입하는 것이
    /// 전부이고, 컨테이너는 XAML이 보이는 만큼만 만든다. 그와 함께 사라진 것: 분할 조립 루프
    /// (A192)·실체화 상한과 안내 타일·완료 마무리 단계(FinishShowEntries). 대입은 동기 1회라
    /// 기다릴 것이 없고, 안내 타일은 ItemsSource 상태에서 Items.Add가 즉시 예외라 성립하지 않는다.
    /// </para>
    /// <para>
    /// <c>ItemsSource</c> 대입 후 <c>UpdateLayout</c>으로 선택 복원에 필요한 레이아웃을 만든다.
    /// A439: 셀 크기는 부모 MeasureOverride와 패널 Loading에서 가상화 측정 전에 먼저 적용한다.
    /// 뒤의 <c>ApplyTileSize</c>는 확정된 내부 뷰포트 폭을 보정하며, 개별 컨테이너는 순회하지 않는다.
    /// </para>
    /// 이미지 미리보기는 BitmapImage가 스스로 비동기 디코드하므로 별도 로드 루프가 없다.
    /// ※ 좌 리스트와 뷰모델 <b>객체</b>를 공유하지 않는다 — <b>배치 4에서 확정(v0.338.0)</b>이다
    /// (조사 문서의 "ViewChanged 훅 변경"은 채택하지 않는다). 근거: 표시 상태가 표면별로 독립인
    /// 것이 맞다 — 미리보기 캐시(PreviewText·AudioInfo·PreviewKnownEmpty)는 중앙에만 있다.
    /// A416의 체크 작업 집합은 좌 리스트가 소유하고, 중앙 VM은 변경 통지/재표시 때 그 값을
    /// 다시 읽는다. VM 객체와 ShowEntries 시그니처는 공유하지 않는다.
    /// </summary>
    public void ShowEntries(string folder, IReadOnlyList<ExplorerListing.Entry> entries)
    {
        CancelLargestItems();
        CancelDetailsRequests();
        CancelFolderSizeRequests();
        _detailsEntries.Clear();
        CancelBackgroundFocus();
        ++_surfaceFocusRevision;
        _menuGeneration++;
        CancelColumnDrag();
        _columnLayout = ColumnSession?.ReadColumns() ?? _columnLayout;
        SyncSortTools();
        var sameFolder = string.Equals(CurrentFolder, folder, StringComparison.OrdinalIgnoreCase);
        var selection = SharedSelection(folder, entries.Select(entry => entry.Path));
        if (sameFolder && CaptureDisplaySelection(true).RestoreFocus) selection = selection with { RestoreFocus = true };
        ApplyViewMode(Presentation.Mode, restore: false);
        if (!sameFolder)
        {
            _showSeq++;
            _previewBatch.Restart();
            foreach (var vm in _vms) vm.Requests.Dispose();
        }
        DiagTrace.Write("tiles", $"ShowEntries {folder} count={entries.Count}");
        CurrentFolder = folder;
        _parentNavigationPending = false;
        UpdateParentFolderButton();
        var full = !ReferenceEquals(ActiveItems.ItemsSource, _tileItems);
        _restoringSelection = true;
        try
        {
            UpdateListLayout();
            var reuse = ExplorerEntryVm.Reconcile(_vms, entries, InitializeListEntry);
            // 목록 교체 때만 갱신한다. 스크롤/레이아웃의 현재 VM 검사는 상수 시간이다.
            _detailsEntries.UnionWith(_vms);
            RefreshChecks();
            DiagTrace.Write("reuse", $"tiles full={(full ? 1 : 0)} patch={(full ? 0 : 1)} reused={reuse.Reused} created={reuse.Created} removed={reuse.Removed}");
            EmptyText.Text = "No matching files here"; // A243 — ShowLoading의 "Loading..."을 원문구로 복원
            EmptyText.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (!ReferenceEquals(TileGrid.ItemsSource, _tileItems)) TileGrid.ItemsSource = _tileItems;
            if (!ReferenceEquals(DetailList.ItemsSource, _tileItems)) DetailList.ItemsSource = _tileItems;
            // 계측 cfill0: 목록 대입 완료(배치 3 이후의 뜻 — 종전 "첫 조각 60타일 생성 완료"가 아니다).
            // 실제 컨테이너 생성은 레이아웃이 보이는 만큼만 하므로 여기부터는 개수에 비례하지 않는다.
            NavDiagnostics.Mark("cfill0");

            ActiveItems.UpdateLayout(); // 측정 전 셀 크기 적용과 선택 복원에 필요한 레이아웃 완성
            ApplyTileSize();
            RestoreDisplaySelection(selection);
        }
        finally { _restoringSelection = false; }
        SavePresentation(selection);
        SelectionChanged?.Invoke();
        // 계측 clay: UpdateLayout(동기 레이아웃 패스)의 비용 — UI 스레드를 통째로 잡는 유일한
        // 명시 호출이라 따로 잰다(배치 3 이후 이 패스가 만드는 것은 화면 분량의 타일뿐이다).
        NavDiagnostics.Mark("clay");
        // 계측 cfillN / cpaint: 배치 3 이후 clay 직후가 곧 "목록 반영 끝"이다 — 조립이 동기 1회로
        // 접혀 clay와 cfillN 사이가 사실상 0이 됐다(종전에는 마지막 조각까지의 프레임 구간이었다).
        NavDiagnostics.Mark("cfillN");
        NavDiagnostics.ArmPaint("cpaint");

        // A94 2차: 새 폴더·새 파일(Ctrl+Shift+N / 메뉴) 직후의 재스캔이면 그 항목으로 곧바로
        // 이름변경 편집 진입. 조립 개념이 사라져 "완주한 조립을 기다린다"는 조건도 함께 사라졌다 —
        // 목록은 이미 전부 여기 있고, 편집할 행의 컨테이너는 BeginRenameByPath가 실체화한다.
        if (_pendingRenamePath is { } pending)
        {
            _pendingRenamePath = null; // 1회성 — 다음 갱신(다른 폴더 이동 등)에 재발화하지 않게
            BeginRenameByPath(pending);
        }
    }

    /// <summary>
    /// A243: 폴더 실변경 항해의 시작 통지 — 스캔 완료(ShowEntries)를 기다리지 않고 즉시 옛 폴더
    /// 타일을 지우고 로딩 문구를 띄운다(대형·OneDrive 폴더에서 수 초 무반응으로 보이던 체감 해소).
    /// 실변경 판정은 좌 리스트(ExplorerPane.NavigateToAsync)가 단일 지점으로 하고, 같은 폴더 감시
    /// 재스캔(400ms 디바운스)·정렬·필터 재작성은 이 경로로 오지 않아 종전대로 무Clear(깜빡임 방지).
    /// _showSeq 증가 = 보류 중 텍스트 프리뷰(A233)·셸 썸네일(A242) 예약 전부 무산(Unloaded와 같은
    /// 장치 — A345 배치 3부터 낡은 완료는 seq 대조에 걸려 화면을 만지지 못한다: 컨테이너가
    /// 재활용되므로 "고아 host라 무해"는 더 이상 근거가 아니다). 스캔 결과는 반드시 ShowEntries로 돌아와
    /// 문구·목록을 덮는다(실패 경로도 빈 목록 ViewChanged를 쏜다 — 로딩 문구가 잔존하지 않는 근거).
    /// _pendingRenamePath는 건드리지 않는다 — 다음 ShowEntries가 소비한다(A345 배치 3).
    /// </summary>
    public void ShowLoading(string folder)
    {
        CancelLargestItems();
        CancelDetailsRequests();
        CancelFolderSizeRequests();
        _detailsEntries.Clear();
        CancelBackgroundFocus();
        SyncSortTools();
        KeepGridFocusBeforeRemovingTiles();
        PreserveLogicalAnchor();
        _showSeq++;
        _previewBatch.Restart();
        DiagTrace.Write("tiles", "ShowLoading " + folder); // A352 배치 1
        CurrentFolder = folder;
        _parentNavigationPending = true;
        UpdateParentFolderButton(); // 좌 리스트(_folder)와 같은 시점 갱신 — 로딩 중 드랍·붙여넣기 대상 일치
        TileGrid.ItemsSource = null;
        DetailList.ItemsSource = null; // A345 배치 3 — 목록 해제가 곧 타일 비우기다
        foreach (var vm in _vms) vm.Requests.Dispose();
        _vms.Clear();
        TileGrid.ItemsSource = _tileItems;
        DetailList.ItemsSource = _tileItems; // navigation keeps its ordinary first tile slot during loading
        EmptyText.Text = "Loading...";
        EmptyText.Visibility = Visibility.Visible;
        // 계측 cload: 중앙 썸네일 쪽 로딩 화면 전환 완료(좌 리스트의 load 바로 뒤 — 두 표면의
        // 비용을 갈라 본다). diag.navTiming이 꺼져 있으면 즉시 반환한다.
        NavDiagnostics.Mark("cload");
    }

    // ---------- 컨테이너 준비 · 미리보기 위상 (A345 배치 3) ----------

    /// <summary>
    /// 타일 컨테이너 준비 — 가상화의 계약이 여기 다 모여 있다(좌 리스트
    /// OnListContainerContentChanging의 중앙 판본이고 규칙도 같다):
    /// <list type="bullet">
    /// <item>재활용 큐로 들어가는 컨테이너는 <b>편집 상자를 강제 커밋</b>하고, 미리보기 자리를
    /// 비우고, 드랍을 끈다. 미리보기를 비우는 것이 곧 비트맵 해제다(PdfPane의
    /// <c>image.Source = null</c>과 같은 역할) — 안 비우면 재활용된 타일에 <b>다른 파일의 그림</b>이
    /// 그대로 남는다.</item>
    /// <item>훅(컨텍스트 메뉴·드래그·더블탭)은 컨테이너당 <b>1회만</b> 붙이고, 핸들러 안에서는
    /// 항목을 캡처하지 않고 <see cref="VmOf"/>로 그때그때 다시 푼다.</item>
    /// <item>AllowDrop은 <b>매번</b> 다시 정한다 — 폴더였던 컨테이너가 파일 타일로 재활용되면
    /// 잔존한 AllowDrop이 파일을 드랍 대상으로 만든다.</item>
    /// </list>
    /// 표시값(캡션·툴팁·잘라내기 흐림·클라우드 배지)은 x:Bind가 새 항목 값으로 다시 평가하므로
    /// 여기서 손대지 않는다. 손대는 것은 미리보기 하나뿐이고 그것이 위상 0/1의 일이다:
    /// 위상 0 = <b>동기로 확실히 그릴 수 있는 것</b>(폴더 글리프·확장자 타일·뷰모델에 남아 있는
    /// 캐시), 위상 1 = 선택 표시 동기화와 필요한 파일 읽기(RegisterUpdateCallback — PdfPane 선례).
    /// </summary>
    private void OnTileContainerContentChanging(
        ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.ItemContainer is not SelectorItem item) return;
        if (args.InRecycleQueue)
        {
            // A352 배치 1: 재활용 큐 진입 — 뜨거운 경로라 게이트를 먼저 읽는다.
            if (DiagTrace.Enabled)
                DiagTrace.Write("tiles", "recycle " + ((args.Item as ExplorerEntryVm)?.Path ?? "(none)"));
            if (item.ContentTemplateRoot is Grid recycled)
            {
                ExplorerRenameBox.ForceFinish(ContentHostOf(recycled)); // 편집 중 스크롤 = 데이터 사고의 방지선
                recycled.Tag = null;
                PreviewHostOf(recycled)?.Children.Clear(); // 비트맵·텍스트 블록 해제
                if (recycled.FindName("TileSelectionOutline") is Border outline)
                    outline.Visibility = Visibility.Collapsed;
            }
            item.AllowDrop = false; // 잔존 방지 — 다음 항목이 파일이어도 드랍을 받지 않게
            return;
        }
        if (args.Item is ExplorerParentTile)
        {
            item.AllowDrop = false;
            item.CanDrag = false;
            item.IsDoubleTapEnabled = true;
            EnsureParentContextMenu(item);
            return;
        }
        if (args.Item is not ExplorerEntryVm vm) return;
        EnsureTileHooks(item);        // 컨테이너당 1회
        item.CanDrag = true;
        item.IsDoubleTapEnabled = true;
        item.AllowDrop = vm.IsFolder; // 매 재사용마다 재설정(폴더만 드랍 대상 — A94)
        if (args.Phase != 0) return;
        ReconcileTileSelection(immediate: false);
        var owner = sender;
        var generation = _showSeq;
        var folder = CurrentFolder;
        var needsPreview = false;
        // 네이티브 콜백 슬롯은 하나다. 모든 VM의 준비 신호와 기존 미리보기 의도를 합친다.
        args.RegisterUpdateCallback((phaseOwner, phaseArgs) =>
        {
            if (phaseArgs.InRecycleQueue || !ReferenceEquals(phaseOwner, owner) ||
                generation != _showSeq || folder != CurrentFolder ||
                !ReferenceEquals(phaseArgs.ItemContainer, item) || !ReferenceEquals(phaseArgs.Item, vm) ||
                item.ContentTemplateRoot is not Grid currentRoot ||
                !IsCurrentTileRoot(owner, item, vm, currentRoot)) return;
            // 복원 회차가 바뀌어도 현재 선택만 읽으므로 살아 있는 준비 신호는 버리지 않는다.
            UpdateTileSelectionOutline(item);
            if (needsPreview) OnTilePreviewPhase(phaseOwner, phaseArgs);
        });
        // 템플릿 루트 조회는 훅 부착 뒤에 둔다 — 어떤 이유로든 루트를 못 얻어도(템플릿 미적용 등)
        // 메뉴·드래그·더블클릭은 붙어 있어야 한다(미리보기만 비는 것이 최악의 실패다).
        if (item.ContentTemplateRoot is not Grid root || PreviewHostOf(root) is not { } host) return;
        UpdateTileSelectionOutline(item);
        // A352 배치 1: 위상 0 = 타일 실체화. 대형 폴더에서 가장 뜨거운 지점이라 게이트 선검사.
        if (DiagTrace.Enabled) DiagTrace.Write("tiles", "phase0 " + vm.Path);
        ConsiderRetry(vm);
        if (ReferenceEquals(root.Tag, vm) && host.Children.Count > 0)
        {
            // 같은 VM의 재측정은 표시 그림과 진행 중 요청을 그대로 둔다.
            if (!vm.IsFolder && vm.PreviewText is null && !vm.PreviewKnownEmpty &&
                !vm.PreviewInFlight && host.Tag is null) needsPreview = true;
            return;
        }
        root.Tag = vm;
        host.Children.Clear(); // 재활용 잔존 방어(재활용 큐를 거치지 않고 바로 오는 경로 대비)
        host.Tag = null;
        host.SizeChanged -= OnPreviewHostSizeChanged;
        host.SizeChanged += OnPreviewHostSizeChanged;
        if (vm.IsFolder)
        {
            host.Children.Add(MakeFolderGlyph());
            return;
        }
        // 어느 갈래든 확장자 타일이 먼저 깔린다 — 미리보기는 그 위를 덮거나(성공) 그대로 둔다(실패).
        host.Children.Add(MakeExtensionTile(vm.Entry, vm.AudioInfo));
        if (vm.PreviewText is { } cached) // A233 결과 재사용 — 파일을 다시 읽지 않는다
        {
            host.Children.Clear();
            host.Children.Add(MakeTextPreviewBlock(cached));
            return;
        }
        if (vm.PreviewKnownEmpty) // 일반 재실체화 요청 억제. 정상 miss의 유한 Retry는 별도다.
        {
            return;
        }
        needsPreview = true; // 위상 1 — 파일을 읽는 갈래로
    }

    /// <summary>
    /// 템플릿 루트 Grid에서 미리보기 자리(빈 Grid)를 <b>이름으로</b> 찾는다 (A345 배치 3) —
    /// 루트가 평평한 Grid 하나라 한 레벨 탐색으로 충분하다(좌 리스트 FindItemBlock과 같은 관용구).
    /// XAML의 x:Name과 <see cref="TilePreviewHostName"/>이 어긋나면 미리보기가 예외 없이 전멸한다.
    /// </summary>
    private static Grid ContentHostOf(Grid tile) =>
        tile.Children.OfType<Grid>().FirstOrDefault(grid=>grid.Name=="ExplorerTileContent") ?? tile;

    private static Grid? PreviewHostOf(Grid tile) =>
        ContentHostOf(tile).Children.OfType<Grid>().FirstOrDefault(g => g.Name == TilePreviewHostName);

    /// <summary>
    /// 이 뷰모델이 <b>지금</b> 얹혀 있는 미리보기 자리 — 없으면 null (A345 배치 4, 낙수 42).
    /// 비동기 미리보기 완료가 화면을 만질 때 쓰는 유일한 조회다.
    /// <para>
    /// 수리한 사고: 종전에는 발사 시점의 컨테이너(item)를 붙잡아 두고
    /// <c>ReferenceEquals(item.Content, vm)</c>로 대조했다. 같은 항목이 스크롤 왕복으로
    /// <b>다른</b> 컨테이너에 재실체화되면 그 대조가 거짓이라 결과를 통째로 버리는데, 그때는
    /// 이미 <see cref="ExplorerEntryVm.PreviewInFlight"/>가 내려간 뒤라 재발사도 없다 —
    /// 캐시(PreviewText·AudioInfo)에는 남고 화면만 확장자 타일에 영영 멈춘다.
    /// </para>
    /// 그래서 컨테이너를 붙잡지 않고 <b>적용 시점에 다시 찾는다</b>: 그 항목이 화면 밖이면
    /// null(그때는 다음 실체화가 캐시로 즉시 그린다), 화면 안이면 지금 그 항목을 담고 있는
    /// 컨테이너의 미리보기 자리다. <c>Content</c> 재대조는 남겨 둔다 — 재활용 도중의 과도기
    /// 상태에서 <c>ContainerFromItem</c>이 아직 옛 컨테이너를 돌려줄 수 있다.
    /// </summary>
    private Grid? LivePreviewHostOf(ExplorerEntryVm vm)
    {
        var host = TileGrid.ContainerFromItem(vm) is SelectorItem { ContentTemplateRoot: Grid root } container
            && ReferenceEquals(container.Content, vm)
                ? PreviewHostOf(root)
                : null;
        // A352 배치 1: null = "그 항목이 지금 화면에 없다" — 비동기 완료가 화면을 못 만진 경우다.
        // 정상 동작이지만 크래시 직전 줄을 읽을 때 "완료가 버려졌다"와 "완료가 그렸다"를 갈라 준다.
        if (host is null && DiagTrace.Enabled) DiagTrace.Write("tiles", "no live host " + vm.Path);
        return host;
    }

    /// <summary>미리보기 이미지 요소 1개 (A345 배치 4) — 배치(Uniform · 여백 4)를 한자리에 모아
    /// 둔다. 갈래가 셋(이미지 원본 직접 디코드·placeholder 캐시 썸네일·셸 썸네일)이던 시절의
    /// 공통 조각이었고, A352 배치 2·4에서 앞의 둘이 사라져 지금은 셸 썸네일 갈래 전용이다.</summary>
    private static Image MakePreviewImage(ImageSource source) => new()
    {
        Source = source,
        Stretch = Stretch.Uniform,
        Margin = new Thickness(4),
    };

    private ThumbnailRaster.Target PreviewTarget(Grid host) =>
        ThumbnailRaster.Viewport(host.ActualWidth, host.ActualHeight, XamlRoot?.RasterizationScale ?? 1);

    private void QueuePreviewResize(Grid host)
    {
        // SizeChanged is a layout callback: defer all image creation and worker submission one tick.
        var seq = _showSeq;
        DispatcherQueue.TryEnqueue(() =>
        {
            if (_viewMode != ExplorerPresentationState.ViewMode.Preview || seq != _showSeq || _previewBatch.Token.IsCancellationRequested) return;
            DependencyObject? node = host;
            while (node is not null && node is not SelectorItem) node = VisualTreeHelper.GetParent(node);
            if (node is not SelectorItem item || VmOf(item) is not { } vm || vm.IsFolder ||
                vm.PreviewKnownEmpty || _retryReady.ContainsKey(vm) || IsTextPreviewFile(vm.Entry) || !ReferenceEquals(LivePreviewHostOf(vm), host)) return;
            var target = PreviewTarget(host);
            if (target.Width <= 0 || target.Height <= 0 || Equals(host.Tag, target)) return;
            _ = FillShellThumbnailAsync(vm, seq);
        });
    }

    private void OnPreviewHostSizeChanged(object sender, SizeChangedEventArgs args)
    {
        var host = (Grid)sender;
        // 미리보기 host는 폴백·이미지·정보·배지 몇 개만 가진다. 새 비동기 배지도 현재 폭을 따른다.
        if (host.Children.OfType<Viewbox>().FirstOrDefault(child => child.Name == "TilePendingBadgeScale") is { } badge)
            SetTileOverlaySize(badge, args.NewSize.Width);
        QueuePreviewResize(host);
    }

    private void OnPreviewRasterScaleChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        if (_previewRasterScale == sender.RasterizationScale) return;
        _previewRasterScale = sender.RasterizationScale;
        if (TileGrid.ItemsPanelRoot is not Panel panel) return;
        foreach (var item in panel.Children.OfType<SelectorItem>())
            if (item.ContentTemplateRoot is Grid root && PreviewHostOf(root) is { } host) QueuePreviewResize(host);
    }

    /// <summary>
    /// 미리보기를 못 얻은 타일을 <b>위상 0의 실패 갈래 그대로</b> 다시 그린다 (A345 배치 4).
    /// 종전에는 "대기 배지만 걷어 확장자 타일을 남기는" 부분 수정이었는데, 낙수 42 수리 뒤에는
    /// 적용 대상이 발사 때 그 host가 아닐 수 있다(재실체화된 새 자리) — 그 자리에는 걷어낼 배지도
    /// 없고, 남겨 둘 확장자 타일이 이미 있을 수도 없을 수도 있다. 그래서 부분 수정을 그만두고
    /// <see cref="OnTileContainerContentChanging"/>의 실패 갈래와 같은 모양으로 통째로 구성한다.
    /// </summary>
    private void RedrawFallbackTile(Grid host, ExplorerListing.Entry entry, string? info)
    {
        host.Children.Clear();
        host.Children.Add(MakeExtensionTile(entry, info));
    }

    /// <summary>
    /// 위상 1 (A345 배치 3): 파일을 읽어야 하는 미리보기 갈래를 발사한다 — 종전 MakeTile이 조립
    /// 시점에 고르던 갈래를 <b>보이는 타일에서만</b> 고르는 것으로 옮겼다(A339 DeferPreview의
    /// 뷰포트 판정이 하던 일을 이제 XAML 가상화 패널이 대신한다). 갈래 순서:
    /// 폴더(위상 0에서 끝) → 텍스트(A233) → 그 외 전 파일 = 셸 썸네일(A242, 단일 판정 지점).
    /// <b>A352 배치 2</b>: 로컬 이미지 원본 전용 갈래(StartImagePreview)를 없애고 셸 썸네일로
    /// 합쳤다. <b>A352 배치 4</b>: 클라우드 전용 이미지 전용 갈래(FillCachedThumbnailAsync)도
    /// 없앴다 — 이미지든 placeholder든 다른 파일과 같은 길을 간다.
    /// 진입 즉시 재활용 대조(<c>ReferenceEquals</c>)를 하는 이유: 위상 콜백은 <b>다음 프레임</b>에
    /// 오므로 그 사이 컨테이너가 다른 항목으로 재활용됐을 수 있다.
    /// <para>
    /// <b>A352 배치 4 — 이 콜백 안에서는 아무것도 발사하지 않는다.</b> 위상 콜백은 XAML의 작업
    /// 큐 안에서 돌고, 발사 함수의 첫 <c>await</c> 앞 동기 구간(게이트 WaitAsync · 트레이스 ·
    /// 배지 추가)이 그 안에서 실행된다. 그 구간이 셸 호출로 이어지면 COM 대기가 메시지를 펌프해
    /// XAML을 재진입시키고 프로세스가 죽는다(클래스 상단 "불가침 규칙" 문단 — 크래시 덤프로
    /// 확정). 그래서 갈래 선택부터 배지·발사까지 통째로 <c>DispatcherQueue.TryEnqueue</c>로 한 틱
    /// 미룬다 — 그 틱에서는 이미 레이아웃 밖이라 재진입할 XAML 작업이 없다. 미룬 뒤에는 낡음을
    /// 다시 본다(seq = 폴더 전환 · <c>ReferenceEquals</c> = 같은 폴더 안 컨테이너 재활용).
    /// </para>
    /// </summary>
    private void OnTilePreviewPhase(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.ItemContainer is not SelectorItem item ||
            args.Item is not ExplorerEntryVm vm ||
            !ReferenceEquals(item.Content, vm)) return;
        // 미리보기 자리가 있는 타일인지만 확인한다 — 실제로 그릴 자리는 한 틱 뒤에 다시 찾는다
        // (A345 배치 4의 LivePreviewHostOf 규칙: 자리는 붙잡지 않고 적용 시점에 조회한다).
        if (item.ContentTemplateRoot is not Grid root || PreviewHostOf(root) is null) return;
        var entry = vm.Entry;
        var seq = _showSeq; // 발사 시점의 회차 — 폴더가 바뀌면 이 값으로 완료를 버린다
        DispatcherQueue.TryEnqueue(() =>
        {
            // 한 틱 사이에 폴더가 바뀌었거나 이 컨테이너가 다른 항목으로 재활용됐으면 접는다.
            if (seq != _showSeq || vm.Requests.Token.IsCancellationRequested ||
                !ReferenceEquals(item.Content, vm) || vm.PreviewInFlight ||
                vm.PreviewKnownEmpty || _retryReady.ContainsKey(vm) || vm.PreviewText is not null) return;
            if (IsTextPreviewFile(entry)) // A233 — 내용 프리뷰
            {
                if (DiagTrace.Enabled) DiagTrace.Write("tiles", "fill text " + entry.Path); // A352 배치 1
                _ = FillTextPreviewAsync(vm, seq);
                return;
            }
            // A242 — 그 외 전 파일: 셸 썸네일. 대기 배지는 실제로 요청하는 이 시점에만 붙인다
            // (요청하지도 않은 타일에 "기다리는 중" 표시가 있으면 거짓말이다 — A339의 근거 승계).
            // 붙일 자리는 지금 이 항목이 얹혀 있는 자리다(위상 콜백에서 잡아 둔 host가 아니다).
            // A352 배치 4: placeholder 갈래도 여기로 합쳐졌다 — 종전에는 배지 없이 돌았지만 두
            // 갈래가 다르게 보일 이유가 없어 배지 붙는 쪽으로 통일했다(잠깐 보였다 사라진다).
            // A352 배치 2·4: 로컬 이미지 원본도 클라우드 전용 파일도 여기로 온다. 셸이 이미지에
            // 파일 종류 아이콘(ThumbnailType.Icon)은 현재 결과 유형일 뿐 영구 미제공 증거가 아니다.
            // FetchTilePreview의 A270 ③ 규칙(아이콘형 = Bytes null → 확장자 타일 유지)은
            // 이미지에도 그대로 옳고, placeholder는 entry.IsPlaceholder가 워커의 cachedOnly가
            // 되어 A175(하이드레이션 금지)를 그대로 지킨다.
            if (LivePreviewHostOf(vm) is { } live) live.Children.Add(MakePendingBadge(live.ActualWidth));
            // A352 배치 1: 셸 썸네일 갈래 — 인프로세스 셸 핸들러가 도는 유일한 경로다.
            // 마지막 줄이 여기서 멈추면 그 파일의 핸들러를 의심한다.
            if (DiagTrace.Enabled) DiagTrace.Write("tiles", "fill shell " + entry.Path);
            _ = FillShellThumbnailAsync(vm, seq);
        });
    }

    /// <summary>
    /// 타일 컨테이너에 계약 훅을 1회만 건다 (A345 배치 3 — 좌 리스트 EnsureListItemHooks와 같은
    /// 구조·같은 근거). 부모 타일도 지연 해석 메뉴를 보유하므로 메뉴 유무와 작업 훅 부착 여부는
    /// 약한 키로 따로 기억한다. 파일로 재사용되면 드래그/더블탭 구독을 중복하지 않는다.
    /// 훅은 전부 <b>지연 해석</b>이다(핸들러 안에서 VmOf로 다시 푼다) — 컨테이너는
    /// 재활용돼도 훅은 남으므로, 여기서 vm이나 entry를 캡처하면 옛 파일을 조작하게 된다.
    /// </summary>
    private void EnsureTileHooks(SelectorItem item)
    {
        EnsureTileActivationHook(item);
        if (item.ContextFlyout is null) AttachContextMenu(item);
        if (_tileHooks.TryGetValue(item, out _)) return;
        _tileHooks.Add(item, new object());
        if (item is GridViewItem)
        {
            // 재사용 때마다 현재 루트를 조회하며 선택 상태를 별도로 저장하지 않는다.
            item.RegisterPropertyChangedCallback(SelectorItem.IsSelectedProperty,
                (sender, _) => UpdateTileSelectionOutline((SelectorItem)sender));
            item.Loaded += (sender, _) => UpdateTileSelectionOutline((SelectorItem)sender);
        }
        AttachDragDrop(item);    // A94 — 드래그 아웃 + 폴더 타일 드랍
        item.IsDoubleTapEnabled = true; // A85 — 압축 모듈 내부 리스트(ArchiveView)와 같은 명시
    }

    private bool IsCurrentTileRoot(ListViewBase owner, SelectorItem item, ExplorerEntryVm vm, Grid root) =>
        _viewMode == ExplorerPresentationState.ViewMode.Preview &&
        ReferenceEquals(owner, TileGrid) && ReferenceEquals(owner, ActiveItems) &&
        IsVisibleSurface() && owner.IsLoaded && owner.Visibility == Visibility.Visible &&
        item is GridViewItem && ReferenceEquals(item.Content, vm) &&
        ReferenceEquals(owner.ContainerFromItem(vm), item) && ReferenceEquals(item.ContentTemplateRoot, root);

    private void OnFileTileRootLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Grid root) return;
        KOTU.Core.Appearance.DesignScope.SetRole(root,KOTU.Core.Appearance.DesignElementRole.Card);
        KOTU.App.Appearance.LiveDesign.AttachTree(root);
        ApplyTileOverlaySize(root, root.ActualWidth);
        // 컨테이너가 이미 로드된 채 루트만 바뀌어도 실제 새 루트의 준비 시점에 맞춘다.
        DependencyObject? node = root;
        for (var depth = 0; node is not null && depth < 64; depth++, node = VisualTreeHelper.GetParent(node))
        {
            if (node is not GridViewItem item) continue;
            if (item.Content is ExplorerEntryVm vm && IsCurrentTileRoot(TileGrid, item, vm, root))
            {
                // Re-evaluate the selector's paint host after a recycled template actually loads.
                KOTU.Core.Appearance.DesignScope.RequestManagement(item);
                UpdateTileSelectionOutline(item);
            }
            return;
        }
    }

    private void OnFileTileRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Grid root) ApplyTileOverlaySize(root, e.NewSize.Width);
    }

    private static void ApplyTileOverlaySize(Grid root, double width)
    {
        // 이 템플릿의 고정 두 요소만 갱신한다. VM·ItemsSource·컨테이너 목록은 만지지 않는다.
        if (root.FindName("TileCheckScale") is Viewbox check) SetTileOverlaySize(check, width);
        if (root.FindName("TileCloudBadgeScale") is Viewbox cloud) SetTileOverlaySize(cloud, width);
    }

    private void OnTileOverlayNaturalSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Viewbox의 자식은 축소 전 자연 크기로 배치된다. 스킨·폰트가 바뀐 이 요소만
        // 다시 맞추며, 재활용되어 타일에서 떨어진 요소는 갱신하지 않는다.
        if (sender is not FrameworkElement content) return;
        Viewbox? overlay = null;
        DependencyObject? node = VisualTreeHelper.GetParent(content);
        for (var depth = 0; node is not null && node is not SelectorItem && depth < 32;
             depth++, node = VisualTreeHelper.GetParent(node))
        {
            if (overlay is null && node is Viewbox box) overlay = box;
            if (node is Grid { Name: "ExplorerFileTile" } root && overlay is not null)
            {
                SetTileOverlaySize(overlay, root.ActualWidth);
                return;
            }
        }
    }

    private static void SetTileOverlaySize(Viewbox overlay, double tileWidth)
    {
        if (overlay.Child is not FrameworkElement content) return;
        // 글리프 크기는 native 컨트롤·폰트의 자연 높이가 아니다. 고정 28/22 슬롯으로
        // 자르지 않고 여백까지 무제한 측정한다. Viewbox의 축소된 크기를 재입력하지 않는다.
        content.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var natural = content.DesiredSize;
        var scale = ExplorerTileLayout.MeasureOverlayScale(tileWidth);
        var width = natural.Width * scale;
        var height = natural.Height * scale;
        if (overlay.Width != width) overlay.Width = width;
        if (overlay.Height != height) overlay.Height = height;
    }

    private void ReconcileTileSelection(bool immediate)
    {
        if (_viewMode != ExplorerPresentationState.ViewMode.Preview) return;
        var owner = TileGrid;
        var generation = _showSeq;
        var folder = CurrentFolder;
        var revision = _tileSelectionRevision;
        void SyncRealizedOutlines()
        {
            if (generation != _showSeq || folder != CurrentFolder || revision != _tileSelectionRevision ||
                _viewMode != ExplorerPresentationState.ViewMode.Preview || !ReferenceEquals(owner, ActiveItems) ||
                !IsVisibleSurface() || !owner.IsLoaded || owner.Visibility != Visibility.Visible ||
                owner.ItemsPanelRoot is not Panel panel) return;
            foreach (var item in panel.Children.OfType<GridViewItem>())
            {
                // 재활용 중인 옛 내용은 건너뛰고 현재 컨테이너의 선택과 루트만 읽는다.
                if (item.Content is not { } content || !ReferenceEquals(owner.ContainerFromItem(content), item)) continue;
                UpdateTileSelectionOutline(item);
            }
        }
        // 복원 뒤에는 즉시 맞추고, 실체화 중에는 항목별 순회 없이 최신 요청 하나로 합친다.
        if (immediate) SyncRealizedOutlines();
        var queued = _pendingTileSelectionSync is not null;
        _pendingTileSelectionSync = SyncRealizedOutlines;
        if (queued) return;
        if (!DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            // 실행 전에 비워 재진입한 새 요청을 보존하고, 오래된 예약도 최신 수명만 검사한다.
            var sync = _pendingTileSelectionSync;
            _pendingTileSelectionSync = null;
            sync?.Invoke();
        })) _pendingTileSelectionSync = null;
    }

    private static void UpdateTileSelectionOutline(SelectorItem item)
    {
        if (item.ContentTemplateRoot is Grid root &&
            root.FindName("TileSelectionOutline") is Border outline)
            outline.Visibility = item.Content is ExplorerEntryVm && item.IsSelected
                ? Visibility.Visible : Visibility.Collapsed;
    }

    // ---------- 선택 · 이름변경 (A345 — 보수안 ⓐ, 배치 4에서 확정) ----------
    // 보수안 ⓐ = "뷰모델을 고르고 그 컨테이너를 실체화해 편집 상자를 끼운다"(RealizeTileContainer
    // + 재활용 시 ForceFinish). 대안이던 뷰모델화 ⓑ(IsRenaming·EditingName을 템플릿 안 TextBox에
    // 걸기)는 <b>채택하지 않는다 — 확정(v0.338.0)</b>: 배치 2·3에서 ⓐ가 두 표면 모두에서 성립했고,
    // ⓑ는 ExplorerRenameBox(두 표면 공용 편집 수명)를 통째로 다시 쓰면서 커밋·취소·검증 실패
    // 경로를 전부 옮겨야 해 위험 대비 이득이 없다.

    /// <summary>
    /// 경로로 표시 목록의 뷰모델 찾기 (A345 배치 3) — 가상화 뒤의 정본 조회이고, 종전
    /// FindTileByPath(컨테이너 순회)의 대체다. 컨테이너 검색과 달리 <b>화면 밖 항목도 찾는다</b>
    /// (그것이 종전 실체화 상한·조각 대기 문제의 해소다).
    /// </summary>
    private ExplorerEntryVm? FindVmByPath(string path) =>
        _vms.FirstOrDefault(vm => string.Equals(vm.Path, path, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 뷰모델 하나의 타일 컨테이너를 실체화해 돌려준다 (A345 — 이름변경 보수안 ⓐ, 배치 4 확정).
    /// 인라인 편집은 컨테이너 안의 캡션 TextBlock 자리에 상자를 끼우는 구조라, 가상화 뒤에는
    /// "보이게 스크롤 → 레이아웃 강제 → 컨테이너 조회"의 세 단계를 거쳐야 상자를 끼울 대상이
    /// 생긴다. 그래도 못 얻으면(목록 밖 등) null — 호출부는 무동작으로 끝낸다.
    /// </summary>
    private SelectorItem? RealizeTileContainer(ExplorerEntryVm vm)
    {
        _scrollState.BeginUserNavigation();
        ActiveItems.ScrollIntoView(vm);
        ActiveItems.UpdateLayout();
        CommitUserAnchor();
        return ActiveItems.ContainerFromItem(vm) as SelectorItem;
    }

    /// <summary>
    /// 방금 만든 항목(새 폴더·새 파일)을 골라 이름변경 편집에 들여보낸다 (A345 배치 3 — 종전
    /// FinishShowEntries가 들고 있던 보류 소비 갈래를 옮긴 것이다. 호출부 = ShowEntries 한 곳).
    /// 현재 목록이 확장자 필터로 그 항목을 안 보여 주거나 그새 사라졌으면 조용히 무동작
    /// (종전 "그새 사라짐" 폴백과 같은 무해 경로).
    /// </summary>
    private void BeginRenameByPath(string path)
    {
        if (FindVmByPath(path) is not { } vm) return;
        ActiveItems.SelectedItem = vm;
        if (RealizeTileContainer(vm) is { } container) BeginRenameOf(container);
    }

    /// <summary>
    /// F2·우클릭 Rename 진입 (A94 2차): 타일 캡션 TextBlock을 인라인 편집(ExplorerRenameBox)으로
    /// 바꾼다. 캡션 조회 = <b>이름 기반</b>(A345 배치 3 — 종전 tile.Children[1] 인덱스 계약은
    /// 템플릿에 클라우드 배지가 끼어 자리가 밀릴 수 있어 폐기했다. 어긋나도 예외 없이 조용한
    /// return이라 증상이 "F2 무반응"으로만 보인다 — 좌 리스트가 A156에서 같은 이유로 이미
    /// 이름 조회로 옮겼다). 편집 상자는 잘라내기 투명도를 가진 내부 콘텐츠 Grid에 붙인다.
    /// 커밋 성공 갱신 = RefreshViaShell(편집이 끝난 뒤에만 — 편집 중 재스캔 금지).
    /// </summary>
    private void BeginRenameOf(SelectorItem item, Func<string, Task<(string? Notice, bool Denied)>>? renameAsync = null)
    {
        if (VmOf(item) is not { } vm) return; // A345 배치 3 — VmOf 단일 해석
        if (item.ContentTemplateRoot is not Grid tile) return;
        var content=ContentHostOf(tile);
        if (content.Children.OfType<TextBlock>().FirstOrDefault(t => t.Name == TileCaptionName)
            is not { } caption) return;
        ExplorerRenameBox.Begin(content, caption, vm.Path, vm.IsFolder, MakeOpUi(), RefreshViaShell, renameAsync);
    }

    /// <summary>조작 후 갱신 — 폴더 상태의 단일 원본(좌 리스트)을 셸이 다시 항해시키는 A93 경로.</summary>
    private void RefreshViaShell()
    {
        if (CurrentFolder is not { Length: > 0 } folder) return;
        ColumnSession?.InvalidateDetailsForRefresh(folder);
        FolderActivated?.Invoke(folder);
    }

    /// <summary>
    /// 파일 조작용 UI 문맥 (A94 3차) — 이 그리드 창의 DispatcherQueue·XamlRoot(충돌 대화상자용)와
    /// ShowNotice 채널(진행 문구 라이브 갱신용)을 조작 시작 시점에 캡처한다. 4차부터는 영구 삭제
    /// 확인·접근 거부 안내(관리자 재시작 제안)와 이름변경·새 폴더 실패 보고까지 같은 문맥을 쓴다.
    /// </summary>
    private ExplorerFileOps.OpUi MakeOpUi() => new(DispatcherQueue, XamlRoot, ShowNotice);

    /// <summary>
    /// Del·우클릭 Delete (A94 2차): 휴지통 경유 삭제(StorageDeleteOption.Default —
    /// ExplorerFileOps 주석). 확인 대화상자 없음(탐색기 관례) — 실패만 안내 문구,
    /// 권한 부족은 관리자 재시작 제안(A94 4차 — ReportAsync).
    /// </summary>
    private async Task DeleteWithNoticeAsync(IReadOnlyList<string> paths)
    {
        var ui = MakeOpUi();
        var result = await ExplorerFileOps.DeleteToRecycleAsync(paths);
        RefreshViaShell();
        await ExplorerFileOps.ReportAsync(result.Notice("deleted"), result.Denied, ui);
    }

    /// <summary>
    /// Shift+Del = 영구 삭제 (A94 4차): 탐색기 동등으로 **영구 삭제만** 확인창을 띄우고(기본 버튼 =
    /// Cancel), 확인하면 휴지통을 거치지 않고 지운다. 대상 선택 규칙·재스캔·실패 안내는 Del과
    /// 같은 경로다(좌 리스트 단일 원본 경유 재스캔). 취소하면 아무것도 하지 않는다.
    /// </summary>
    private async Task PermanentDeleteWithConfirmAsync(IReadOnlyList<string> paths)
    {
        var ui = MakeOpUi();
        if (!await ExplorerDialogs.ConfirmPermanentDeleteAsync(ui.Dispatcher, ui.Root, paths)) return;
        var result = await ExplorerFileOps.DeletePermanentlyAsync(paths);
        RefreshViaShell();
        await ExplorerFileOps.ReportAsync(result.Notice("deleted"), result.Denied, ui);
    }

    /// <summary>
    /// A433 정정: 열 수를 고정하고 기존 floor(가용 폭 / 열 수)로 타일 폭을 계산한다.
    /// 체크·상태 배지는 자기 타일의 실제 폭에 맞춰 별도로 축소한다. ItemsWrapGrid의 셀 슬롯에
    /// 지정하므로 컨테이너의 내부 여백을 다시 빼거나 개별 타일을 재작성하지 않는다.
    /// <para>
    /// A439: 현재 측정의 폭으로 셀 치수를 먼저 맞춘다. 새 창 폭에 이전 작은 셀을 대입하면
    /// WinUI가 한 번에 너무 많은 컨테이너를 만들고, 나중에 셀을 키워도 그 캐시를 유지한다.
    /// 부모 측정 중 처음 만들어지는 패널은 Loading에서 같은 폭을 받아 첫 측정 전에 적용한다.
    /// 기존 패널·항목·선택·초점은 교체하지 않고 UpdateLayout도 여기서 호출하지 않는다.
    /// </para>
    /// </summary>
    protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize)
    {
        _tileMeasureWidth = availableSize.Width;
        if (TileGrid?.ItemsPanelRoot is ItemsWrapGrid wrap)
            ApplyTileSize(wrap, _tileMeasureWidth);
        return base.MeasureOverride(availableSize);
    }

    private void OnTilePanelLoading(FrameworkElement sender, object args)
    {
        // WinUI의 Loading은 해당 요소의 MeasureOverride 전에 발생한다.
        // 아직 ItemsPanelRoot로 조회되지 않는 첫 패널도 생성 시의 가용 폭을 받는다.
        if (sender is ItemsWrapGrid wrap) ApplyTileSize(wrap, _tileMeasureWidth);
    }

    private void ApplyTileSize()
    {
        if (TileGrid.ItemsPanelRoot is not ItemsWrapGrid wrap) return;
        ApplyTileSize(wrap, TileGrid.ActualWidth, useArrangedViewport: true);
    }

    private void ApplyTileSize(ItemsWrapGrid wrap, double availableWidth, bool useArrangedViewport = false)
    {
        var width = availableWidth - TileGrid.Padding.Left - TileGrid.Padding.Right -
            TileGrid.BorderThickness.Left - TileGrid.BorderThickness.Right;
        if (useArrangedViewport && FindRetryDescendant<ScrollContentPresenter>(TileGrid) is { ActualWidth: > 0 } viewport)
            width = Math.Min(width, viewport.ActualWidth);
        if (ExplorerTileLayout.Measure(width, _columns) is not { } layout) return;
        if (wrap.ItemWidth == layout.ItemWidth && wrap.ItemHeight == layout.ItemHeight) return;
        // SizeChanged보다 먼저 치수가 바뀌어도 사용자 스크롤 앵커로 잘못 저장하지 않는다.
        PreserveLogicalAnchor();
        if (wrap.ItemWidth != layout.ItemWidth) wrap.ItemWidth = layout.ItemWidth;
        // A387: 11에서 14 DIP로 커진 캡션의 기본 줄 높이 증가분을 셀 높이에 더한다.
        // 캡션 Auto 행이 미리보기의 공간을 가져가지 않도록 세로에만 4 DIP를 확보한다.
        // 좁은 셀도 캡션과 체크박스가 들어갈 세로 공간을 확보한다.
        if (wrap.ItemHeight != layout.ItemHeight) wrap.ItemHeight = layout.ItemHeight;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        PreserveLogicalAnchor();
        if (_tileSizeQueued) return;
        _tileSizeQueued = true;
        // 부모의 SizeChanged 안에서는 내부 뷰포트가 아직 이전 폭일 수 있다.
        // 현재 배치를 마친 뒤 한 번만 읽어 넓히기 때 이전 열 수에 머무르지 않게 한다.
        if (!DispatcherQueue.TryEnqueue(() =>
        {
            _tileSizeQueued = false;
            if (IsLoaded) ApplyTileSize();
        })) _tileSizeQueued = false;
    }

    // ---------- 타일 구성 ----------
    // A345 배치 3: 타일 자체(루트 Grid·캡션·클라우드 배지·컨테이너 정렬)는 이제 XAML
    // DataTemplate + ItemContainerStyle이 만든다 — 종전 MakeTile·MakeCloudBadge는 그와 함께
    // 삭제됐다. 코드에 남은 것은 미리보기 조각(폴더 글리프·확장자 타일·텍스트 블록·배지 2종·
    // 오디오 정보)뿐이고, 그 조각들을 언제 어디에 넣을지는 ContainerContentChanging이 정한다.

    /// <summary>
    /// 타일에 드래그 아웃(전 항목)과 드랍 대상(폴더 타일만)을 건다 (A94 —
    /// ExplorerPane.AttachDragDrop과 같은 구성: 데퍼럴이 있는 컨테이너 CanDrag 경로).
    /// 잡은 타일이 선택에 포함돼 있으면 선택 전부를, 아니면 그 타일 하나만 싣는다(윈도우 관례).
    /// 폴더 타일 핸들러가 Handled를 걸므로 루트(LayoutRoot) 핸들러와 이중 처리되지 않는다.
    /// </summary>
    /// <remarks>
    /// A345 배치 3: 항목을 캡처하지 않는다 — 세 핸들러 전부 발화 시점에 VmOf로 다시 푼다
    /// (재활용된 컨테이너가 옛 파일을 끌거나 옛 폴더로 드랍받는 사고의 방지선). 드랍 갈래는
    /// <b>부착 시점에 폴더/파일을 가르지 않고</b> 항상 걸어 두고 핸들러 안에서 "지금 이 컨테이너가
    /// 폴더인가"로 가른다 — 실제 수용 여부는 AllowDrop이 정하고 그 값은 매
    /// ContainerContentChanging이 다시 정한다.
    /// </remarks>
    private void AttachDragDrop(SelectorItem item)
    {
        item.CanDrag = true;
        item.DragStarting += async (_, args) =>
        {
            var deferral = args.GetDeferral();
            try
            {
                if (VmOf(item) is not { } vm ||
                    !await ExplorerFileOps.FillDragDataAsync(args.Data, PathsFor(vm.Entry)))
                    args.Cancel = true; // 실을 항목이 없다(그새 삭제·재활용 등)
            }
            finally
            {
                deferral.Complete();
            }
        };

        item.AllowDrop = VmOf(item) is { IsFolder: true }; // 초기값(이후는 CCC가 매번 다시 정한다)
        item.DragOver += (_, e) =>
        {
            if (VmOf(item) is { IsFolder: true } vm) ExplorerFileOps.HandleTargetDragOver(e, vm.Path);
        };
        item.Drop += (_, e) =>
        {
            if (VmOf(item) is { IsFolder: true } vm) HandleDrop(e, vm.Path);
        };
    }

    /// <summary>폴더 타일: Segoe Fluent 폴더 글리프 — ExplorerPane 그리드/리스트와 같은 E8B7.</summary>
    private static Viewbox MakeFolderGlyph() => new()
    {
        Stretch = Stretch.Uniform,
        StretchDirection = StretchDirection.DownOnly,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new FontIcon { Glyph = "\uE8B7", FontSize = 40 },
    };

    // A352 배치 4: 이미지 확장자 판정(IsImageFile — ImageFolderNavigator.SupportedExtensions
    // 재사용, A93)을 삭제했다. 마지막 사용처가 "클라우드 전용 이미지만 캐시 전용 썸네일" 갈래
    // 였는데 그 갈래 자체가 사라져(아래 문단) 이미지인지 여부는 이 표면의 미리보기 선택에 더는
    // 영향을 주지 않았다. A398은 로컬 PNG/APNG/TIFF에만 워커 디코드를 추가한다.
    // 셸 결과에 다시 회전하지 않고 원본의 방향을 적용한 BGRA를 기존 WriteableBitmap으로 보낸다.
    // 캐시 전용 요청·클라우드 placeholder는 원본을 열지 않으며 URI 기반 XAML 디코드는 쓰지 않는다.

    // A352 배치 2: 로컬 이미지 원본 전용 갈래(StartImagePreview — BitmapImage.UriSource +
    // DecodePixelWidth 직접 디코드, A93)를 삭제했다. 근거 = A352 트레이스
    // (docs/verification/thumbnail-crash-trace-A352.md 첫 채취 구간): 그 경로가 세션 전체에서 딱 3번 돌았고
    // 그 직후 프로세스가 사라졌다 — 관리 예외(exc 줄)도 ImageOpened/ImageFailed도 없이
    // 이벤트 1000(Microsoft.UI.Xaml.dll · 0xC000027B stowed)만 남았다. 즉 XAML 네이티브
    // 이미지 파이프라인 안에서 죽었다. 문제의 PNG 3장은 파일 자체가 정상이었고(8비트 RGBA ·
    // CRC 정상 · 인터레이스 없음), 그 3장을 폴더 밖으로 옮기면 크래시가 사라졌다.
    // 대체 = 셸 썸네일 갈래(FillShellThumbnailAsync — 워커 FetchTilePreview로 바이트를 받아
    // BitmapImage.SetSourceAsync). 이미지 뷰어 본체·좌 그리드가 이미 쓰는 검증된 관용구이고,
    // 요청 폭도 같은 PreviewDecodeWidth(768)라 화질 차이가 없다.

    // A352 배치 4: 클라우드 전용(placeholder) 이미지 전용 갈래 FillCachedThumbnailAsync를
    // 삭제했다 — 이 표면에서 UI 스레드가 StorageFile을 만지던 유일한 자리였고, 힙 포함 크래시
    // 덤프의 stowed 스택이 지목한 곳이 정확히 여기다(클래스 상단 "불가침 규칙" 문단).
    // 대체는 신설이 아니라 통합이다: placeholder도 FillShellThumbnailAsync로 보내면 워커의
    // FetchTilePreview가 entry.IsPlaceholder를 cachedOnly로 받아 ReturnOnlyIfCached로 요청하므로
    // A175(하이드레이션 금지)와 A270 ③(아이콘형은 확장자 타일을 덮지 않는다)이 그대로 성립하고,
    // 요청 폭(PreviewDecodeWidth)도 같은 값이다. 달라지는 것은 대기 배지 하나뿐이다 —
    // 종전 placeholder 갈래는 배지 없이 돌았는데 공통 갈래라 이제 붙는다(통일 쪽을 택했다).

    /// <summary>
    /// 이미지 외 파일 타일: 담당 모듈 액센트 색 배경 + 확장자 대문자 (A93).
    /// 담당 모듈이 없으면(액센트 null) 중립 레이어 색 — Branding.ModuleAccent의 폴백 규칙 그대로.
    /// </summary>
    private UIElement MakeExtensionTile(ExplorerListing.Entry entry, string? audioInfo = null)
    {
        var ext = Path.GetExtension(entry.Name).TrimStart('.').ToUpperInvariant();
        var accent = Branding.ModuleAccent(ModuleIdForFile?.Invoke(entry.Path));

        var label = new TextBlock
        {
            Text = ext.Length > 0 ? ext : "?",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (accent is not null) // 액센트 배경 위에서만 흰 글자 — 중립 배경은 테마 기본색 유지
            label.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);
        // A427's neutral card face owns this label's contrast; artwork overlay labels keep theirs.
        KOTU.Core.Appearance.DesignScope.SetRole(label,KOTU.Core.Appearance.DesignElementRole.NeutralText);

        UIElement content = label;
        Grid? audioRows = null;
        if (!string.IsNullOrEmpty(audioInfo))
        {
            // A417: 작은 셀에서도 확장자와 요약은 별도 행을 차지한다. 높이가 모자라면
            // 두 행을 함께 축소하며, 정상 크기에서는 기존 글꼴보다 커지지 않는다.
            // Viewbox의 축소된 DesiredSize를 다시 폭으로 쓰지 않는다. 라벨의 자연 폭을
            // 최솟값으로 유지해 극단적으로 좁은 슬롯에서도 글리프를 자르지 않고 축소한다.
            label.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var rows = new Grid { MinWidth = label.DesiredSize.Width, Width = label.DesiredSize.Width };
            audioRows = rows;
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rows.Children.Add(label);
            var summary = MakeAudioInfoText(entry, audioInfo);
            KOTU.Core.Appearance.DesignScope.SetRole(summary,KOTU.Core.Appearance.DesignElementRole.NeutralText);
            Grid.SetRow(summary, 1);
            rows.Children.Add(summary);
            var fit = new Viewbox { Child = rows, Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.DownOnly };
            // 두 행은 아래 Border의 가용 폭으로 측정하고 Viewbox는 필요한 만큼만 축소한다.
            content = fit;
        }
        var face = new Grid();
        face.Children.Add(content);
        var tile = new Border
        {
            Margin = new Thickness(8),
            CornerRadius = new CornerRadius(6),
            Background = accent is { } color
                ? new SolidColorBrush(color)
                : (Brush)Application.Current.Resources["LayerFillColorDefaultBrush"],
            Child = face,
        };
        KOTU.Core.Appearance.DesignScope.SetRole(tile, KOTU.Core.Appearance.DesignElementRole.Card);
        if (audioRows is { } boundedRows)
        {
            // Border는 바깥 preview host 슬롯에 stretch된다. 자식 Viewbox의 크기와 독립적이다.
            tile.SizeChanged += (_, args) => boundedRows.Width = Math.Max(boundedRows.MinWidth, args.NewSize.Width);
        }
        if (!string.IsNullOrEmpty(audioInfo)) ToolTipService.SetToolTip(tile, audioInfo);
        return tile;
    }

    // ---------- 텍스트 내용 프리뷰 (A233) ----------

    /// <summary>
    /// 내용 프리뷰 대상 텍스트 파일인지 (A233) — 문서 모듈 담당 목록(DocumentModule.Extensions)
    /// 재사용에서 PDF와 오피스 패키지 형식을 뺀다(ExplorerPane.InfoKindOf의 Text 갈래와 같은 판정 — 그쪽은 Pdf
    /// 갈래가 먼저 잡고 여기는 명시 제외. A224류 목록 추가분 자동 추종). 클라우드 전용
    /// (placeholder) 파일은 앞부분 읽기조차 하이드레이션이라 제외한다(A175 — 확장자 타일 유지).
    /// </summary>
    private static bool IsTextPreviewFile(ExplorerListing.Entry entry) =>
        BrowseInfo.CanReadContent(entry)
        && !string.Equals(Path.GetExtension(entry.Name), ".pdf", StringComparison.OrdinalIgnoreCase)
        && !KOTU.DocumentModel.OfficeTextReader.Supports(entry.Name)
        && ExplorerListing.MatchesExtension(entry.Name, KOTU.Module.Document.DocumentModule.Extensions);

    /// <summary>
    /// 오디오 정보 표기(A270) 대상인지 — 오디오 모듈 담당 목록(AudioModule.Extensions)을 그대로
    /// 재사용한다(ExplorerPane.InfoKindOf의 Audio 갈래와 같은 모듈 public static 참조 선례라
    /// 목록 추가분을 자동 추종한다). 클라우드 전용(placeholder) 파일은 셸 속성 조회조차
    /// 하이드레이션(전체 다운로드)을 부를 수 있어 제외한다(A175 — 확장자 타일 그대로).
    /// </summary>
    private static bool IsAudioInfoFile(ExplorerListing.Entry entry) =>
        BrowseInfo.CanReadContent(entry)
        && ExplorerListing.MatchesExtension(entry.Name, KOTU.Module.Audio.AudioModule.Extensions);

    /// <summary>
    /// 게이트(동시 TextPreviewConcurrency건) 획득 후 워커에서 파일 앞부분을 읽어 타일 내용을
    /// 교체한다 (A233). UI 스레드에서 시작하므로 await 후속부도 UI 스레드다(ExplorerPane.
    /// LoadDetailInfoAsync의 A194 발사 구조 — 별도 디스패치 없이 재대조가 성립하는 근거).
    /// 게이트 통과 시점의 seq 대조가 자연 배압이다: 재스캔 빈발(A131)로 보류가 쌓여도 낡은 예약은
    /// 읽기 자체를 시작하지 않는다. 실패(잠김·삭제 경합·풀 닫힘 취소)는 조용히 확장자 타일 유지 —
    /// 안내 없음(사양). Unloaded는 _showSeq를 올려 보류 전부를 무산시킨다(생성자 주석).
    /// <para>
    /// A345 배치 3: host를 클로저로 캡처하던 종전 근거("컨테이너 재사용 없음 — ShowEntries가
    /// 타일을 매번 새로 만든다")가 <b>무효가 됐다</b>. 배치 4(낙수 42)에서는 캡처 자체를 그만뒀다:
    /// 완료 시점에 <see cref="LivePreviewHostOf"/>로 "이 항목이 지금 어느 자리에 있나"를 다시
    /// 찾는다(발사 때 그 자리를 대조하면, 스크롤 왕복으로 다른 컨테이너에 재실체화된 항목이
    /// 화면에 영영 안 뜬다 — 재발사도 PreviewInFlight 뒤라 없다). 읽어 온 문자열은 그 조회보다
    /// <b>먼저</b> 뷰모델에 저장한다 — 화면에 못 얹더라도 그 항목이 다시 실체화될 때 파일을 또
    /// 읽지 않고, 위상 0이 캐시에서 곧바로 그린다.
    /// </para>
    /// </summary>
    private async Task FillTextPreviewAsync(ExplorerEntryVm vm, int seq)
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(_previewBatch.Token, vm.Requests.Token);
        var cancellation = request.Token;
        if (seq != _showSeq || cancellation.IsCancellationRequested) return;
        if (vm.PreviewInFlight) return; // 같은 항목의 중복 발사 방지
        vm.PreviewInFlight = true;
        try
        {
            using var lease = await CancellableBatch.EnterAsync(_textReadGate, cancellation); // UI 문맥 await — 후속부는 UI 스레드로 복귀
            {
                if (seq != _showSeq) return; // ① 대기 중 낡음 — 발사 자체를 접는다
                string? text;
                try
                {
                    _previewTextRequests++;
                    var preview = await TextPool.Run(ctx => CloudFileAccess.ReadLocalPreview(
                        vm.Path, !BrowseInfo.CanReadContent(vm.Entry), ctx.Cancellation, () => ReadTextPreview(vm.Path)), cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    if (!preview.Verified)
                    {
                        // 재실체화 전까지 같은 자리의 재측정은 건너뛰되 빈 파일로 캐시하지 않는다.
                        if (seq == _showSeq && LivePreviewHostOf(vm) is { } blocked) blocked.Tag = PreviewTarget(blocked);
                        return;
                    }
                    text = preview.Value;
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    DiagTrace.Write("tiles", $"text failed {vm.Path} {ex.GetType().Name}: {ex.Message}"); // A352 배치 1
                    return; // 읽기 실패·풀 닫힘(취소 Task) — 확장자 타일 유지(재시도 여지도 남긴다)
                }
                if (seq != _showSeq || cancellation.IsCancellationRequested) return;
                if (text is null)
                {
                    vm.PreviewKnownEmpty = true; // 빈 파일·전부 공백 — 다시 읽을 이유가 없다
                    return;
                }
                vm.PreviewText = text; // ② 화면 판정보다 먼저 — 재실체화 시 재읽기 없음
                // ③ 적용 시점에 자리를 다시 찾는다(A345 배치 4) — 화면 밖이면 그리지 않는다.
                if (seq != _showSeq || LivePreviewHostOf(vm) is not { } host) return;
                // A335 계측: 타일 내용이 화면에 처음 얹히는 순간. Mark는 같은 이름을 한 번만
                // 기록하므로(NavDiagnostics.Mark) 두 갈래(텍스트 미리보기·셸
                // 썸네일) 어디서 먼저 와도 첫 것만 남는다.
                NavDiagnostics.Mark("prev0");
                if (DiagTrace.Enabled) DiagTrace.Write("tiles", "text done " + vm.Path); // A352 배치 1
                host.Children.Clear();
                host.Children.Add(MakeTextPreviewBlock(text));
            }

        }
        catch (OperationCanceledException) { }
        finally
        {
            vm.PreviewInFlight = false;
        }
    }

    /// <summary>
    /// 워커 스레드: 파일 앞부분(상한 TextPreviewMaxBytes)만 읽어 프리뷰 문자열을 만든다 (A233).
    /// 인코딩 판정은 DocumentView.ReadTextSmart의 최소 복제(모듈 뷰 내부 private이라 직접 참조
    /// 불가 — DocumentQuickInfo가 같은 사정으로 같은 규칙을 복제한 선례): BOM(UTF-8·UTF-16 LE/BE)
    /// 우선, 없으면 엄격 UTF-8 시도, 깨질 때만 CP949 폴백. 상한에서 잘린 버퍼의 불완전한 UTF-8
    /// 꼬리는 떼고 판정한다(진짜 UTF-8이 CP949로 오판되지 않게 — DocumentQuickInfo와 동일 처리).
    /// CP949는 제공자 등록 없는 직접 취득(Cp949ZipReader·SubtitleCharset 관용구) — 취득 실패는
    /// null. 표시는 앞 TextPreviewMaxLines줄까지, 전부 공백이면 null(호출부가 확장자 타일 유지).
    /// 예외(잠김·삭제 경합 등)는 호출부 catch가 삼킨다.
    /// </summary>
    private static string? ReadTextPreview(string path)
    {
        using var stream = SharedRead.Open(path); // A353: 쓰는 중인 파일도 프리뷰한다
        if (stream.Length == 0) return null; // 빈 파일 — 보여 줄 내용이 없다
        var truncated = stream.Length > TextPreviewMaxBytes;
        var bytes = new byte[Math.Min(stream.Length, TextPreviewMaxBytes)];
        stream.ReadExactly(bytes);

        string text;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            text = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        else
        {
            var length = truncated ? TrimIncompleteUtf8Tail(bytes) : bytes.Length;
            try
            {
                text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false,
                    throwOnInvalidBytes: true).GetString(bytes, 0, length);
            }
            catch (DecoderFallbackException)
            {
                // 레거시 한글(CP949) — 프리뷰는 근사면 충분해 UTF-16 BOM 없는 파일 등이 여기로
                // 떨어져도 깨진 글자 타일일 뿐 무해하다(열기는 문서 모듈의 정식 판정이 한다).
                var cp949 = CodePagesEncodingProvider.Instance.GetEncoding(949);
                if (cp949 is null) return null; // 제공자 취득 실패 — 프리뷰 없음
                text = cp949.GetString(bytes);
            }
        }

        // 앞 N줄만 — 타일에 그 이상 안 보인다. CR은 떼서 CRLF 파일의 줄 끝 제어문자를 지운다.
        var lines = text.Split('\n');
        var preview = string.Join('\n',
            lines.Take(Math.Min(lines.Length, TextPreviewMaxLines)).Select(l => l.TrimEnd('\r')));
        return preview.Trim().Length == 0 ? null : preview;
    }

    /// <summary>버퍼 끝의 불완전한 UTF-8 시퀀스를 제외한 길이 — DocumentQuickInfo.
    /// TrimIncompleteUtf8Tail의 복제(그쪽이 private이라 참조 불가 — 동작 동일, A233).
    /// 끝에서 최대 3바이트의 연속 바이트(상위 2비트 = 0x80)를 거슬러 리드 바이트를 찾고,
    /// 그 시퀀스의 기대 길이가 버퍼를 넘으면 리드 바이트 앞에서 자른다.</summary>
    private static int TrimIncompleteUtf8Tail(byte[] bytes)
    {
        for (var i = bytes.Length - 1; i >= 0 && i >= bytes.Length - 4; i--)
        {
            if ((bytes[i] & 0xC0) == 0x80) continue; // 연속 바이트 — 더 거슬러 간다
            var expected = (bytes[i] & 0xE0) == 0xC0 ? 2
                : (bytes[i] & 0xF0) == 0xE0 ? 3
                : (bytes[i] & 0xF8) == 0xF0 ? 4
                : 1; // ASCII 또는 불량 리드 — 불완전으로 보지 않는다
            return bytes.Length - i < expected ? i : bytes.Length;
        }
        return bytes.Length; // 끝 4바이트가 전부 연속 바이트 — 불량이므로 그대로 검사
    }

    /// <summary>
    /// 내용 프리뷰 요소 (A233): 확장자 타일(MakeExtensionTile)과 같은 테두리 구성 — 테마 대응
    /// 중립 레이어 배경(LayerFillColorDefaultBrush) 위 소형 Windows 기본 글꼴 텍스트다.
    /// A446: 앱이 지정하는 평문 본문과 같은 언어별 기본 글꼴을 쓴다. 긴 줄은 줄마다
    /// 말줄임(캡션과 같은 CharacterEllipsis), 세로 넘침은 위부터 그려진다(줄 수 상한 12가
    /// 이미 있어 실용상 충분 — 확장자 라벨은 유지하지 않는다: 겹침 없는 단순한 쪽 사양).
    /// </summary>
    private static UIElement MakeTextPreviewBlock(string text) => new Border
    {
        Name = "DocumentTextPreview",
        Margin = new Thickness(8),
        CornerRadius = new CornerRadius(6),
        Background = (Brush)Application.Current.Resources["LayerFillColorDefaultBrush"],
        Padding = new Thickness(6, 4, 6, 4),
        Child = new TextBlock
        {
            Text = text,
            FontSize = 9,
            FontFamily = FontFamily.XamlAutoFontFamily,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        },
    };

    // ---------- 비이미지 셸 썸네일 (A242) ----------

    /// <summary>
    /// A243: 지연 교체 대기 배지 — 정적 글리프(E895 Sync). ProgressRing은 기각(CI가 컴파일
    /// 전용이라 애니메이션을 검증할 수 없다 — A94류 보수 관용구). 확장자 타일을 가리지 않게
    /// 우하단 소형·저투명으로 겹치고, 히트 테스트에서도 뺀다(타일 히트 판정은 조상 탐색
    /// (EntryFromSource)이라 영향이 없지만 명시해 둔다).
    /// </summary>
    private Viewbox MakePendingBadge(double tileWidth)
    {
        var content = new Grid();
        content.SizeChanged += OnTileOverlayNaturalSizeChanged;
        content.Children.Add(new FontIcon
        {
            Glyph = "\uE895",
            FontSize = 10,
            Opacity = 0.55,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 12, 12),
            IsHitTestVisible = false,
        });
        var badge = new Viewbox
        {
            Name = "TilePendingBadgeScale", Child = content,
            Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            IsHitTestVisible = false,
        };
        SetTileOverlaySize(badge, tileWidth);
        return badge;
    }

    // A337 클라우드 배지는 A345 배치 3에서 XAML DataTemplate으로 옮겼다(TileCloudBadge) —
    // 대기 배지와 같은 한 벌이고 자리만 반대쪽 위다. 표시 여부 = ExplorerEntryVm.
    // CloudBadgeVisibility(썸네일 성공 여부와 무관하게 남는다 — 이 배지가 말하는 것은
    // "미리보기가 없다"가 아니라 "이 파일은 로컬에 없다"이기 때문이다. 히트 테스트에서
    // 빼지 않는 것도 그대로다 — 툴팁이 그 사실을 설명하는 유일한 자리다).

    /// <summary>
    /// 게이트(동시 ThumbFetchConcurrency건) 획득 후 워커에서 셸 썸네일을 추출해 타일 내용을
    /// 교체한다 (A242 — FillTextPreviewAsync와 같은 A194 발사 구조: UI 스레드에서 시작하므로
    /// await 후속부도 UI 스레드다). 클라우드 전용(placeholder) 파일은 entry.IsPlaceholder가
    /// 그대로 워커의 cachedOnly가 되어 캐시·클라우드 제공 썸네일만 요청한다(A175 하이드레이션
    /// 금지 불변 — 속성 조회도 IsAudioInfoFile이 미리 접는다). 추출 실패·썸네일 없음·비트맵
    /// 디코드 실패는 배지만 걷고 확장자 타일 유지(안내 없음·사양).
    /// <b>A352 배치 4</b>: 클라우드 전용 이미지도 이 함수로 온다 — UI 스레드에서 StorageFile을
    /// 부르던 전용 갈래(FillCachedThumbnailAsync)를 삭제하고 이 한 곳으로 합쳤다.
    /// A270: 한 워커 왕복이 썸네일과 오디오 정보를 함께 물어 오므로 대조도 한 벌이다 —
    /// 교체 없음(아이콘형·실패) 갈래에서는 확장자 타일 하단에 정보를 얹고(MakeAudioInfoText),
    /// 앨범아트로 교체된 갈래에서는 아트 하단 반투명 띠로 같은 정보를 얹는다(MakeAudioInfoBand).
    /// 배지는 어느 갈래에서든 정보 표기보다 먼저 걷힌다(교체 갈래는 Clear가 겸한다).
    /// <para>
    /// A345 배치 3: host·badge를 클로저로 캡처하던 종전 근거("타일 전용 — 재사용 없음")가
    /// <b>무효가 됐다</b>. 배치 4(낙수 42)에서는 캡처를 통째로 그만뒀다: 완료 시점 판정이
    /// <c>seq</c>(폴더 전환) + <see cref="LivePreviewHostOf"/>(적용 시점의 자리 재조회) 두 겹이다.
    /// 배지를 "걷어내는" 대신 그 자리를 <see cref="RedrawFallbackTile"/>로 다시 그리는 이유도
    /// 같다 — 재실체화된 새 자리에는 걷어낼 배지가 애초에 없다. 워커 결과는 그 판정보다
    /// <b>먼저</b> 뷰모델에 남긴다 — 오디오 정보는 AudioInfo에, "썸네일 없음"은
    /// PreviewKnownEmpty에. 그래야 화면에 못 얹은 결과도 다음 실체화에서 재사용된다.
    /// 일반 성공 비트맵은 재활용 뒤 다시 fetch한다. 자동 성공이 편집/비가시 상태에서 도착하면
    /// Retry partial이 최대3개를 임시 보관하여 다음 표시 때 추가 요청 없이 적용한다.
    /// </para>
    /// </summary>
    private async Task FillShellThumbnailAsync(ExplorerEntryVm vm, int seq, bool automatic = false,
        CancellationToken retryCancellation = default)
    {
        using var request = CancellationTokenSource.CreateLinkedTokenSource(_previewBatch.Token, vm.Requests.Token, retryCancellation);
        var cancellation = request.Token;
        if (seq != _showSeq || cancellation.IsCancellationRequested) return;
        if (automatic && (!IsRetryVisible(vm) || ExplorerRenameBox.IsEditing)) return;
        if (LivePreviewHostOf(vm) is not { } initialHost) return;
        var target = PreviewTarget(initialHost);
        if (target.Width <= 0 || target.Height <= 0) return;
        var retrySize = false;
        if (vm.PreviewInFlight) return; // 같은 항목의 중복 발사 방지
        vm.PreviewInFlight = true;
        try
        {
            using var lease = await CancellableBatch.EnterAsync(_thumbFetchGate, cancellation); // UI 문맥 await — 후속부는 UI 스레드로 복귀
            {
                if (seq != _showSeq || cancellation.IsCancellationRequested ||
                    (automatic && (!IsRetryVisible(vm) || ExplorerRenameBox.IsEditing))) return;
                var entry = vm.Entry;
                var wantAudioInfo = !automatic && IsAudioInfoFile(entry);
                TilePreview result;
                try
                {
                    _previewShellRequests++;
                    result = await ThumbPool.Run(ctx => RunTilePreview(entry.Path, !BrowseInfo.CanReadContent(entry),
                        wantAudioInfo, target, ctx.Cancellation, automatic), cancellation);
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    result = new(null, null, ClassifyPreviewFailure(ex));
                }
                if (seq != _showSeq || vm.Requests.Token.IsCancellationRequested) return;
                if (result.Started) ObserveRetry(vm, result);
                if (result.Publication.ClearAudio) vm.AudioInfo = null;
                if (automatic && result.Pixels is not null && seq == _showSeq && !vm.Requests.Token.IsCancellationRequested)
                {
                    vm.PreviewKnownEmpty = false;
                    if (!IsRetryVisible(vm) || ExplorerRenameBox.IsEditing || cancellation.IsCancellationRequested)
                    {
                        DeferReadyPreview(vm, result);
                        return;
                    }
                }
                if (result.Outcome == ThumbnailOutcome.Cancelled) return;
                if (automatic && (!IsRetryVisible(vm) || ExplorerRenameBox.IsEditing)) return;
                if (seq != _showSeq || cancellation.IsCancellationRequested) return;
                // 완성 픽셀과 오디오 정보를 분리한다. 디코드·축소는 이미 워커에서 끝났다.
                var pixels = result.Pixels;
                var info = result.Publication.Audio(result.Info, vm.AudioInfo);
                // ② 화면 판정보다 먼저 캐시에 남긴다 — 재활용됐어도 다음 실체화가 재사용한다.
                vm.AudioInfo = info;
                vm.PreviewKnownEmpty = pixels is null && !result.Publication.DiscardOriginal;
                if (seq != _showSeq) return; // ③ 폴더 전환
                if (pixels is null)
                {
                    // 실패·썸네일 없음·아이콘형(A270 ③) — 확장자 타일 유지(사양). 정보가 있으면
                    // 그 아래 얹는다. 대기 배지는 다시 그리기(Clear)가 함께 걷는다.
                    if (LivePreviewHostOf(vm) is { } empty)
                    {
                        // 상태 전환은 확정 실패가 아니다. 같은 자리의 반복 배치에서는 재발사하지 않는다.
                        if (result.Publication.DiscardOriginal) empty.Tag = target;
                        RedrawFallbackTile(empty, entry, info);
                    }
                    return;
                }
                try
                {
                    // 적용 시점에 자리를 다시 찾는다(A345 배치 4) — 화면 밖이면 그리지 않는다.
                    if (seq != _showSeq || cancellation.IsCancellationRequested || LivePreviewHostOf(vm) is not { } host) return;
                    if (PreviewTarget(host) != target) { retrySize = true; return; }
                    // The worker has decoded and filtered: UI only copies bounded premultiplied BGRA.
                    var bitmap = new WriteableBitmap(pixels.Width, pixels.Height);
                    using (var output = bitmap.PixelBuffer.AsStream()) output.Write(pixels.Bgra);
                    bitmap.Invalidate();
                    // A335 계측: 타일 내용이 화면에 처음 얹히는 순간. Mark는 같은 이름을 한 번만
                    // 기록하므로(NavDiagnostics.Mark) 두 갈래(텍스트 미리보기·셸
                    // 썸네일) 어디서 먼저 와도 첫 것만 남는다.
                    NavDiagnostics.Mark("prev0");
                    if (DiagTrace.Enabled) DiagTrace.Write("tiles", "shell done " + entry.Path); // A352 배치 1
                    host.Children.Clear();
                    host.Tag = target;
                    host.Children.Add(MakePreviewImage(bitmap));
                    // A270 ②: 앨범아트 위 정보 띠 — 배지는 위 Clear가 이미 걷었다(겹침 없음).
                    if (info is not null) host.Children.Add(MakeAudioInfoBand(info));
                }
                catch (OperationCanceledException) { return; }
                catch (Exception ex)
                {
                    if (seq != _showSeq || cancellation.IsCancellationRequested) return;
                    vm.PreviewKnownEmpty = true; // 손상 데이터 — 다시 받아도 같은 결과다
                    DiagTrace.Write("tiles", $"shell decode failed {entry.Path} {ex.GetType().Name}: {ex.Message}"); // A352 배치 1
                    // 디코드 실패 — 확장자 타일로 되돌린다(자리 재조회는 성공 갈래와 같은 규칙).
                    if (LivePreviewHostOf(vm) is { } failed) RedrawFallbackTile(failed, entry, info);
                }
            }

        }
        catch (OperationCanceledException) { }
        finally
        {
            vm.PreviewInFlight = false;
            if (retrySize && seq == _showSeq && !cancellation.IsCancellationRequested && LivePreviewHostOf(vm) is { } resized)
                QueuePreviewResize(resized);
        }
    }

    /// <summary>
    /// 워커 스레드: 타일 지연 교체 1회분 — 셸 썸네일 바이트(A242)와 오디오 정보 텍스트(A270)를
    /// 한 번의 왕복으로 함께 읽는다(StorageFile 취득도 1회. 파일당 워커 왕복이 2회가 되면
    /// 게이트 상한이 사실상 반토막 나고 seq 대조도 두 벌이 된다 — 통합이 그 둘을 다 막는다).
    /// 썸네일 = ExplorerPane.FetchThumbnail 이식·요청 크기만 PreviewDecodeWidth(이미지 실디코드
    /// 폭과 통일 — A275에서 256 → 768). StorageFile API는 agile이라 워커에서 불러도 되고, WinRT 비동기는
    /// 여기서 동기 대기한다(전용 스레드라 UI 교착 없음) — <b>단 무기한이 아니다</b>: A352 배치 3부터
    /// 셸 호출은 <see cref="ShellFetch.WaitOrThrow{T}"/>로 시한(5초)을 건다. 실측 근거 = 갓 복사된
    /// OneDrive 폴더의 파일에서 이 두 호출이 영구 대기해 워커 3칸이 전부 걸렸다(그 뒤 폴더 전체의
    /// 셸 썸네일이 멈췄다). 시한 초과는 TimeoutException으로 호출부에 올라간다.
    /// cachedOnly(A175): 옵션 없는 호출은
    /// 캐시가 비면 시스템이 원본을 열어 생성하므로 placeholder에서는 하이드레이션(전체
    /// 다운로드)이 된다 — ReturnOnlyIfCached로 캐시에 없으면 null.
    /// <b>A352 배치 4</b>: 클라우드 전용 이미지도 이 경로로 온다(종전 UI 스레드 갈래
    /// FillCachedThumbnailAsync의 대체). 그 갈래의 유일한 고유 규칙이 cachedOnly였고 여기 이미
    /// 있으므로, 합치면서 새로 넣은 것은 없다.
    /// <b>A270 ③</b>: 셸이 돌려준 것이 파일 종류 아이콘(Type = Icon)이면 Pixels = null로 접는다 —
    /// 무정보 제네릭 아이콘이 정보가 있는 확장자 타일을 덮는 반개선을 막는 전 파일 공통 규칙
    /// (되돌리려면 Type 판정 한 줄만 지우면 A242 종전 동작으로 복귀한다).
    /// 예외(잠김·삭제 경합)는 호출부 catch가 삼킨다.
    /// </summary>
    private sealed record TilePreview(ThumbnailRaster.Pixels? Pixels, string? Info,
        ThumbnailOutcome Outcome, bool AudioFailed = false, bool Started = true, ThumbnailRaster.Target Target = default,
        ThumbnailPublication Publication = default);

    private static ThumbnailOutcome ClassifyPreviewFailure(Exception ex) => ex switch
    {
        OperationCanceledException => ThumbnailOutcome.Cancelled,
        TimeoutException => ThumbnailOutcome.Timeout,
        InvalidDataException or ArgumentException => ThumbnailOutcome.InvalidOrOversized,
        UnauthorizedAccessException or FileNotFoundException or DirectoryNotFoundException => ThumbnailOutcome.AccessDeniedOrMissing,
        _ => ThumbnailOutcome.OtherFailure,
    };

    private static TilePreview RunTilePreview(string path, bool listedPlaceholder, bool wantAudioInfo,
        ThumbnailRaster.Target target, CancellationToken cancellation, bool automatic)
    {
        cancellation.ThrowIfCancellationRequested(); // 게이트/워커 대기 취소는 native 시도가 아니다.
        using var attempt = ThumbnailRetryRegistry.Process.Begin(path, automatic);
        if (automatic && attempt is null) return new(null, null, ThumbnailOutcome.Cancelled, Started: false);
        TilePreview result;
        try
        {
            result =
#if KOTU_THUMBNAIL_TEST_HARNESS
                HarnessProvider is { } provider ? provider(path, automatic, wantAudioInfo, target, cancellation) :
#endif
                FetchTilePreview(path, listedPlaceholder, wantAudioInfo, target, cancellation, automatic);
        }
        catch (Exception ex) { result = new(null, null, ClassifyPreviewFailure(ex), Publication: new(false, true)); }
        result = result with { Target = target };
        // 발사 뒤 취소는 제공자가 결과를 돌려줘도 잔류 위험을 보수적으로 기록한다.
        attempt?.Complete(cancellation.IsCancellationRequested ? ThumbnailOutcome.Cancelled : result.Outcome, result.AudioFailed);
        if (DiagTrace.Enabled) DiagTrace.Write("retry", $"result={(int)result.Outcome} auto={(automatic ? 1 : 0)} audioFailed={(result.AudioFailed ? 1 : 0)}");
        return result;
    }

    private static TilePreview FetchTilePreview(string path, bool listedPlaceholder, bool wantAudioInfo,
        ThumbnailRaster.Target target, CancellationToken cancellation, bool automatic)
    {
        var localAtStart = CloudFileAccess.CanReadContent(path, listedPlaceholder, cancellation);
        var access = ThumbnailAccessPlan.Create(automatic, localAtStart, wantAudioInfo);
        if (!access.CachedOnly && LocalImageThumbnail.Supports(path))
        {
            var local = LocalImageThumbnail.Read(path, listedPlaceholder, access.CachedOnly, target, cancellation);
            if (local is not null) return new(local, null, ThumbnailOutcome.Available);
            // Attributes changed after the initial access plan: stay on the cached-only route.
            access = new(true, false);
        }
        var file = ShellFetch.WaitOrThrow(StorageFile.GetFileFromPathAsync(path), cancellation);
        access = CloudFileAccess.RecheckThumbnail(path, access, cancellation);
        string? info = null;
        var audioFailed = false;
        if (access.ReadAudio)
        {
            try { info = FetchAudioInfo(file, cancellation); }
            catch (OperationCanceledException) { throw; }
            catch { audioFailed = true; } // timeout이 삼켜져도 최종 miss의 재시도 자격은 낮춘다.
            access = CloudFileAccess.RecheckThumbnail(path, access, cancellation);
        }
        var result = ReadShellThumbnail(file, access, target, info, audioFailed, cancellation);
        var publication = CloudFileAccess.CompleteThumbnail(path, access, automatic && localAtStart, cancellation);
        if (publication.DiscardOriginal && result.Outcome is (ThumbnailOutcome.Available or
            ThumbnailOutcome.CacheMiss or ThumbnailOutcome.IconFallback))
            return new(null, null, ThumbnailOutcome.AccessDeniedOrMissing, audioFailed, Publication: publication);
        // 손상·시간 초과 등의 기존 실패와 재시도 차단은 접근 전환으로 완화하지 않는다.
        return result with { Info = publication.Audio(info, null), Publication = publication with { DiscardOriginal = false } };
    }

    private static TilePreview ReadShellThumbnail(StorageFile file, ThumbnailAccessPlan access,
        ThumbnailRaster.Target target, string? info, bool audioFailed, CancellationToken cancellation)
    {
        try
        {
            cancellation.ThrowIfCancellationRequested();
            using var thumb = ShellFetch.WaitOrThrow(access.CachedOnly
                ? file.GetThumbnailAsync(ThumbnailMode.SingleItem, PreviewDecodeWidth, ThumbnailOptions.ReturnOnlyIfCached)
                : file.GetThumbnailAsync(ThumbnailMode.SingleItem, PreviewDecodeWidth), cancellation, late => late?.Dispose());
            if (thumb is null || thumb.Size == 0) return new(null, info, ThumbnailOutcome.CacheMiss, audioFailed);
            if (thumb.Type == ThumbnailType.Icon) return new(null, info, ThumbnailOutcome.IconFallback, audioFailed);
            if (thumb.Size > ThumbnailRaster.MaxEncodedBytes) return new(null, info, ThumbnailOutcome.InvalidOrOversized, audioFailed);
            cancellation.ThrowIfCancellationRequested();
            using var stream = thumb.AsStreamForRead();
            using var buffer = new MemoryStream((int)thumb.Size);
            stream.CopyTo(buffer);
            cancellation.ThrowIfCancellationRequested();
            try { return new(ThumbnailRaster.Decode(buffer.ToArray(), target, cancellation), info, ThumbnailOutcome.Available, audioFailed); }
            catch (OperationCanceledException) { throw; }
            catch { return new(null, info, ThumbnailOutcome.InvalidOrOversized, audioFailed); }
        }
        catch (Exception ex) { return new(null, info, ClassifyPreviewFailure(ex), audioFailed); }
    }

    // ---------- 오디오 타일 정보 (A270) ----------

    /// <summary>
    /// 워커 스레드: 오디오 셸 속성 4종을 읽어 타일 정보 2줄을 만든다 (A270) —
    /// ExplorerPane.FetchDurationTicks(A6)와 같은 RetrievePropertiesAsync 관용구이고 키만
    /// System.Media.Duration + System.Audio.* 3종이다. 표기 = "3:45 · 320 kbps" / "44.1 kHz · 2ch",
    /// 값이 없는 조각은 빼고(속성 핸들러가 없는 컨테이너·손상 파일) 남는 조각이 없으면 null =
    /// 표기 자체를 걸지 않는다(ExplorerPane 상세 줄의 조각 생략 규칙과 같은 폴백).
    /// </summary>
    private static string? FetchAudioInfo(StorageFile file, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var props = ShellFetch.WaitOrThrow(file.Properties.RetrievePropertiesAsync(
            ["System.Media.Duration", "System.Audio.EncodingBitrate",
             "System.Audio.SampleRate", "System.Audio.ChannelCount"]), cancellation);

        var ticks = props.TryGetValue("System.Media.Duration", out var d) ? (long)PropNumber(d) : 0L;
        var duration = ticks > 0
            ? ExplorerListing.FormatDuration(TimeSpan.FromTicks(ticks))
            : string.Empty;
        // bit/s · Hz · 채널 수 — 셸 속성 핸들러가 없는 컨테이너는 키가 통째로 빠진다(= 0 = 생략).
        var bitrate = props.TryGetValue("System.Audio.EncodingBitrate", out var b) ? PropNumber(b) : 0UL;
        var sampleRate = props.TryGetValue("System.Audio.SampleRate", out var s) ? PropNumber(s) : 0UL;
        var channels = props.TryGetValue("System.Audio.ChannelCount", out var c) ? PropNumber(c) : 0UL;

        // 1kbps 미만·1kHz 미만은 값이 아니라 잡음으로 보고 버린다(0 포함 — 조각 생략).
        var top = JoinFragments(" · ", duration, bitrate >= 1000 ? $"{bitrate / 1000} kbps" : string.Empty);
        var bottom = JoinFragments(" · ",
            sampleRate >= 1000 ? $"{sampleRate / 1000.0:0.#} kHz" : string.Empty,
            channels > 0 ? $"{channels}ch" : string.Empty);
        var info = JoinFragments("\n", top, bottom);
        return info.Length == 0 ? null : info;
    }

    /// <summary>
    /// 셸 속성 값을 부호 없는 정수로 (A270). 속성 핸들러가 주는 실제 형은 키마다 다르고
    /// (Duration = UInt64 100ns 틱, System.Audio.* 3종 = UInt32) 값 없음은 null로 들어오므로
    /// 형 분기 + 그 밖 전부 = 0으로 눕힌다. 0 = "값 없음" = 호출부의 조각 생략.
    /// 인자를 object로 받는 이유: 사전 자체를 넘기면 WinRT 투영 사전의 형 표기(원소 null 허용
    /// 여부 포함)에 서명이 묶인다 — 값만 받으면 기존 조회 관용구(TryGetValue + 형 검사)를
    /// 그대로 두고 형 분기만 한 곳에 모을 수 있다.
    /// </summary>
    private static ulong PropNumber(object? value) => value switch
    {
        ulong u => u,
        uint ui => ui,
        long l when l > 0 => (ulong)l,
        int i when i > 0 => (ulong)i,
        _ => 0UL,
    };

    /// <summary>빈 조각을 건너뛰는 두 조각 잇기 (A270) — 둘 다 비면 빈 문자열.</summary>
    private static string JoinFragments(string separator, string first, string second) =>
        first.Length == 0 ? second
        : second.Length == 0 ? first
        : first + separator + second;

    /// <summary>
    /// 오디오 fallback의 두 번째 행(A270 ①). 확장자와 같은 fit 영역 안에서 별도 공간을
    /// 차지하며, 좁은 폭은 줄마다 말줄임한다. 색상과 두 줄 정보는 기존 규칙을 유지한다.
    /// </summary>
    private TextBlock MakeAudioInfoText(ExplorerListing.Entry entry, string info)
    {
        var text = new TextBlock
        {
            Text = info,
            FontSize = 9,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(2, 2, 2, 0),
            Opacity = 0.9,
            IsHitTestVisible = false,
        };
        if (Branding.ModuleAccent(ModuleIdForFile?.Invoke(entry.Path)) is not null)
            text.Foreground = new SolidColorBrush(Microsoft.UI.Colors.White);
        return text;
    }

    /// <summary>
    /// 앨범아트 위 정보 띠 (A270 ②): 아트 하단에 반투명 검정 띠 + 흰 소형 2줄. 테마 브러시가
    /// 아니라 고정 반투명 검정(FromArgb — MarkdownRenderer의 브러시 관용구)인 이유 = 띠가 아트
    /// 위에 얹히므로 테마색으로는 대비가 보장되지 않는다. 아트와 같은 여백(4)이라 이미지 밖으로
    /// 튀지 않고, 히트 테스트에서 빠지는 것도 정보 표기·배지와 같은 규칙이다.
    /// </summary>
    private static UIElement MakeAudioInfoBand(string info) => new Border
    {
        Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xB0, 0x00, 0x00, 0x00)),
        Margin = new Thickness(4),
        Padding = new Thickness(4, 2, 4, 2),
        CornerRadius = new CornerRadius(0, 0, 4, 4),
        VerticalAlignment = VerticalAlignment.Bottom,
        IsHitTestVisible = false,
        Child = new TextBlock
        {
            Text = info,
            FontSize = 9,
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.White),
        },
    };

    /// <summary>
    /// 항목 우클릭 메뉴 — ExplorerPane.AttachContextMenu와 같은 구성(A94 2차 신설 → 6차 확장).
    /// 순서는 탐색기 관례 근사: 파일 = "Open in new instance"(A24) → 구분선 → Cut·Copy →
    /// 구분선 → Rename·Delete, 폴더 = Cut·Copy·**Paste(대상 = 그 폴더)** → 구분선 → Rename·Delete.
    /// Delete·Cut·Copy 대상은 드래그와 같은 규칙 — 그 타일이 선택에 포함돼 있으면 선택 전부,
    /// 아니면 그 타일 하나(PathsFor).
    /// Rename은 플라이아웃이 닫히며 포커스를 되돌린 '뒤'에 진입해야 편집 상자가 곧장 LostFocus
    /// 커밋으로 닫혀 버리지 않는다 — 디스패처로 한 박자 미룬다.
    /// </summary>
    /// <remarks>
    /// A335: 타일이 만들어질 때는 <b>빈 MenuFlyout 하나만</b> 달고 내용은 <b>열릴 때</b> 채운다 —
    /// 좌 리스트(ExplorerPane.AttachContextMenu)와 같은 수리이고 근거도 같다(그 주석이 정본).
    /// 요지: 종전에는 타일마다 메뉴를 통째로 조립해 항목 1개당 XAML 객체가 열 개 남짓 늘었고,
    /// A334 계측판이 그 비용을 <c>clay&gt;fillN 8,539ms</c>(파일 10,000개)로 찍었다.
    /// </remarks>
    /// <remarks>
    /// A345 배치 3: 대상 항목을 인자로 받지 않는다 — <b>열리는 순간</b>에 VmOf로 다시 푼다.
    /// 가상화 뒤에는 이 컨테이너가 다른 파일로 재활용되므로, 부착 시점의 entry를 캡처하면
    /// 옛 파일이 Cut·Delete 대상이 된다(재활용 잔존 사고 중 가장 위험한 갈래).
    /// 부모 행이거나 그새 항목이 풀리지 않으면 Opening 중 동기 취소한다.
    /// 자체 메뉴가 요청을 소비하므로 목록의 빈 공간 메뉴로 넘어가지 않는다.
    /// </remarks>
    private void AttachContextMenu(SelectorItem item)
    {
        var flyout = new MenuFlyout();
        flyout.Opening += (_, _) =>
        {
            if (VmOf(item) is { } vm) BuildTileContextMenu(flyout, item, vm);
            else
            {
                flyout.Items.Clear();
                flyout.Hide();
            }
        };
        item.ContextFlyout = flyout;
    }

    /// <summary>
    /// 빈 영역 우클릭 메뉴 (A94 6차 → A189에서 New file 추가): New folder / New file / Paste /
    /// Refresh — 전부 기존 경로 재사용이다(Ctrl+Shift+N의 CreateFolderThenRenameAsync와 그 파일
    /// 판본 CreateFileThenRenameAsync = 생성 후 이름 편집 진입까지 · 현재 폴더 붙여넣기 ·
    /// 단일 원본 경유 재스캔 RefreshViaShell). 이 뷰는 표면이 하나라 메뉴도 한 벌이다.
    /// 활성 판정은 메뉴가 열릴 때: 아직 폴더가 정해지지 않았으면 전부 비활성, Paste는 클립보드에
    /// 파일 항목이 있을 때만(판정 실패 시 활성 — CanPasteFromClipboard 주석).
    /// </summary>
    private MenuFlyout MakeSurfaceMenu()
    {
        var newFolder = new MenuFlyoutItem
        {
            Text = "New folder",
            Icon = new FontIcon { Glyph = "\uE8F4" }, // NewFolder
        };
        newFolder.Click += async (_, _) => await CreateFolderThenRenameAsync();

        // A189: New file - New folder 옆, 같은 흐름(생성 후 이름변경 편집 진입)의 파일 판본.
        var newFile = new MenuFlyoutItem
        {
            Text = "New file",
            Icon = new FontIcon { Glyph = "\uE7C3" }, // 문서(파일) — 탐색기 파일 타일과 같은 글리프
        };
        newFile.Click += async (_, _) => await CreateFileThenRenameAsync();

        var paste = new MenuFlyoutItem
        {
            Text = "Paste",
            Icon = new FontIcon { Glyph = "\uE77F" }, // Paste
        };
        paste.Click += async (_, _) => await PasteIntoAsync(CurrentFolder ?? string.Empty);

        var refresh = new MenuFlyoutItem
        {
            Text = "Refresh",
            Icon = new FontIcon { Glyph = "\uE72C" }, // Refresh
        };
        refresh.Click += (_, _) => RefreshViaShell();

        var flyout = new MenuFlyout();
        flyout.Items.Add(newFolder);
        flyout.Items.Add(newFile);
        flyout.Items.Add(paste);
        flyout.Items.Add(refresh);
        flyout.Items.Add(new MenuFlyoutSeparator());
        MenuFlyoutItem? uncheckAll = null;
        flyout.Opening += (_, _) =>
        {
            if (uncheckAll is not null) flyout.Items.Remove(uncheckAll);
            uncheckAll = MakeUncheckAllMenuItem();
            flyout.Items.Add(uncheckAll);
            var ready = CurrentFolder is { Length: > 0 };
            newFolder.IsEnabled = ready;
            newFile.IsEnabled = ready; // A189: 새 폴더와 같은 판정(폴더 확정 전 비활성)
            paste.IsEnabled = ready && ExplorerFileOps.CanPasteFromClipboard();
            refresh.IsEnabled = ready;
        };
        return flyout;
    }

    // ---------- 입력 ----------

    /// <summary>
    /// 원시 눌림(PointerPressed) 쌍 = 더블클릭 최후 폴백 (A131 — 배선 근거는 생성자 주석).
    /// 왼쪽 눌림 "전이"만 태운다(A112 XButton1 판정과 같은 관용구 — 다른 버튼이 눌린 채 겹쳐 온
    /// 눌림은 전이 종류가 달라 걸리지 않는다). Ctrl 눌림은 다중 선택 토글 제스처라 쌍에서
    /// 제외한다(Shift는 제외하지 않는다 — Shift+더블클릭 = 새 창(A24)은 Activate가 해석한다).
    /// 정상 환경에서는 기존 두 판정과 같은 제스처에서 겹쳐 발화하지만 Activate의 _lastActivation
    /// 억제(A85)가 1회로 누른다 — 두 번째 눌림 시점 발화는 탐색기 관례(WM_LBUTTONDBLCLK)와 같다.
    /// 빈 영역 눌림은 의도만 보관하고 실제 놓기에서 선택·포커스를 정착한다.
    /// 구독이 LayoutRoot로 올라간 근거·고아 갈래 설명은 생성자와 본문 주석 참고.
    /// </summary>
    private void OnSurfacePointerPressed(object sender, PointerRoutedEventArgs e)
    {
        CancelBackgroundFocus();
        ++_surfaceFocusRevision;
        if (IsToolSource(e.OriginalSource)) return;
        if (IsParentTileSource(e.OriginalSource))
        {
            _lastClick = null;
            _lastPress = null;
            return;
        }
        if (IsInCheckBox(e.OriginalSource))
        {
            _lastClick = null;
            _lastPress = null;
            return;
        }
        if (e.GetCurrentPoint(ActiveItems).Properties.PointerUpdateKind
            != Microsoft.UI.Input.PointerUpdateKind.LeftButtonPressed) return;
        if (IsPresentationTextInput(e.OriginalSource)) return;
        if (EntryFromSource(e.OriginalSource) is not { } entry)
        {
            _lastClick = null;
            _lastPress = null;
            if (!IsExplorerBackground(e.OriginalSource) || _restoringSelection || !IsVisibleSurface()) return;
            // 편집 중 빈 곳을 누르면 기존 포커스 상실 계약만 수행하고 기본 선택은 끼어들지 않는다.
            if (ExplorerRenameBox.IsEditing) ActiveItems.Focus(FocusState.Pointer);
            else ArmBackgroundPress(e.Pointer.PointerId);
            return;
        }
        if (ExplorerFileOps.IsCtrlDown())
        {
            _lastPress = null; // Ctrl 토글 선택 — 진행 중이던 쌍 판정을 끊는다
            return;
        }
        var now = DateTime.UtcNow;
        var isPair = _lastPress is { } last && last.Path == entry.Path &&
                     (now - last.At).TotalMilliseconds < DoubleClickMs;
        _lastPress = isPair ? null : (entry.Path, now);
        if (isPair) Activate(entry);
    }

    /// <summary>눌림의 원본 요소에서 타일 컨테이너를 찾아 항목을 푼다 — 조상 상향 탐색
    /// (깊이 상한 64 = HotkeySupport.MaxAncestorDepth와 같은 방어). 컨테이너에서 뷰모델을 꺼내는
    /// 것은 VmOf 하나를 지난다(A345 배치 3 — Content가 뷰모델이다). 반환은 종전대로 Entry다.</summary>
    private static ExplorerListing.Entry? EntryFromSource(object source)
    {
        var node = source as DependencyObject;
        for (var depth = 0; node is not null && depth < 64; depth++)
        {
            if (node is SelectorItem container) return VmOf(container)?.Entry;
            node = VisualTreeHelper.GetParent(node);
        }
        return null;
    }

    /// <summary>
    /// 클릭 2회(500ms 내 같은 항목) = 더블클릭 — ExplorerPane.OnItemClick과 같은 판정.
    /// ※ A85: 실기기 입력 스택은 더블클릭의 두 번째 클릭을 더블탭 제스처로 소비해 두 번째
    /// ItemClick이 안 올 수 있다 — 그 경우는 OnItemDoubleTapped가 받는다. 이 판정은
    /// ItemClick이 2회 오는 환경(키보드 Enter 연타 포함)의 보조 경로로 유지한다.
    /// </summary>
    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (VmOf(e.ClickedItem) is not { } vm) return; // A345 배치 3 — ClickedItem은 이제 뷰모델이다

        var now = DateTime.UtcNow;
        var isDouble = _lastClick is { } last && last.Path == vm.Path &&
                       (now - last.At).TotalMilliseconds < DoubleClickMs;
        _lastClick = (vm.Path, now);
        if (!isDouble) return;

        _lastClick = null;
        Activate(vm.Entry);
    }

    /// <summary>
    /// 컨테이너 DoubleTapped = 더블클릭 열기 (A85). 실기기에서는 두 번째 클릭이 더블탭 제스처로
    /// 소비되어 두 번째 ItemClick이 오지 않아, 클릭 쌍 판정(OnItemClick)만으로는 열기가 조용히
    /// 무시됐다(압축 모듈 내부 리스트는 처음부터 DoubleTapped라 이 증상이 없었다 — 같은 배선).
    /// </summary>
    private void OnItemDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (IsInCheckBox(e.OriginalSource) || IsPresentationTextInput(e.OriginalSource)) return;
        if (sender is not SelectorItem item || !IsVisibleSurface()) return;
        if (item.Content is ExplorerParentTile)
        {
            if (!ReferenceEquals(ActiveItems.ContainerFromItem(_parentTile), item)) return;
            e.Handled = true;
            _lastClick = null;
            _lastPress = null;
            OnParentFolderClick(sender, e);
            return;
        }
        if (VmOf(item) is not { } vm || !ReferenceEquals(ActiveItems.ContainerFromItem(vm), item)) return;
        e.Handled = true;
        _lastClick = null; // 이 제스처를 이룬 클릭 기록이 다음 클릭 쌍 판정에 섞이지 않게
        Activate(vm.Entry);
    }

    /// <summary>
    /// 더블클릭 열기 공통 종착점 (A85): 폴더 = 좌 리스트 항해(FolderActivated), 파일 = 열기
    /// (Shift = 새 창, A24). ItemClick 쌍과 DoubleTapped가 같은 제스처에서 둘 다 발화하는
    /// 환경이 있어, 같은 경로의 연속 발화를 판정 창(DoubleClickMs) 안에서 1회로 누른다 —
    /// A24 "항상 새 창" 설정에서 창이 두 개 뜨는 이중 열기 방지.
    /// A94 6차: 활성화한 타일이 **다중 선택에 포함돼 있으면** 선택된 파일 전부를 연다(폴더 제외 —
    /// 선택에 파일이 하나도 없으면 종전대로 그 타일 하나. Enter 규칙과 같다).
    /// </summary>
    private void Activate(ExplorerListing.Entry entry)
    {
        var now = DateTime.UtcNow;
        if (_lastActivation is { } last && last.Path == entry.Path &&
            (now - last.At).TotalMilliseconds < DoubleClickMs)
            return;
        _lastActivation = (entry.Path, now);

        var shift = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(Windows.System.VirtualKey.Shift)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        // A416: 좌 리스트와 같은 체크 우선 일괄 열기. 집합 밖 타일은 그 타일만 연다.
        if (WorkingPaths() is { Count: > 1 } working &&
            working.Contains(entry.Path, StringComparer.OrdinalIgnoreCase) &&
            OpenFiles(WorkingFilePaths(), shift))
            return;

        if (entry.IsFolder)
        {
            FolderActivated?.Invoke(entry.Path);
            return;
        }

        if (shift) FileActivatedNewWindow?.Invoke(entry.Path);
        else FileActivated?.Invoke(entry.Path);
    }

    // ---------- 드래그 앤 드랍 (A94 1차, v0.124.0 — A93의 무동작 소비를 실동작으로 전환) ----------

    /// <summary>
    /// 중앙(탐색기) 빈 영역·파일 타일 위 드래그 = 현재 폴더로 이동/복사(같은 볼륨 이동/다른 볼륨
    /// 복사·Ctrl 복사 강제·Shift 이동 강제 — ExplorerFileOps.DecideOperation). 폴더 타일 위는
    /// 타일 자체 핸들러(AttachDragDrop)가 먼저 Handled로 받는다. 목록이 아직 없으면(폴더 미정)
    /// None으로 소비만 — 어느 쪽이든 Handled라 창 전체 "열기" 폴백(OnWindowDrop)에 안 넘어간다.
    /// </summary>
    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (IsToolSource(e.OriginalSource) || IsParentTileDrop(e))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            e.Handled = true;
            return;
        }
        ExplorerFileOps.HandleTargetDragOver(e, CurrentFolder);
    }

    /// <summary>빈 영역·파일 타일 위 드랍 — 대상 = 현재 폴더.</summary>
    private void OnDrop(object sender, DragEventArgs e)
    {
        if (IsToolSource(e.OriginalSource) || IsParentTileDrop(e))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            e.Handled = true;
            return;
        }
        if (CurrentFolder is { Length: > 0 } folder) HandleDrop(e, folder);
        else e.Handled = true; // 폴더 미정 — A93 때처럼 소비만
    }

    /// <summary>
    /// 드랍 실행(A94): 조작은 워커에서 비동기, 완료 후 FolderActivated로 현재 폴더를 다시 항해 —
    /// 폴더 상태의 단일 원본인 좌 리스트(ExplorerPane)를 셸이 항해시키고 결과가 ViewChanged로
    /// 돌아와 이 그리드까지 갱신된다(A93 경로 그대로 — 5차의 폴더 감시가 같은 변경을 또 봐도
    /// 디바운스가 흡수하므로 명시 재스캔은 유지한다).
    /// </summary>
    private async void HandleDrop(DragEventArgs e, string targetFolder)
    {
        e.Handled = true; // 창 수준 라우팅과의 이중 처리 방지 (await 전에 동기로 지정해야 유효)
        var operation = ExplorerFileOps.DecideOperation(e, targetFolder);
        if (operation == DataPackageOperation.None ||
            !e.DataView.Contains(StandardDataFormats.StorageItems))
            return;
        e.AcceptedOperation = operation; // 소스(OS 탐색기 등)에 확정 동작을 알린다

        // A94 3차 — 충돌 대화상자·진행 문구용 UI 문맥(조작 시작 시점 캡처). 4차 — 접근 거부 안내도 같은 문맥.
        var ui = MakeOpUi();
        var move = operation == DataPackageOperation.Move;
        var result = await ExplorerFileOps.TransferDroppedAsync(e.DataView, targetFolder, move, ui);
        FolderActivated?.Invoke(CurrentFolder is { Length: > 0 } current ? current : targetFolder);
        await ExplorerFileOps.ReportAsync(result.Notice(move), result.Denied, ui);
    }

    // ---------- 조작 실패 안내 (A94 — A92류 일시 문구) ----------
    // Storyboard 페이드는 CI(컴파일 전용)로 검증할 수 없고 실패 시 상태가 남을 수 있어(A92 선례)
    // A90 강조와 같은 타이머 + Visibility 두 단계로만 구현 — 최악의 실패도 "문구가 안 보인다".

    private static readonly TimeSpan NoticeHoldFor = TimeSpan.FromSeconds(2.5); // A92 표시 시간과 동일

    private DispatcherTimer? _noticeTimer;

    private void ShowNotice(string text)
    {
        NoticeText.Text = text;
        NoticeText.Visibility = Visibility.Visible;
        if (_noticeTimer is null)
        {
            var timer = new DispatcherTimer { Interval = NoticeHoldFor };
            timer.Tick += (_, _) =>
            {
                timer.Stop(); // 반복 타이머 — Tick에서 반드시 멈춘다(A92 관용구)
                NoticeText.Visibility = Visibility.Collapsed;
            };
            _noticeTimer = timer;
        }
        _noticeTimer.Stop(); // 연속 실패 시 표시 시간 되감기
        _noticeTimer.Start();
    }
}
