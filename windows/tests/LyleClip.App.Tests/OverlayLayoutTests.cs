using System.Windows.Controls;
using LyleClip.App.Overlay;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 提示条与预览气泡的窗口大小是在窗口显示之前按内容量出来的。显示之后得到的实际排版必须与量出来的一致,
/// 否则一行文字多折出一行,而窗口高度已经定死,多出的一行就被裁掉了。
/// </summary>
public class OverlayLayoutTests
{
    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task AToastIsLargeEnoughForItsWholeMessage(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        var toast = new ToastWindow();
        var text = toast.LogicalDescendants<TextBlock>().Single();
        var fontWhenMeasured = $"{text.FontFamily.Source} {text.FontSize}";
        toast.Display(Strings.PanelPasteFailed);
        await Wpf.IdleAsync();

        Assert.True(
            text.ActualHeight < text.FontSize * 2,
            $"The message wrapped onto a second line and was cut off: text is {text.ActualWidth:0.0} x {text.ActualHeight:0.0}, window is {toast.ActualWidth:0.0} x {toast.ActualHeight:0.0}; font when measured: {fontWhenMeasured}, font when shown: {text.FontFamily.Source} {text.FontSize}");
    });

    /// <summary>同一个提示条先后显示不同长度的消息:窗口的大小要跟着每一条走,而不是停在第一次量出来的大小上。</summary>
    [Fact]
    public Task AToastIsSizedForEachNewMessage() => Wpf.RunAsync(async () =>
    {
        var toast = new ToastWindow();
        var wrapping = string.Join(' ', Enumerable.Repeat("a message that is long enough to wrap", 4));

        var first = await SizeOfAsync(toast, "Copied");
        var longer = await SizeOfAsync(toast, wrapping);
        var last = await SizeOfAsync(toast, "Copied");

        Assert.True(longer.Width > first.Width && longer.Height > first.Height, $"The window did not grow for a longer message: {first} then {longer}");
        Assert.Equal(first, last);
    });

    private static async Task<(double Width, double Height)> SizeOfAsync(ToastWindow toast, string message)
    {
        toast.Display(message);
        await Wpf.IdleAsync();
        return (toast.ActualWidth, toast.ActualHeight);
    }
}
