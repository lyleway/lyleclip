using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Input;

public static class WindowActivation
{
    /// <summary>
    /// 把窗口带到前台并让它获得键盘焦点。系统只允许"最近收到用户输入"的进程切换前台:
    /// 全局热键与托盘点击都满足,但偶尔系统仍会拒绝(前台窗口正忙、刚锁屏解锁)。
    /// 此时把本线程的输入队列接到当前前台窗口的线程上,借用它的前台权限。返回窗口是否真的成了前台。
    /// </summary>
    public static bool Take(nint window)
    {
        var target = new HWND(window);
        if (PInvoke.GetForegroundWindow() == target) return true;
        if (PInvoke.SetForegroundWindow(target) && PInvoke.GetForegroundWindow() == target) return true;

        var foreground = PInvoke.GetForegroundWindow();
        var foregroundThread = PInvoke.GetWindowThreadProcessId(foreground, out _);
        var currentThread = PInvoke.GetCurrentThreadId();
        var attached = foregroundThread != 0 && foregroundThread != currentThread && PInvoke.AttachThreadInput(currentThread, foregroundThread, true);
        try
        {
            PInvoke.BringWindowToTop(target);
            PInvoke.SetForegroundWindow(target);
        }
        finally
        {
            if (attached) PInvoke.AttachThreadInput(currentThread, foregroundThread, false);
        }
        return PInvoke.GetForegroundWindow() == target;
    }
}
