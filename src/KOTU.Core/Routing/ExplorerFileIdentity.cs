namespace KOTU.Core.Routing;

/// <summary>자동 조회 전후의 파일 상태. 속성 조회 실패와 클라우드 전용 파일은 읽기 허가가 아니다.</summary>
public sealed record ExplorerFileIdentity(long Length, DateTime ModifiedUtc, DateTime CreatedUtc, FileAttributes Attributes)
{
    public static ExplorerFileIdentity? ReadLocal(string path, bool placeholder, CancellationToken cancellation)
    {
        if (!CloudFileAccess.CanReadContent(path, placeholder, cancellation)) return null;
        try
        {
            var file = new FileInfo(path);
            file.Refresh();
            cancellation.ThrowIfCancellationRequested();
            if (!file.Exists || file.Attributes == 0 || ExplorerListing.IsCloudPlaceholder(file.Attributes) ||
                (file.Attributes & FileAttributes.Directory) != 0) return null;
            return new(file.Length, file.LastWriteTimeUtc, file.CreationTimeUtc, file.Attributes);
        }
        catch (OperationCanceledException) { throw; }
        catch { cancellation.ThrowIfCancellationRequested(); return null; }
    }

    public bool Matches(ExplorerListing.Entry entry) => !entry.IsFolder && !entry.IsPlaceholder &&
        entry.Attributes != 0 && Length == entry.Size && ModifiedUtc == entry.Modified.ToUniversalTime() &&
        CreatedUtc == entry.Created.ToUniversalTime() && Attributes == entry.Attributes;
}
