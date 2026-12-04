using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace LyleClip.Platform.Shell;

public static class WindowPlacement
{
    /// <summary>
    /// 按物理像素移动并调整窗口,不改变层级也不激活。位置与大小分两步设置:
    /// 窗口跨到缩放比例不同的显示器时,系统会按新比例重算它的大小,第二步把大小改回需要的值。
    /// </summary>
    public static void Place(nint window, PixelRect target)
    {
        var handle = new HWND(window);
        const SET_WINDOW_POS_FLAGS Quiet = SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER;
        PInvoke.SetWindowPos(handle, HWND.Null, target.Left, target.Top, 0, 0, Quiet | SET_WINDOW_POS_FLAGS.SWP_NOSIZE);
        PInvoke.SetWindowPos(handle, HWND.Null, target.Left, target.Top, target.Width, target.Height, Quiet);
    }

    /// <summary>窗口当前的位置与大小(物理像素)。</summary>
    public static PixelRect BoundsOf(nint window)
    {
        PInvoke.GetWindowRect(new HWND(window), out var rect);
        return new PixelRect(rect.left, rect.top, rect.right, rect.bottom);
    }
}
