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

    private static readonly string[] Units = ["KB", "MB", "GB", "TB", "PB", "EB"];

    // 목록의 부분 표식은 앞에 둔다. 열을 줄인 경우에도 단위가 들어가도록 숫자 자릿수를 줄인다.
    internal static string ListSize(ExplorerFolderSize value, bool compact)
    {
        if (value.Status == ExplorerSizeStatus.Unavailable) return compact ? "N/A" : "Unavailable";
        var partial = value.Status == ExplorerSizeStatus.Partial;
        var prefix = partial ? "* " : "";
        if (value.Bytes < 1024 || (!compact && value.Bytes < (1L << 40)))
            return prefix + ExplorerListing.FormatSize(value.Bytes);

        var amount = value.Bytes / 1024d;
        var unit = 0;
        // 좁은 열에서 1000으로 반올림될 때는 한 단계 큰 단위로 표시한다.
        while (amount >= (compact ? 999.5 : 1024))
        {
            amount /= 1024;
            unit++;
        }
        if (!compact) return $"{prefix}{amount:0.##} {Units[unit]}";
        var format = amount < 1 ? "0.##" : amount < 10 ? "0.#" : "0";
        return (partial ? "*" : "") + amount.ToString(format) + Units[unit];
    }

    internal static string Tooltip(ExplorerFolderSize value) => string.Join("\n", new[]
    {
        value.Status switch
        {
            ExplorerSizeStatus.Unavailable => "The size could not be calculated.",
            ExplorerSizeStatus.Partial => $"Partial size · {value.Bytes:N0} bytes counted",
            _ => $"{value.Bytes:N0} bytes",
        },
        Issues(value.Issues),
        Snapshot(value),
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
        Add(issues.CloudPlaceholder, "Online-only or recall required items skipped");
        Add(issues.ReparsePoint, "Links or other reparse points skipped");
        Add(issues.MetadataUnavailable, "Metadata unavailable");
        Add(issues.Overflow, "Size overflow");
        Add(issues.Changed, "Items changed during calculation");
        return reasons.Count == 0 ? "" : string.Join("\n", reasons) +
            "\nEach skipped folder counts once, regardless of its contents.";
    }
}
