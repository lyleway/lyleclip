using System.Windows;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Dialogs;

internal static class DialogSizing
{
    /// <summary>窗口高度随内容增长,但不能高过它即将出现的那块屏幕:超出的部分交给窗口内的滚动条。</summary>
    public static void LimitHeightToScreen(Window window)
    {
        const double ScreenShare = 0.9;
        var screen = Screens.UnderCursor();
        window.MaxHeight = screen.WorkArea.Height / screen.Scale * ScreenShare;
    }
}
