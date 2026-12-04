using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.UI.Controls;

namespace LyleClip.Platform.Shell;

/// <summary>窗口的材质与外形,由桌面窗口管理器(DWM)绘制:不需要透明窗口,不付出逐像素合成的性能代价。</summary>
public static class WindowEffects
{
    /// <summary>系统背景材质(亚克力)与窗口圆角是 Windows 11 22H2(构建号 22621)才有的。</summary>
    private const int FirstBuildWithBackdrop = 22621;

    private const int RoundedCorners = 2; // DWMWCP_ROUND
    private const int TransientBackdrop = 3; // DWMSBT_TRANSIENTWINDOW:亚克力,用于弹出式窗口

    public static bool SupportsBackdrop => Environment.OSVersion.Version.Build >= FirstBuildWithBackdrop;

    /// <summary>标题栏与背景材质的明暗:让系统材质与应用主题一致,而不是跟随系统默认。</summary>
    public static bool TrySetDark(nint window, bool dark) => SetInt(window, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, dark ? 1 : 0);

    public static bool TryRoundCorners(nint window) => SetInt(window, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE, RoundedCorners);

    /// <summary>
    /// 给窗口铺上亚克力背景:材质要透过客户区显示,所以先把窗口框架延伸到整个客户区。
    /// 系统不支持或调用失败时返回 false,窗口应使用不透明的背景。
    /// </summary>
    public static bool TryApplyBackdrop(nint window)
    {
        if (!SupportsBackdrop) return false;
        var margins = new MARGINS { cxLeftWidth = -1, cxRightWidth = -1, cyTopHeight = -1, cyBottomHeight = -1 };
        return PInvoke.DwmExtendFrameIntoClientArea(new HWND(window), in margins).Succeeded
            && SetInt(window, DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE, TransientBackdrop);
    }

    private static unsafe bool SetInt(nint window, DWMWINDOWATTRIBUTE attribute, int value) =>
        PInvoke.DwmSetWindowAttribute(new HWND(window), attribute, &value, sizeof(int)).Succeeded;
}
