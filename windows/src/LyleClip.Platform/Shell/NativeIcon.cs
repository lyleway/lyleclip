using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace LyleClip.Platform.Shell;

/// <summary>系统图标句柄(HICON)的所有者,释放时销毁句柄。</summary>
public sealed class NativeIcon : IDisposable
{
    private HICON _handle;

    private NativeIcon(HICON handle) => _handle = handle;

    public nint Handle => _handle;

    /// <summary>系统小图标的像素尺寸,随系统缩放比例变化:托盘图标取这个尺寸才不会被拉伸发虚。</summary>
    public static int SmallSize => PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXSMICON, PInvoke.GetDpiForSystem());

    /// <summary>
    /// 从 .exe 或 .ico 文件里取出最接近 <paramref name="size"/> 像素的图标并缩放到该尺寸。
    /// 文件不存在或没有图标资源时返回 null。
    /// </summary>
    public static unsafe NativeIcon? Load(string path, int size)
    {
        HICON icon = default;
        uint iconId = 0;
        fixed (char* file = path)
        {
            var count = PInvoke.PrivateExtractIcons(new PCWSTR(file), 0, size, size, &icon, &iconId, 1, 0);
            return count == 1 && !icon.IsNull ? new NativeIcon(icon) : null;
        }
    }

    public void Dispose()
    {
        if (_handle.IsNull) return;
        PInvoke.DestroyIcon(_handle);
        _handle = default;
    }
}
