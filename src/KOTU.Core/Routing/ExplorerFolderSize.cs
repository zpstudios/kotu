namespace KOTU.Core.Routing;

public enum ExplorerSizeStatus { Complete, Partial, Unavailable }

/// <summary>누락 건수는 파일 또는 통째로 건너뛴 하위 폴더 수다. 그 폴더 안 항목 수는 알 수 없다.</summary>
public sealed record ExplorerSizeIssues(long AccessDenied = 0, long Missing = 0, long ReparsePoint = 0,
    long CloudPlaceholder = 0, long MetadataUnavailable = 0, long Overflow = 0, long Changed = 0)
{
    public long Total => Sum(Sum(Sum(AccessDenied, Missing), Sum(ReparsePoint, CloudPlaceholder)),
        Sum(Sum(MetadataUnavailable, Overflow), Changed));

    internal ExplorerSizeIssues Add(ExplorerSizeIssues other) => new(
        Sum(AccessDenied, other.AccessDenied), Sum(Missing, other.Missing),
        Sum(ReparsePoint, other.ReparsePoint), Sum(CloudPlaceholder, other.CloudPlaceholder),
        Sum(MetadataUnavailable, other.MetadataUnavailable), Sum(Overflow, other.Overflow), Sum(Changed, other.Changed));

    private static long Sum(long a, long b) => a > long.MaxValue - b ? long.MaxValue : a + b;
}

/// <summary>
/// 파일 Length 합계의 계산 시점 스냅샷. 물리 할당 크기나 현재 시점의 확정 하한이 아니다.
/// Complete도 수집 중 파일 변경을 원자적으로 배제하지 못한다. 변경 통지나 Refresh 시 다시 집계한다.
/// </summary>
public sealed record ExplorerFolderSize(long Bytes, ExplorerSizeStatus Status, ExplorerSizeIssues Issues,
    DateTimeOffset StartedUtc, DateTimeOffset CompletedUtc);

public sealed record ExplorerSizedItem(string Path, string Name, bool IsFolder, ExplorerFolderSize Size);

/// <summary>직계 자식 혼합 순위. 조회 불가 항목은 Items에서 제외하고 Total.Issues에 보존한다.</summary>
public sealed record ExplorerLargestItems(string Folder, ExplorerFolderSize Total, IReadOnlyList<ExplorerSizedItem> Items);
