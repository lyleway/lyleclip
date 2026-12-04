using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.WindowsAndMessaging;

namespace LyleClip.Platform.Shell;

/// <summary>应用的标识:当前开着窗口的应用,供"添加忽略应用"快速选择;也能由程序文件得到同样的标识。</summary>
public static class RunningApps
{
    private const int TitleBuffer = 8;

    /// <summary>按名称排序、去重(同一个程序开着多个窗口只算一个)。排除本程序、工具窗口、带所有者的子窗口与被系统隐藏的窗口。</summary>
    public static IReadOnlyList<AppIdentity> List()
    {
        Dictionary<string, AppIdentity> apps = [];
        var ownProcess = PInvoke.GetCurrentProcessId();
        PInvoke.EnumWindows(
            (window, _) =>
            {
                if (IsAppWindow(window) && WindowOwner.ProcessId(window) != ownProcess && WindowOwner.Identity(window) is { } identity)
                {
                    apps.TryAdd(identity.Id, identity);
                }
                return true;
            },
            0);
        return [.. apps.Values.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>用户从文件对话框里选的程序,与它运行时被识别出的标识一致,忽略规则才能对上。</summary>
    public static AppIdentity Describe(string executablePath) => WindowOwner.Describe(executablePath);

    private static bool IsAppWindow(HWND window)
    {
        if (!PInvoke.IsWindowVisible(window) || !PInvoke.GetWindow(window, GET_WINDOW_CMD.GW_OWNER).IsNull) return false;
        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        if (style.HasFlag(WINDOW_EX_STYLE.WS_EX_TOOLWINDOW)) return false;

        // 被系统隐藏(其他虚拟桌面上的窗口、挂起的应用)的窗口对用户来说"没开着"
        int cloaked = 0;
        unsafe
        {
            PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(int));
        }
        Span<char> title = stackalloc char[TitleBuffer];
        return cloaked == 0 && PInvoke.GetWindowText(window, title) > 0;
    }
}
