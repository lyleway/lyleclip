using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace LyleClip.Platform.Shell;

/// <summary>物理像素坐标的矩形。</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;
}

/// <summary>鼠标所在的显示器:可用区域(去掉任务栏)、缩放比例与鼠标位置,均为物理像素。</summary>
public readonly record struct CursorScreen(PixelRect WorkArea, double Scale, int CursorX, int CursorY);

public static class Screens
{
    private const double DefaultDpi = 96;

    /// <summary>
    /// 多显示器、各自缩放比例不同时,界面单位(DIP)到物理像素的换算因显示器而异:
    /// 面板的位置与大小要按它即将出现的那块显示器计算,所以全部用物理像素表达。
    /// </summary>
    public static CursorScreen UnderCursor()
    {
        PInvoke.GetCursorPos(out var cursor);
        var monitor = PInvoke.MonitorFromPoint(cursor, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() };
        PInvoke.GetMonitorInfo(monitor, ref info);
        var work = new PixelRect(info.rcWork.left, info.rcWork.top, info.rcWork.right, info.rcWork.bottom);
        var scale = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpiX, out _).Succeeded ? dpiX / DefaultDpi : 1;
        return new CursorScreen(work, scale, cursor.X, cursor.Y);
    }
}
