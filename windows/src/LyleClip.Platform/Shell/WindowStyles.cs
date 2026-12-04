using LyleClip.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace LyleClip.Platform.Shell;

/// <summary>窗口的扩展样式。WPF 没有对应的属性,只能在窗口句柄创建之后直接设置。</summary>
public static class WindowStyles
{
    /// <summary>不出现在 Alt+Tab 与任务栏里:面板是随叫随到的工具,不是一个需要切换回去的应用窗口。</summary>
    public static void HideFromSwitcher(nint window) => Add(window, WINDOW_EX_STYLE.WS_EX_TOOLWINDOW);

    /// <summary>点击窗口时不激活它,前台窗口与键盘焦点保持原样。预览气泡里的按钮靠它才能点击而不让面板失去焦点。</summary>
    public static void MakeNonActivating(nint window) => Add(window, WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOACTIVATE);

    private static void Add(nint window, WINDOW_EX_STYLE styles)
    {
        var handle = new HWND(window);
        var current = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        _ = PInvoke.SetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, (int)(current | styles));
        // 返回值是旧样式,可能本来就是 0,不能据此判断成败;读回来确认
        var applied = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(handle, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        if (!applied.HasFlag(styles)) Log.Error($"Setting the window styles {styles} failed");
    }
}
