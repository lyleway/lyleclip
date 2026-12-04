using System.Windows.Controls;
using LyleClip.App.Overlay;

namespace LyleClip.App.Tests;

/// <summary>
/// 提示条与预览气泡的窗口大小是在窗口显示之前按内容量出来的。显示之后得到的实际排版必须与量出来的一致,
/// 否则一行文字多折出一行,而窗口高度已经定死,多出的一行就被裁掉了。
/// </summary>
public class OverlayLayoutTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AToastIsLargeEnoughForItsWholeMessage(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        var toast = new ToastWindow();
        toast.Display("The paste could not be sent. Press Ctrl+V to paste.");
        await Wpf.IdleAsync();

        var text = toast.Descendants<TextBlock>().Single();
        Assert.True(
            text.ActualHeight < text.FontSize * 2,
            $"The message wrapped onto a second line and was cut off: text is {text.ActualWidth:0.0} x {text.ActualHeight:0.0} in {text.FontFamily.Source} {text.FontSize}, window is {toast.ActualWidth:0.0} x {toast.ActualHeight:0.0}");
    });
}
