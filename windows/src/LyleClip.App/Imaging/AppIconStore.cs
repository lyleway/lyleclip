using System.Windows.Media;
using System.Windows.Media.Imaging;
using LyleClip.Core;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Imaging;

/// <summary>
/// 来源应用的图标。复制的那一刻应用还开着,才取得到它的程序文件:此时存成 PNG,之后(包括重启后)都从文件加载。
/// 只在界面线程使用。
/// </summary>
internal sealed class AppIconStore(string directory)
{
    /// <summary>卡片上图标最大 28 个界面单位,200% 缩放下是 56 像素。</summary>
    private const int StoredSize = 64;

    private readonly Dictionary<string, ImageSource> _loaded = [];

    /// <summary>已经确认没有图标文件的应用:列表滚动时每张卡片都会来问,不能每次都查磁盘。</summary>
    private readonly HashSet<string> _missing = [];

    /// <summary>复制时调用。已经存过的应用不再重复提取。</summary>
    public void Remember(string appId)
    {
        var file = FileFor(appId);
        if (File.Exists(file) || ProgramIcons.AppPng(appId, StoredSize) is not { } png) return;
        try
        {
            Directory.CreateDirectory(directory);
            AtomicFile.WriteAllBytes(file, png);
            _missing.Remove(appId);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Saving an app icon failed", error);
        }
    }

    /// <summary>没有保存过图标的应用返回 null,卡片改用按内容类型的符号。</summary>
    public ImageSource? Get(string appId)
    {
        if (_loaded.TryGetValue(appId, out var cached)) return cached;
        if (_missing.Contains(appId)) return null;
        var file = FileFor(appId);
        if (!File.Exists(file))
        {
            _missing.Add(appId);
            return null;
        }
        var image = Decode.Frozen(file, StoredSize);
        if (image is null) _missing.Add(appId);
        else _loaded[appId] = image;
        return image;
    }

    private string FileFor(string appId) => Path.Combine(directory, appId + ".png");
}
