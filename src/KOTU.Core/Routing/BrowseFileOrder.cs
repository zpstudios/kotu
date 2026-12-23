using System.Collections.ObjectModel;

namespace KOTU.Core.Routing;

/// <summary>탐색기 순서를 유지하면서 자동 읽기 금지 경로만 별도로 기억한다.
/// RecallOnOpen은 열거 후 File.GetAttributes에서 사라질 수 있다.</summary>
public sealed class BrowseFileOrder : ReadOnlyCollection<string>
{
    public IReadOnlySet<string>? Restricted { get; }

    private BrowseFileOrder(List<string> paths, HashSet<string>? restricted) : base(paths) =>
        Restricted = restricted;

    public static BrowseFileOrder FromEntries(IReadOnlyList<ExplorerListing.Entry> entries)
    {
        var paths = new List<string>();
        HashSet<string>? restricted = null;
        foreach (var entry in entries)
        {
            if (entry.IsFolder) continue;
            paths.Add(entry.Path);
            if (!BrowseInfo.CanReadContent(entry))
                (restricted ??= new(StringComparer.OrdinalIgnoreCase)).Add(entry.Path);
        }
        return new(paths, restricted);
    }

    // 셸 목록이 없는 경우에도 한 번의 열거로 경로와 열거 당시 속성을 함께 얻는다.
    // 워커에서만 호출한다. 별도 목록을 만들거나 경로별 속성 재검사를 대체하지 않는다.
    public static IEnumerable<string> EnumerateFiles(string folder, Action<string> restrict,
        CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        foreach (var item in new DirectoryInfo(folder).EnumerateFiles())
        {
            cancellation.ThrowIfCancellationRequested();
            var path = Path.Combine(folder, item.Name);
            if (!CloudFileAccess.IsLocalFile(item.Attributes)) restrict(path);
            yield return path;
        }
    }
}
