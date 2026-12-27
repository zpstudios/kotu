using KOTU.Core.Threading;

namespace KOTU.Core.Routing;

/// <summary>
/// 자동 미리보기의 원본 접근 전 검사. 파일 속성을 읽으므로 반드시 워커에서 호출한다.
/// 열거 당시의 placeholder 판정은 유지하고, 로컬 항목만 현재 속성을 다시 확인한다.
/// 속성 조회와 실제 열기는 원자적이지 않으므로 그 사이의 상태 변경까지 막지는 못한다.
/// </summary>
public static class CloudFileAccess
{
    // 열거와 요청 직전의 판정이 같아야 한다. 0은 미확인, Directory는 파일 교체 가능성이다.
    public static bool IsLocalFile(FileAttributes attributes) =>
        attributes != 0 && (attributes & FileAttributes.Directory) == 0 &&
        !ExplorerListing.IsCloudPlaceholder(attributes);

    public static bool CanReadContent(string path, bool listedAsPlaceholder, CancellationToken cancellation,
        Func<string, FileAttributes>? readAttributes = null)
    {
        cancellation.ThrowIfCancellationRequested();
        // RecallOnOpen은 디렉터리 열거 전용 비트일 수 있으므로 최신 조회만으로 보호를 낮추지 않는다.
        if (listedAsPlaceholder) return false;

        FileAttributes attributes;
        try
        {
            attributes = (readAttributes ?? File.GetAttributes)(path);
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            // 조회 실패는 원본 읽기 허가가 아니다. 조회 중 취소도 실패 폴백과 구분한다.
            cancellation.ThrowIfCancellationRequested();
            return false;
        }
        cancellation.ThrowIfCancellationRequested();
        return IsLocalFile(attributes);
    }

    /// <summary>로컬임을 확인한 경우에만 읽는다. 읽기 자체의 예외는 호출자가 기존 정책으로 처리한다.</summary>
    public static T? ReadLocal<T>(string path, bool listedAsPlaceholder, CancellationToken cancellation,
        Func<T?> read, Func<string, FileAttributes>? readAttributes = null) where T : class
        => CanReadContent(path, listedAsPlaceholder, cancellation, readAttributes) ? read() : null;

    /// <summary>타일 원본을 읽는 동안 상태가 바뀌면 결과를 버린다. 접근 차단은 실제 빈 파일과 구분한다.</summary>
    public static (bool Verified, T? Value) ReadLocalPreview<T>(string path, bool listedAsPlaceholder,
        CancellationToken cancellation, Func<T?> read, Func<string, FileAttributes>? readAttributes = null) where T : class
    {
        if (!CanReadContent(path, listedAsPlaceholder, cancellation, readAttributes)) return default;
        var value = read();
        return CanReadContent(path, false, cancellation, readAttributes) ? (true, value) : default;
    }

    /// <summary>셸 대기 뒤 권한은 줄어들 수만 있다. 자동 재시도와 이미 차단한 요청은 캐시 전용이다.</summary>
    public static ThumbnailAccessPlan RecheckThumbnail(string path, ThumbnailAccessPlan plan,
        CancellationToken cancellation, Func<string, FileAttributes>? readAttributes = null) =>
        CanReadContent(path, plan.CachedOnly, cancellation, readAttributes) ? plan : new(true, false);

    /// <summary>셸 완료 전 원격으로 전환되면 원본 결과와 오디오 캐시만 버린다. 캐시 전용 그림은 유지한다.</summary>
    public static ThumbnailPublication CompleteThumbnail(string path, ThumbnailAccessPlan plan,
        bool automaticFromLocal, CancellationToken cancellation, Func<string, FileAttributes>? readAttributes = null)
    {
        // 원본 권한이 줄어든 요청은 완료 시에도 되살리지 않는다. 취소된 자동 요청의 완성 픽셀은
        // 기존 가시성·세대 검사에 맡기되 이전 오디오 정보는 재사용하지 않는다.
        if (plan.CachedOnly && (!automaticFromLocal || cancellation.IsCancellationRequested))
            return new(false, true);
        var local = CanReadContent(path, false, cancellation, readAttributes);
        return new(!plan.CachedOnly && !local, !local);
    }
}
