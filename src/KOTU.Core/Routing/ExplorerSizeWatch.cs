using KOTU.Core.Threading;

namespace KOTU.Core.Routing;

internal delegate IDisposable? OpenSizeWatch(string path, Action<string?, bool> change);

/// <summary>워커에서만 시작하고 닫는다. 변경 통지는 경로와 교체 여부만 전달한다.</summary>
internal sealed class ExplorerSizeWatch : IDisposable
{
    private readonly FileSystemWatcher _tree;
    private readonly FileSystemWatcher _parent;

    internal static IDisposable? Open(string path, Action<string?, bool> change)
    {
        // 볼륨 전체와 원격 공유는 장기 감시하지 않는다. 감시할 수 없어도 계산은 가능하다.
        if (!OperatingSystem.IsWindows() || path.StartsWith(@"\\", StringComparison.Ordinal) ||
            Path.GetDirectoryName(path) is not { } parent ||
            new DriveInfo(Path.GetPathRoot(path)!).DriveType != DriveType.Fixed) return null;
        var attributes = File.GetAttributes(parent);
        if (!SafeDirectory(attributes)) return null;
        return new ExplorerSizeWatch(path, parent, change);
    }

    private static bool SafeDirectory(FileAttributes attributes) =>
        (attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) == FileAttributes.Directory &&
        !ExplorerListing.IsCloudPlaceholder(attributes);

    private ExplorerSizeWatch(string path, string parent, Action<string?, bool> change)
    {
        _parent = new FileSystemWatcher(parent, Path.GetFileName(path))
        {
            NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.Attributes |
                NotifyFilters.Security,
        };
        try
        {
            // ReadDirectoryChangesW는 감시 폴더 자체의 이동·교체를 알리지 않는다.
            _parent.Created += Lost;
            _parent.Deleted += Lost;
            _parent.Renamed += Lost;
            _parent.Changed += Lost;
            _parent.Error += Lost;
            _parent.EnableRaisingEvents = true;
            if (!SafeDirectory(File.GetAttributes(path))) throw new IOException("Folder changed before watch.");
            _tree = new FileSystemWatcher(path)
            {
                NotifyFilter = FolderWatch.Filters | NotifyFilters.Security,
                IncludeSubdirectories = true,
            };
            _tree.Created += Replaced;
            _tree.Deleted += Replaced;
            _tree.Changed += (_, args) => change(args.FullPath, false);
            _tree.Renamed += (_, args) =>
            {
                change(args.OldFullPath, true);
                change(args.FullPath, true);
            };
            _tree.Error += Lost;
            _tree.EnableRaisingEvents = true;
        }
        catch
        {
            _tree?.Dispose();
            _parent.Dispose();
            throw;
        }

        void Lost(object sender, EventArgs args) => change(null, true);
        void Replaced(object sender, FileSystemEventArgs args) => change(args.FullPath, true);
    }

    public void Dispose()
    {
        _tree.Dispose();
        _parent.Dispose();
    }
}
