using System.Windows.Media;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Imaging;

/// <summary>文件卡片上的文件类型图标,按扩展名缓存。只在界面线程使用。</summary>
internal sealed class FileIcons
{
    private const string FolderKey = "\\folder";

    private readonly Dictionary<string, ImageSource?> _byType = [];

    /// <summary>
    /// 复制来的路径可能已被移走,也可能在已断开的网络位置:图标只按扩展名取,不访问文件。
    /// 没有扩展名的路径只在本地固定磁盘上才去确认它是不是文件夹。
    /// </summary>
    public ImageSource? For(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var isFolder = extension.Length == 0 && IsLocalFolder(path);
        var key = isFolder ? FolderKey : extension;
        if (!_byType.TryGetValue(key, out var icon))
        {
            icon = ProgramIcons.FileType(isFolder ? "" : extension, isFolder);
            _byType[key] = icon;
        }
        return icon;
    }

    private static bool IsLocalFolder(string path)
    {
        var root = Path.GetPathRoot(path);
        return root is { Length: > 0 } && !root.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(root).DriveType == DriveType.Fixed && Directory.Exists(path);
    }
}
