using Windows.Data.Pdf;
using Windows.Storage;
using KOTU.Core.Contracts;
using KOTU.Core.IO; // A353: 쓰기 잠금을 가진 파일도 읽는 공유 열기(SharedRead)
using KOTU.Core.Routing;
using KOTU.DocumentModel;

namespace KOTU.Module.Document;

/// <summary>
/// 문서 정보 행(파일 기본 + 갈래별 포맷 정보)의 단일 빌더 (A329) — 우측 정보 패널의 두 경로,
/// 즉 열린 콘텐츠(DocumentView.GetContentInfoAsync)와 셸의 썸네일 선택 조회
/// (SelectionQuickInfo)가 둘 다 이 하나를 재사용한다(두 경로 표시 불일치 금지 — A200 확정 원칙).
/// 형틀 = A327의 AudioQuickInfo / A328의 VideoQuickInfo(그 형틀은 다시 ImageQuickInfo).
/// 종전 실태: <b>열림 축은 아무것도 없었고</b>(DocumentView가 IContentInfoProvider를 구현하지
/// 않아 셸 폴백 4행 — File·Size·Modified·Folder뿐), 선택 축만 조각 한 행(PDF = Pages /
/// 텍스트 = Encoding)을 붙였다 — 이 클래스가 그 불일치를 없앤다.
/// <b>갈래는 둘</b>(A214가 Fit을 PDF/텍스트로 가른 것과 같은 경계):
///  · <b>PDF</b> — 포맷(ISO 32000 문서 정보 사전 + 구조)이 정의하는 속성을 셸 속성 키로 전부
///    나열한다. 값이 없어도 라벨 행을 남긴다(부록 B 98 ①).
///  · <b>텍스트·마크다운·HTML</b> — 포맷이 정의하는 속성이 <b>없다</b>. 라벨을 지어내지 않고
///    (부록 B 98의 역방향 주의 · A329 등재문 명시), <b>우리가 실제로 계산하는 값</b>만 낸다:
///    인코딩(ReadTextSmart 판정) · 줄바꿈 스타일 · 줄 수 · 글자 수.
/// 사양: 어떤 실패에도 라벨은 나온다(일괄 조회가 던지면 키별 개별 조회로 폴백하고, 그래도
/// 전부 실패면 라벨만 — A239 규칙 승계). 값 없음 = 빈칸(대시 금지).
/// ⚠️ A270의 타일·트레이 축은 무접촉이다(좁은 타일은 "값 없는 조각 생략"이 계속 옳다 —
/// 부록 B 98 ⑥). 탐색기 상세 줄(A155·A199)도 종전 그대로 <see cref="TryGetEncodingName"/>만 쓴다.
/// 동기 메서드 — 호출자가 전용 워커에서 돌린다(A42: WinRT 비동기를 동기 대기해도
/// UI 교착이 없는 스레드). UI 스레드 호출 금지.
/// </summary>
public static class DocumentQuickInfo
{
    /// <summary>
    /// 판정에 읽는 앞부분 상한. BOM은 3바이트면 충분하고, BOM 없는 UTF-8/CP949 구별도
    /// 비ASCII가 나오는 첫 지점에서 판가름 나므로 64KB면 실용적으로 넉넉하다
    /// (앞 64KB가 전부 ASCII인 파일은 UTF-8로 분류된다 — ReadTextSmart의 결론과 같은 방향).
    /// </summary>
    private const int DetectBytes = 64 * 1024;

    /// <summary>열림 축(DocumentView)이 이미 아는 값으로 채우는 행의 라벨 — 오타 방지용 상수.</summary>
    public const string PageCountLabel = "Pages";

    /// <summary>
    /// PDF 조회 키 전부 — 표시 순서와 같다(BuildPdfRowsFrom이 이 순서를 따른다).
    /// 선정 기준 = <b>PDF 포맷이 정의하는 값</b>(문서 정보 사전 Title·Author·Subject·Keywords·
    /// Producer·CreationDate·ModDate + 구조값 페이지 수·버전)을 셸 속성 핸들러가 노출하는 키.
    /// A327이 세우고 A328이 승계한 제외 기준을 그대로 따른다: 식별자 값 키
    /// (System.Document.DocumentID·ClientID) · 셸·서비스 합성 키 · 포맷 정의값이 아닌 것
    /// (System.Document.WordCount/CharacterCount/LineCount/ParagraphCount·Manager·Division·
    /// Company·LastAuthor·RevisionNumber·TotalEditingTime·Template — 전부 오피스 요약 정보
    /// 계열이지 PDF가 정의하는 속성이 아니다) · 사람이 읽을 값이 아닌 비트마스크
    /// (System.Document.Security) · System.GPS.*(부록 B 69 개인정보 예외).
    /// </summary>
    private static readonly string[] PdfPropertyKeys =
    [
        // 문서 정보 사전 절 (PDF Info dictionary — 공용 System.* 키로 노출된다)
        "System.Title", "System.Author", "System.Subject", "System.Keywords", "System.Comment",
        "System.ApplicationName",
        "System.Document.DateCreated", "System.Document.DateSaved",
        // 구조 절
        "System.Document.PageCount", "System.Document.Version",
    ];

    /// <summary>
    /// 정보 패널 행 전체: File·Size·Modified + (구분 행) + 갈래별 절.
    /// pdfPageCount = 열림 축이 이미 아는 페이지 수(PdfPane.PrintPageCount, 0 = 모름) —
    /// 셸 속성 키가 값을 못 줄 때 <b>빈칸 행을 채우는 데만</b> 쓴다(행 집합은 불변이라 선택 축과
    /// 항목·순서가 어긋나지 않는다 — A328 FillFromPlayer와 같은 장치).
    /// 파일 크기·날짜 실패는 그 행만 생략하고, 속성 조회·본문 읽기가 어떤 식으로 실패해도
    /// 키 라벨은 전부 나열한다(값만 빈칸).
    /// </summary>
    public static IReadOnlyList<ContentInfoItem> BuildRows(string path, int pdfPageCount = 0, Func<bool>? recheck = null)
    {
        // 선택·예열은 기본 행을 이미 확보했다. 셸 대기 이후에는 새 원본 요청 직전에 다시 확인한다.
        var rows = recheck is null ? BrowseInfo.OpenedFileRows(path) : new List<ContentInfoItem>();

        rows.Add(ContentInfoItem.Separator); // 파일 정보 / 문서 정보 그룹 구분 (A150 관례)
        if (OfficeTextReader.Supports(path))
        {
            rows.AddRange(OfficePreviewRows(path));
            return rows;
        }
        rows.AddRange(IsPdfPath(path)
            ? BuildPdfRowsFrom(RetrieveProperties(path, recheck), path, pdfPageCount, recheck)
            : BuildTextRowsFrom(recheck?.Invoke() == false ? null : ReadTextStats(path)));
        return rows;
    }

    /// <summary>
    /// 속성 행 전부를 라벨만(값 전부 빈칸) 나열한다 — 조회 자체가 성립하지 않는 갈래
    /// (placeholder = A175 하이드레이션 금지 — 조회 0회 유지)용. 셸(SelectionQuickInfo)이 쓴다.
    /// 갈래 판정은 확장자만 보므로 파일을 건드리지 않는다.
    /// </summary>
    public static List<ContentInfoItem> BlankPropertyRows(string path) =>
        OfficeTextReader.Supports(path) ? OfficePreviewRows(path) : IsPdfPath(path)
            ? BuildPdfRowsFrom(new Dictionary<string, object?>(), fallbackPath: null, pdfPageCount: 0)
            : BuildTextRowsFrom(null);

    /// <summary>페이지 수 없는 셸 결과는 캐시하지 않는다. PDF 직접 열기는 선택 시에만 허용한다.</summary>
    public static IReadOnlyList<ContentInfoItem>? PdfBatchRows(Func<IReadOnlyList<string>, Dictionary<string, object?>> query)
    {
        var props = query(PdfPropertyKeys);
        if (Number(Get(props, "System.Document.PageCount")) is not > 0) return null;
        return [ContentInfoItem.Separator, .. BuildPdfRowsFrom(props, fallbackPath: null, pdfPageCount: 0)];
    }

    public static IReadOnlyList<ContentInfoItem>? SmallTextRows(string path, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var stream = SharedRead.Open(path);
        var stats = SavedTextStatistics.Read(stream, cancellation: cancellation, maxBytes: BrowseInfoWarmup.TextBytes);
        if (stats?.Lines is null) return null;
        return [ContentInfoItem.Separator, .. BuildTextRowsFrom(stats)];
    }

    private static List<ContentInfoItem> OfficePreviewRows(string path) =>
        [new("Format", Path.GetExtension(path).TrimStart('.').ToUpperInvariant()),
         new("View", Path.GetExtension(path).ToLowerInvariant() switch
         {
             ".hwp" => "Page and text preview",
             ".odp" => "Text preview and supported slide layouts",
             ".ods" or ".odt" => "Text preview and supported charts",
             _ => "Text preview (not original layout)",
         })];

    /// <summary>PDF 갈래 판정 — 라우팅(DocumentModule.Extensions의 .pdf)과 같은 짝.</summary>
    private static bool IsPdfPath(string path) =>
        Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

    // ---------- PDF 갈래 ----------

    /// <summary>
    /// 셸 속성 일괄 조회 — 실패하면 키별 개별 조회로 폴백하고(성공 키만 값), 그래도 전부
    /// 실패하면 빈 사전을 돌려준다(= 라벨만 나열). 파일을 아예 못 여는 경우(삭제 경합·잠김·
    /// 손상·암호)도 같은 자리로 떨어진다 — 조용히 빈 값이지 예외를 밖으로 던지지 않는다.
    /// </summary>
    private static Dictionary<string, object?> RetrieveProperties(string path, Func<bool>? recheck)
    {
        StorageFile file;
        try
        {
            file = StorageFile.GetFileFromPathAsync(path).AsTask().GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (recheck is not null) { throw; }
        catch
        {
            return new Dictionary<string, object?>(); // 파일 자체를 못 열었다 — 라벨만 나열
        }

        if (recheck?.Invoke() == false) return [];
        try
        {
            // 결과는 자체 사전으로 옮겨 담는다 — WinRT 투영 사전을 그대로 돌려주면 서명이
            // 투영 형 표기에 묶인다(VideoQuickInfo와 같은 이유).
            var collected = new Dictionary<string, object?>();
            var props = file.Properties.RetrievePropertiesAsync(PdfPropertyKeys)
                .AsTask().GetAwaiter().GetResult();
            foreach (var pair in props) collected[pair.Key] = pair.Value;
            return collected;
        }
        catch (OperationCanceledException) when (recheck is not null) { throw; }
        catch
        {
            return QueryKeysIndividually(file, recheck); // 키 하나가 통째로 조회를 깨는 문서 대비
        }
    }

    /// <summary>
    /// 키별 개별 조회 폴백(A239 ① 관용구) — 일괄 조회가 통째로 던질 때 어느 키가 막혔는지
    /// 갈라낸다(성공 키만 수집·실패 키는 빈칸 행으로 남는다). 키당 1회씩이지만 전용 워커에서만
    /// 돌므로(클래스 계약) UI 체감 비용은 없다.
    /// </summary>
    private static Dictionary<string, object?> QueryKeysIndividually(StorageFile file, Func<bool>? recheck)
    {
        var collected = new Dictionary<string, object?>();
        foreach (var key in PdfPropertyKeys)
        {
            if (recheck?.Invoke() == false) break;
            try
            {
                var one = file.Properties.RetrievePropertiesAsync(new[] { key })
                    .AsTask().GetAwaiter().GetResult();
                foreach (var pair in one) collected[pair.Key] = pair.Value;
            }
            catch (OperationCanceledException) when (recheck is not null) { throw; }
            catch
            {
                // 이 키는 못 묻는다 — 그 행만 빈칸으로 남는다.
            }
        }
        return collected;
    }

    /// <summary>
    /// PDF 표시 행 조립 — 조회 결과(부분·빈 사전 포함)에서 키 전부를 고정 순서로 만든다.
    /// 절 구분 행은 문서 정보 사전 절 / 구조 절 사이에 하나(AudioQuickInfo의 2절 구분과 같은 꼴).
    /// fallbackPath = 페이지 수 최후 폴백으로 문서를 열어도 되는 경로(null이면 열지 않는다 —
    /// placeholder 축은 조회 0회가 계약이다).
    /// </summary>
    private static List<ContentInfoItem> BuildPdfRowsFrom(
        Dictionary<string, object?> props, string? fallbackPath, int pdfPageCount, Func<bool>? recheck = null)
    {
        var rows = new List<ContentInfoItem>();
        void Row(string label, string? value) =>
            rows.Add(new ContentInfoItem(label, value ?? string.Empty)); // 빈칸 행 = 라벨만(값 없음)

        Row("Title", TextOf(Get(props, "System.Title")));
        Row("Author", TextOf(Get(props, "System.Author")));
        Row("Subject", TextOf(Get(props, "System.Subject")));
        Row("Keywords", TextOf(Get(props, "System.Keywords")));
        Row("Comment", TextOf(Get(props, "System.Comment")));
        // PDF의 Producer(파일을 실제로 써 낸 응용) = 속성 시스템의 "파일을 만든 응용 이름".
        Row("Producer", TextOf(Get(props, "System.ApplicationName")));
        Row("Created", DateText(Get(props, "System.Document.DateCreated")));
        // 파일 기본 절의 Modified(디스크 수정 시각)와 뜻이 다르다 — 문서가 스스로 적어 둔 값이다.
        Row("Saved", DateText(Get(props, "System.Document.DateSaved")));

        rows.Add(ContentInfoItem.Separator); // 문서 정보 사전 절 / 구조 절 구분

        Row(PageCountLabel, PageCountText(props, fallbackPath, pdfPageCount, recheck));
        Row("PDF version", TextOf(Get(props, "System.Document.Version")));
        return rows;
    }

    /// <summary>
    /// 페이지 수 — ① 셸 속성 키 ② 열림 축이 넘긴 값(PdfPane이 이미 연 문서의 PageCount)
    /// ③ 최후로 문서를 직접 열어 읽는다(선택 축의 종전 동작 보존 — SelectionQuickInfo가
    /// 조각 한 행으로 내던 값이 바로 이것이다. 암호 PDF 등 실패는 빈칸).
    /// </summary>
    private static string? PageCountText(
        Dictionary<string, object?> props, string? fallbackPath, int pdfPageCount, Func<bool>? recheck)
    {
        if (Number(Get(props, "System.Document.PageCount")) is { } pages && pages > 0)
            return $"{pages}";
        if (pdfPageCount > 0) return $"{pdfPageCount}";
        if (fallbackPath is null || recheck?.Invoke() == false) return null;
        try
        {
            var file = StorageFile.GetFileFromPathAsync(fallbackPath).AsTask().GetAwaiter().GetResult();
            if (recheck?.Invoke() == false) return null;
            var doc = PdfDocument.LoadFromFileAsync(file).AsTask().GetAwaiter().GetResult();
            return doc.PageCount > 0 ? $"{doc.PageCount}" : null;
        }
        catch (OperationCanceledException) when (recheck is not null) { throw; }
        catch
        {
            return null; // 암호·손상·삭제 경합 — 빈칸 행
        }
    }

    // ---------- 텍스트·마크다운·HTML 갈래 ----------

    /// <summary>텍스트 표시 행 조립 — 값 없음(읽기 실패·상한 초과)도 라벨 행은 남는다.</summary>
    private static List<ContentInfoItem> BuildTextRowsFrom(SavedTextStatistics.Stats? stats)
    {
        var rows = new List<ContentInfoItem>();
        void Row(string label, string? value) =>
            rows.Add(new ContentInfoItem(label, value ?? string.Empty));

        Row("Encoding", stats?.Encoding);
        Row("Line endings", stats?.NewLine);
        Row("Lines", stats?.Lines is { } lines ? $"{lines:N0}" : null);
        Row("Characters", stats?.Characters is { } chars ? $"{chars:N0}" : null);
        return rows;
    }

    /// <summary>
    /// 인코딩·줄바꿈·줄 수·글자 수를 공통 계산으로 읽는다(상한 4MiB).
    /// 판정 규칙은 ReadTextSmart·<see cref="TryGetEncodingName"/>과 같고, 상한을 넘는 파일은
    /// 기존 정보 패널 정책대로 줄 수·글자 수만 빈칸으로 둔다.
    /// 읽기·디코드 실패는 null(= 라벨만) — 예외를 밖으로 던지지 않는다.
    /// </summary>
    private static SavedTextStatistics.Stats? ReadTextStats(string path)
    {
        try
        {
            using var stream = SharedRead.Open(path);
            return SavedTextStatistics.Read(stream);
        }
        catch { return null; }
    }

    /// <summary>
    /// 인코딩 판정의 짧은 표시 이름 — ReadTextSmart의 TextEncodingKind 다섯 갈래와 1:1이다
    /// ("UTF-8" · "UTF-8 BOM" · "UTF-16 LE" · "UTF-16 BE" · "CP949").
    /// 판정 불가·실패(빈 파일·잠김·삭제 경합 등)는 null = 호출부가 조각을 생략한다.
    /// CP949 분류는 ReadTextSmart처럼 "엄격 UTF-8이 아니다"의 소거법이라 실제 디코드가 없다 —
    /// 코드페이지 제공자 등록(Encoding.RegisterProvider) 없이 동작한다.
    /// </summary>
    public static string? TryGetEncodingName(string path)
    {
        try
        {
            using var stream = SharedRead.Open(path); // A353: 쓰는 중인 파일도 열린다
            if (stream.Length == 0) return null; // 빈 파일 — 판정할 바이트가 없다
            var truncated = stream.Length > DetectBytes;
            var bytes = new byte[(int)Math.Min(stream.Length, DetectBytes)];
            stream.ReadExactly(bytes);
            return SavedTextStatistics.DetectKind(bytes, truncated);
        }
        catch
        {
            return null; // 읽기 실패(잠김·권한·삭제 경합 등) = 조각 생략
        }
    }

    // ---------- 값 변환 헬퍼 (VideoQuickInfo와 같은 규칙) ----------

    private static object? Get(Dictionary<string, object?> props, string key) =>
        props.TryGetValue(key, out var v) ? v : null;

    /// <summary>
    /// 문자열 값 — 셸 속성 핸들러는 같은 뜻의 키를 단일 문자열 또는 문자열 배열
    /// (다중값: Author·Keywords 등)로 준다. 배열은 ", "로 잇고, 빈 값·공백뿐이면 null(빈칸).
    /// </summary>
    private static string? TextOf(object? value)
    {
        var text = value switch
        {
            string s => s,
            IEnumerable<string> many => string.Join(", ", many.Where(x => !string.IsNullOrWhiteSpace(x))),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    /// <summary>날짜 값 → 파일 기본 절의 Modified와 같은 표기. 값 없음·그 밖 형은 null(빈칸).</summary>
    private static string? DateText(object? value) => value switch
    {
        DateTimeOffset offset => $"{offset.LocalDateTime:yyyy-MM-dd HH:mm}",
        DateTime time => $"{time:yyyy-MM-dd HH:mm}",
        _ => null,
    };

    /// <summary>
    /// 정수 값 안전 변환 — 속성 핸들러가 주는 실제 형은 키마다 다르다(PageCount = UInt32).
    /// 값 없음·그 밖 형은 null(빈칸). "0"과 "값 없음"을 구분해야 해서 null 반환으로 둔다.
    /// </summary>
    private static ulong? Number(object? value) => value switch
    {
        ulong u => u,
        uint ui => ui,
        ushort us => us,
        long l when l >= 0 => (ulong)l,
        int i when i >= 0 => (ulong)i,
        double d when d >= 0 => (ulong)d,
        _ => null,
    };
}
