using KOTU.Core.Routing;

namespace KOTU.App;

/// <summary>List와 순위 창이 같은 부분 결과·누락 이유·계산 시점을 설명한다.</summary>
internal static class ExplorerFolderSizeText
{
    internal const string Scope = "File sizes include all file types and hidden items. Not disk space used. " +
        "Links and online-only items are skipped. Use Refresh to recalculate.";

    internal static string Size(ExplorerFolderSize value) => value.Status switch
    {
        ExplorerSizeStatus.Unavailable => "Unavailable",
        ExplorerSizeStatus.Partial => ExplorerListing.FormatSize(value.Bytes) + " (partial)",
        _ => ExplorerListing.FormatSize(value.Bytes),
    };

    internal static string Tooltip(ExplorerFolderSize value) => string.Join("\n", new[]
    {
        value.Status == ExplorerSizeStatus.Unavailable ? "The size could not be calculated." :
            $"{value.Bytes:N0} bytes{(value.Status == ExplorerSizeStatus.Partial ? " (partial)" : "")}",
        Snapshot(value),
        Issues(value.Issues),
        Scope,
    }.Where(text => text.Length > 0));

    internal static string Snapshot(ExplorerFolderSize value) =>
        $"Calculated {value.StartedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} – {value.CompletedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}. " +
        "Files may have changed since calculation.";

    internal static string Issues(ExplorerSizeIssues issues)
    {
        var reasons = new List<string>();
        void Add(long count, string reason) { if (count > 0) reasons.Add($"{reason}: {count:N0}"); }
        Add(issues.AccessDenied, "Access denied");
        Add(issues.Missing, "Missing items");
        Add(issues.ReparsePoint, "Links / reparse points skipped");
        Add(issues.CloudPlaceholder, "Online-only / recall required items skipped");
        Add(issues.MetadataUnavailable, "Metadata unavailable");
        Add(issues.Overflow, "Size overflow");
        Add(issues.Changed, "Items changed during calculation");
        return reasons.Count == 0 ? "" : string.Join("; ", reasons) +
            ". Counts include skipped folders, not their unknown contents.";
    }
}
