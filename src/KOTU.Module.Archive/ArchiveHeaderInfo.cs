namespace KOTU.Module.Archive;

/// <summary>열린 압축의 현재 위치와 그 위치에 표시하는 직계 항목만 설명한다.</summary>
internal sealed record ArchiveHeaderInfo(string Location, string Summary)
{
    internal static ArchiveHeaderInfo Create(string archivePath, ArchiveEntryNode folder, int directFolders)
    {
        var name = Path.GetFileName(archivePath);
        var location = folder.FullPath.Length == 0 ? name : name + " / " + folder.FullPath.Replace("/", " / ");
        var files = folder.Children.Count - directFolders;
        var summary = Kind(name);
        if (directFolders > 0)
            summary += directFolders == 1 ? " · 1 folder" : $" · {directFolders:N0} folders";
        if (files > 0)
            summary += files == 1 ? " · 1 file" : $" · {files:N0} files";
        if (folder.Children.Count == 0)
            summary += " · Empty";
        return new(location, summary);
    }

    // 지원하는 확장자만 표시한다. 숫자 분할 조각 등에서 형식을 추측하거나 파일을 다시 열지 않는다.
    private static string Kind(string name)
    {
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (!ArchiveModule.Extensions.Contains(extension, StringComparer.Ordinal)) return "Archive";
        if ((extension is ".gz" or ".bz2" or ".xz") &&
            Path.GetFileNameWithoutExtension(name).EndsWith(".tar", StringComparison.OrdinalIgnoreCase))
            extension = ".tar" + extension;
        return extension[1..].ToUpperInvariant() + " archive";
    }
}
