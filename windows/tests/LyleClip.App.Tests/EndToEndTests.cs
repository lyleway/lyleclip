using System.Windows;
using LyleClip.App.Dialogs;
using LyleClip.App.Overlay;
using LyleClip.App.Settings;
using LyleClip.Core;
using LyleClip.DesktopKit;
using LyleClip.Platform;
using LyleClip.Platform.Input;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 完整的应用对着真实的另一个应用:别的程序复制,用全局快捷键唤出面板,选中后粘贴回去,
/// 键盘、剪贴板、前台窗口全部是真的。
/// </summary>
public class EndToEndTests
{
    /// <summary>当前测试里程序记下的错误。界面测试逐个运行,共用一份即可。</summary>
    private static readonly List<string> Logged = [];

    [Fact]
    public Task ACopyFromAnotherApplicationCanBePastedBackFromThePanel() => RunAsync(async (_, target) =>
    {
        await target.SendAsync("copy-text", "copied elsewhere");

        Product.Press(VirtualKey.F13);
        await UiThread.WaitUntilAsync(() => Product.Panel.IsVisible, "the hot key to bring up the panel");
        await UiThread.WaitUntilAsync(() => Product.Panel.Texts().Contains("copied elsewhere"), "the copied text to be listed in the panel");
        // 按键送给前台窗口:用户看到面板之后才会按回车,此时面板已经在前台
        await UiThread.WaitUntilAsync(() => Desktop.Foreground == Product.Panel.Handle, "the panel to be the foreground window");
        Desktop.Chord(VirtualKey.Enter);

        await WaitForPasteAsync(target, "copied elsewhere", "the text to be pasted into the other application");
        Assert.False(Product.Panel.IsVisible, "the panel must close after pasting");
        Assert.Equal(target.Window, Desktop.Foreground);
    });

    [Fact]
    public Task TheHotKeyOfThePanelTogglesIt() => RunAsync(async (_, _) =>
    {
        Product.Press(VirtualKey.F13);
        await UiThread.WaitUntilAsync(() => Product.Panel.IsVisible, "the hot key to bring up the panel");

        Product.Press(VirtualKey.F13);

        await UiThread.WaitUntilAsync(() => !Product.Panel.IsVisible, "the same hot key to close the panel again");
    });

    [Fact]
    public Task AShortcutThatCannotBeRegisteredAtStartupIsReportedToTheUser() => Wpf.RunAsync(async () =>
    {
        // 别的程序先占住了"暂停"的快捷键,应用启动时注册不上
        using var rival = new MessageWindow("LyleClip.Tests.RivalHotKeys");
        using var rivalHotKeys = new HotKeyCenter(rival);
        var taken = Product.Spec(VirtualKey.F16);
        Assert.Equal(HotKeyRegistration.Registered, rivalHotKeys.Register(1, taken, () => { }));

        var product = Product.Start();
        try
        {
            var toast = Application.Current.Windows.OfType<ToastWindow>().Single();
            await UiThread.WaitUntilAsync(() => toast.IsVisible, "the notice about the refused shortcut");
            Assert.Equal([UiText.Format(Strings.ShortcutInUse, HotKeyDisplay.Format(taken))], toast.Texts());
        }
        finally
        {
            product.Dispose();
            product.Delete();
        }
    });

    [Fact]
    public Task ThePasteLatestHotKeyTypesTheNewestCopyWithoutOpeningThePanel() => RunAsync(async (_, target) =>
    {
        await target.SendAsync("copy-text", "latest copy");

        Product.Press(VirtualKey.F15);

        await WaitForPasteAsync(target, "latest copy", "the newest copy to be typed into the other application");
        Assert.False(Product.Panel.IsVisible);
    });

    [Fact]
    public Task PausingStopsRecordingUntilItIsResumed() => RunAsync(async (_, target) =>
    {
        await CopyAndOpenPanelAsync(target, "one");
        await CloseAndFocusAsync(target);

        Product.Press(VirtualKey.F16);
        await target.SendAsync("copy-text", "two");
        // 剪贴板变化通知是异步送达的:给"本该被记下"的那一次足够的时间,没有出现才算真的没有记
        await Task.Delay(1000);
        Product.Press(VirtualKey.F13);
        await UiThread.WaitUntilAsync(() => Product.Panel.Texts().Contains("one"), "the panel to list the clip copied before pausing");
        Assert.DoesNotContain("two", Product.Panel.Texts());
        await CloseAndFocusAsync(target);

        Product.Press(VirtualKey.F16);
        await CopyAndOpenPanelAsync(target, "three");
        Assert.DoesNotContain("two", Product.Panel.Texts());
    });

    [Fact]
    public Task CommandsFromASecondLaunchReachTheRunningApplication() => RunAsync(async (product, _) =>
    {
        Assert.True(await product.SendCommandAsync(AppCommand.Show));
        await UiThread.WaitUntilAsync(() => Product.Panel.IsVisible, "--show to bring up the panel");

        Assert.True(await product.SendCommandAsync(AppCommand.Settings));
        await UiThread.WaitUntilAsync(() => Application.Current.Windows.OfType<SettingsWindow>().Any(window => window.IsVisible), "--settings to open the settings window");
        await UiThread.WaitUntilAsync(() => !Product.Panel.IsVisible, "the panel to make way for the settings window");

        Assert.True(await product.SendCommandAsync(AppCommand.Viewer));
        await UiThread.WaitUntilAsync(() => Application.Current.Windows.OfType<ClipboardViewerWindow>().Any(window => window.IsVisible), "--viewer to open the clipboard viewer");
    });

    [Fact]
    public Task TheWelcomeWindowAppearsOnlyOnTheFirstLaunch() => Wpf.RunAsync(async () =>
    {
        var directory = Path.Combine(Path.GetTempPath(), $"lyleclip-e2e-{Guid.NewGuid():N}");
        try
        {
            using (Product.Start(directory))
            {
                await Wpf.IdleAsync();
                var welcome = Application.Current.Windows.OfType<WelcomeWindow>().Single();
                Assert.Contains(HotKeyDisplay.Format(Product.Spec(VirtualKey.F13)), welcome.Message.Text, StringComparison.Ordinal);
                welcome.Close();
            }
            using (Product.Start(directory))
            {
                await Wpf.IdleAsync();
                Assert.Empty(Application.Current.Windows.OfType<WelcomeWindow>());
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    });

    /// <summary>另一个应用在前台、完整的应用在运行;结束时清理数据目录。</summary>
    private static Task RunAsync(Func<Product, TargetApp, Task> body) => Wpf.RunAsync(async () =>
    {
        var originalSink = Log.Sink;
        Logged.Clear();
        Log.Sink = message => Logged.Add($"{DateTime.UtcNow:mm:ss.fff} {message}");
        try
        {
            using var target = await TargetApp.StartAsync();
            await Desktop.BringToFrontAsync(target.Window);
            var product = Product.Start();
            try
            {
                // 欢迎窗口是全新安装的第一件事,它会抢走前台;这里关心的是平时的使用
                foreach (var welcome in Application.Current.Windows.OfType<WelcomeWindow>().ToList()) welcome.Close();
                await Desktop.BringToFrontAsync(target.Window);
                await body(product, target);
            }
            finally
            {
                product.Dispose();
                product.Delete();
            }
        }
        finally
        {
            Log.Sink = originalSink;
        }
    });

    /// <summary>
    /// 等文字出现在另一个应用里。没有出现时,当时谁在前台、面板与目标各是什么状态、程序自己记了什么错误,
    /// 是定位问题所需要的全部线索。
    /// </summary>
    private static async Task WaitForPasteAsync(TargetApp target, string expected, string description)
    {
        try
        {
            await UiThread.WaitUntilAsync(() => target.Text == expected, description, 10_000);
        }
        catch (Xunit.Sdk.XunitException failure)
        {
            var journal = await target.SendAsync("describe-journal");
            var panel = Product.Panel;
            throw new InvalidOperationException(
                $"{failure.Message}\nTarget text: '{target.Text}'\nForeground: {Desktop.Describe(Desktop.Foreground)}"
                + $"\nPanel: visible {panel.IsVisible}, active {panel.IsActive}, {Desktop.Describe(panel.Handle)}\nTarget window: {Desktop.Describe(target.Window)}"
                + $"\nInput now: {Desktop.DescribeInput()}\nProgram log: {string.Join(" | ", Logged)}\nTarget journal: {journal}", failure);
        }
    }

    private static async Task CopyAndOpenPanelAsync(TargetApp target, string text)
    {
        await target.SendAsync("copy-text", text);
        Product.Press(VirtualKey.F13);
        await UiThread.WaitUntilAsync(() => Product.Panel.IsVisible && Product.Panel.Texts().Contains(text), $"the panel to list '{text}'");
    }

    private static async Task CloseAndFocusAsync(TargetApp target)
    {
        Desktop.Chord(VirtualKey.Escape);
        await UiThread.WaitUntilAsync(() => !Product.Panel.IsVisible, "Escape to close the panel");
        await Desktop.BringToFrontAsync(target.Window);
    }
}
