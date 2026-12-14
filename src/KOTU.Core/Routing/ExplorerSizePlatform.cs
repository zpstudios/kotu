namespace KOTU.Core.Routing;

/// <summary>셸이 제공하는 읽기 전용 파일시스템 정보와 사용자별 캐시 보호. 모두 용량 워커 전용이다.</summary>
public interface IExplorerSizePlatform
{
    ExplorerSizeIdentity? Identify(string path, bool directory);
    ExplorerSizeCursor? Query(string root);
    IReadOnlyList<ExplorerSizeChange>? ReadChanges(string root, ExplorerSizeCursor previous, ExplorerSizeCursor current,
        CancellationToken cancellation);
    byte[]? Protect(byte[] data);
    byte[]? Unprotect(byte[] data);
}

public readonly record struct ExplorerSizeIdentity(uint Volume, ulong Id, long Length, bool MultipleLinks);
public readonly record struct ExplorerSizeCursor(ulong JournalId, long Next, long First);
public readonly record struct ExplorerSizeChange(ulong Id, ulong Parent, bool DataOnly);

/// <summary>가장 최근에 끝난 요청의 재사용 범위. 파일명·경로는 남기지 않는다.</summary>
public sealed record ExplorerSizeReuse(string Mode, int ReusedFolders, int EnumeratedFolders, int LengthReads,
    bool Saved);
