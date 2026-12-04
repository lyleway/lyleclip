using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

public class MessageWindowTests
{
    [Fact]
    public Task TheWindowCannotTakeTheForegroundWhenAPanelStepsAside() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        using var window = new MessageWindow("LyleClip.Tests.Silent");
        using var panel = new FakePanel();
        await panel.ShowAsync();

        // 面板收起后系统自己挑下一个前台窗口;它不能挑中这个看不见的窗口
        panel.Hide();

        await UiThread.AssertStaysAsync(() => Desktop.Foreground == window.Handle, "the invisible window must never become the foreground window");
    });

    [Fact]
    public Task TheWindowIsNeitherVisibleNorActivatable() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Silent");

        var (style, extendedStyle) = Desktop.Styles(window.Handle);

        Assert.Equal(0, style & 0x1000_0000);
        Assert.NotEqual(0, extendedStyle & 0x0800_0000);
        Assert.False(PInvoke.IsWindowVisible(new HWND(window.Handle)));
        return Task.CompletedTask;
    });
}
