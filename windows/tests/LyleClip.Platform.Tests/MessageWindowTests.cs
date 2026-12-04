using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

public class MessageWindowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TheWindowCannotTakeTheForegroundWhenAPanelStepsAside(bool receivesBroadcasts) => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        using var window = new MessageWindow("LyleClip.Tests.Silent", receivesBroadcasts);
        using var panel = new FakePanel();
        await panel.ShowAsync();

        // 面板收起后系统自己挑下一个前台窗口;它不能挑中这个看不见的窗口
        panel.Hide();

        await UiThread.AssertStaysAsync(() => Desktop.Foreground == window.Handle, "the invisible window must never become the foreground window");
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task TheWindowIsNeitherVisibleNorActivatable(bool receivesBroadcasts) => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Silent", receivesBroadcasts);

        var (style, extendedStyle) = Desktop.Styles(window.Handle);

        Assert.Equal(0, style & 0x1000_0000);
        Assert.NotEqual(0, extendedStyle & 0x0800_0000);
        Assert.False(PInvoke.IsWindowVisible(new HWND(window.Handle)));
        return Task.CompletedTask;
    });

    [Fact]
    public Task BroadcastsReachOnlyTheTopLevelWindow() => UiThread.RunAsync(async () =>
    {
        var message = PInvoke.RegisterWindowMessage("LyleClip.Tests.Broadcast");
        using var messageOnly = new MessageWindow("LyleClip.Tests.MessageOnly");
        using var topLevel = new MessageWindow("LyleClip.Tests.TopLevel", receivesBroadcasts: true);
        var reached = new List<string>();
        messageOnly.Subscribe(message, (_, _) => Track(reached, "message-only"));
        topLevel.Subscribe(message, (_, _) => Track(reached, "top-level"));

        Desktop.Broadcast(message);

        await UiThread.WaitUntilAsync(() => reached.Contains("top-level"), "the top-level window to receive the broadcast");
        await UiThread.AssertStaysAsync(() => reached.Contains("message-only"), "a message-only window must not receive broadcasts");
    });

    [Fact]
    public Task AMessageIsDeliveredToItsHandlerAndUnknownMessagesAreLeftAlone() => UiThread.RunAsync(() =>
    {
        var message = PInvoke.RegisterWindowMessage("LyleClip.Tests.Direct");
        using var window = new MessageWindow("LyleClip.Tests.Direct");
        (nuint wParam, nint lParam)? received = null;
        window.Subscribe(message, (wParam, lParam) =>
        {
            received = (wParam, lParam);
            return true;
        });

        Desktop.Send(window.Handle, message, 7, 9);
        Desktop.Send(window.Handle, PInvoke.RegisterWindowMessage("LyleClip.Tests.Other"), 1, 1);

        Assert.Equal(((nuint)7, (nint)9), received);
        return Task.CompletedTask;
    });

    private static bool Track(List<string> reached, string window)
    {
        reached.Add(window);
        return true;
    }
}
