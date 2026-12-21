using KOTU.Core.Contracts;

namespace KOTU.Core.Routing;

/// <summary>Snapshot-only base information and the shared fail-closed gate for automatic rich information.</summary>
public static class BrowseInfo
{
    // Entry.Attributes defaults to zero when the producer has no confirmed metadata.
    public static bool AttributesKnown(FileAttributes attributes) => attributes != 0;
    public static bool CanReadContent(ExplorerListing.Entry entry) =>
        !entry.IsFolder && !entry.IsPlaceholder && CloudFileAccess.IsLocalFile(entry.Attributes);

    /// <summary>열린 파일의 기본 행. 선택 조회는 스냅샷의 기본 행을 쓰므로 이 파일 조회를 생략한다.</summary>
    public static List<ContentInfoItem> OpenedFileRows(string path)
    {
        var rows = new List<ContentInfoItem> { new("File", Path.GetFileName(path)) };
        try
        {
            var info = new FileInfo(path);
            rows.Add(new ContentInfoItem("Size", ExplorerListing.FormatSize(info.Length)));
            rows.Add(new ContentInfoItem("Modified", $"{info.LastWriteTime:yyyy-MM-dd HH:mm}"));
        }
        catch { /* 열린 파일의 기본 행은 읽을 수 있는 값까지만 표시한다. */ }
        return rows;
    }

    public static IReadOnlyList<ContentInfoItem> BasicRows(ExplorerListing.Entry entry)
    {
        var known = AttributesKnown(entry.Attributes);
        var cloud = entry.IsPlaceholder || (known && ExplorerListing.IsCloudPlaceholder(entry.Attributes));
        var type = entry.IsFolder ? "Folder" : System.IO.Path.GetExtension(entry.Name) is { Length: > 0 } ext
            ? ext.ToUpperInvariant() + " file" : "File";
        return
        [
            new("Name", entry.Name),
            new("Full path", entry.Path),
            new("Type", type),
            new("Created", Date(entry.Created)),
            new("Modified", Date(entry.Modified)),
            new("Size", entry.IsFolder ? "Not calculated in this panel" : entry.Size < 0 ? "Unavailable" :
                $"{entry.Size:N0} bytes ({ExplorerListing.FormatSize(entry.Size)})"),
            new("Attributes", known ? entry.Attributes.ToString() : "Unknown"),
            new("Availability", cloud ? "Online-only / recall required" : !known ? "Unknown" : "Local (attributes confirmed)"),
        ];
    }

    private static string Date(DateTime value) => value == default ? "Unavailable" : value.ToString("yyyy-MM-dd HH:mm:ss");

    /// <summary>Rechecks attributes on the worker. Unknown, cloud, directory or failed metadata never reach richReader.</summary>
    public static IReadOnlyList<ContentInfoItem> BuildVerified(ExplorerListing.Entry entry,
        Func<string, FileAttributes> readAttributes, Func<string, IReadOnlyList<ContentInfoItem>> richReader,
        Func<ExplorerListing.Entry, IReadOnlyList<ContentInfoItem>> safeRows, CancellationToken cancellation = default) =>
        BuildVerified(entry, readAttributes, (path, _) => richReader(path), safeRows, cancellation);

    /// <summary>셸 대기 뒤의 새 원본 요청마다 재확인한다. 한 번 차단되면 같은 요청의 폴백도 허용하지 않는다.</summary>
    public static IReadOnlyList<ContentInfoItem> BuildVerified(ExplorerListing.Entry entry,
        Func<string, FileAttributes> readAttributes, Func<string, Func<bool>, IReadOnlyList<ContentInfoItem>> richReader,
        Func<ExplorerListing.Entry, IReadOnlyList<ContentInfoItem>> safeRows, CancellationToken cancellation = default)
    {
        var verified = entry;
        bool Recheck()
        {
            cancellation.ThrowIfCancellationRequested();
            if (!CanReadContent(verified)) return false;
            FileAttributes current;
            try { current = readAttributes(entry.Path); }
            catch (OperationCanceledException) { throw; }
            catch { current = 0; }
            cancellation.ThrowIfCancellationRequested();
            if (verified.Attributes != current) verified = verified with { Attributes = current };
            return CanReadContent(verified);
        }
        if (!Recheck()) return safeRows(verified);
        IReadOnlyList<ContentInfoItem> rich;
        try { rich = richReader(entry.Path, Recheck); }
        catch (OperationCanceledException) { throw; }
        catch { cancellation.ThrowIfCancellationRequested(); return safeRows(verified); }
        cancellation.ThrowIfCancellationRequested();
        return CanReadContent(verified) ? MergeRich(verified, rich) : safeRows(verified);
    }

    /// <summary>Module builders retain their complete section; the shell replaces only their old basic prefix.</summary>
    public static IReadOnlyList<ContentInfoItem> MergeRich(ExplorerListing.Entry entry, IReadOnlyList<ContentInfoItem> rich)
    {
        var rows = new List<ContentInfoItem>(BasicRows(entry));
        var inModule = false;
        foreach (var row in rich)
        {
            if (row.IsSeparator) inModule = true;
            // Image Dimensions precedes its first separator. Remove only the known basic labels.
            if (!inModule && row.Label is "File" or "Size" or "Modified" or "Folder") continue;
            rows.Add(row);
        }
        return rows;
    }
}
