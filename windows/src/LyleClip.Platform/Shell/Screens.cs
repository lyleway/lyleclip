using System.Drawing;
using System.Runtime.InteropServices;
using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace LyleClip.Platform.Shell;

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
        return new CursorScreen(Area(PInvoke.MonitorFromPoint(cursor, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST)), cursor.X, cursor.Y);
    }

    /// <summary>包含指定屏幕坐标(物理像素)的显示器。托盘图标的点击位置、键盘唤出菜单时的位置都不一定在鼠标所在的屏幕上。</summary>
    public static ScreenArea At(int x, int y) =>
        Area(PInvoke.MonitorFromPoint(new Point(x, y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));

    /// <summary>窗口所在的显示器。预览气泡跟着面板走,而面板落下之后鼠标可能已经移到了别的显示器。</summary>
    public static ScreenArea Containing(nint window) =>
        Area(PInvoke.MonitorFromWindow(new HWND(window), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST));

    private static ScreenArea Area(HMONITOR monitor)
    {
        var info = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        PInvoke.GetMonitorInfo(monitor, ref info);
        var work = new PixelRect(info.rcWork.left, info.rcWork.top, info.rcWork.right, info.rcWork.bottom);
        var scale = PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpiX, out _).Succeeded ? dpiX / DefaultDpi : 1;
        return new ScreenArea(work, scale);
    }
}
