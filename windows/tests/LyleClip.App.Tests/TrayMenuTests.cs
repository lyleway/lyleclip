using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Tray;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>托盘右键菜单:有新版本时多出的第一项、各项的顺序与措辞,以及每一项点下去做的事。</summary>
public class TrayMenuTests
{
    private const string Divider = "—";

    [Fact]
    public Task ANewVersionAddsAFirstItemAndASeparatorAndNothingElseChanges() => Wpf.RunAsync(() =>
    {
        Assert.Equal(Plain(Strings.MenuPauseRecording), Layout());
        Assert.Equal(["Version 0.3.0 Is Available…", Divider, .. Plain(Strings.MenuPauseRecording)], Layout(availableVersion: "0.3.0"));
    });

    [Fact]
    public Task WhileRecordingIsPausedTheMenuOffersToResumeInTheSameSlot() => Wpf.RunAsync(() =>
    {
        Assert.Equal(Plain(Strings.MenuResumeRecording), Layout(isPaused: true));
    });

    [Fact]
    public Task EachItemRunsItsOwnAction() => Wpf.RunAsync(() =>
    {
        List<string> calls = [];
        var menu = TrayMenu.Build(Actions(calls), isPaused: false, availableVersion: "0.3.0");

        foreach (var item in menu.Items.OfType<MenuItem>()) item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

        // 从上到下点一遍:每一项恰好触发自己的动作、没有串线;托盘图标左键的动作不在菜单里
        Assert.Equal(
            [nameof(TrayActions.OpenUpdate), nameof(TrayActions.ShowPanel), nameof(TrayActions.TogglePause), nameof(TrayActions.OpenViewer), nameof(TrayActions.OpenSettings), nameof(TrayActions.Quit)],
            calls);
    });

    /// <summary>没有新版本时的菜单从上到下的样子;第三项随暂停状态而变。</summary>
    private static string[] Plain(string recordingItem) =>
        [Strings.TrayShowPanel, Divider, recordingItem, Strings.MenuClipboardViewer, Divider, Strings.TraySettings, Divider, Strings.MenuQuit];

    /// <summary>刚展开的菜单从上到下的样子:分隔线记成 <see cref="Divider"/>,菜单项记成它的文字。</summary>
    private static string[] Layout(bool isPaused = false, string? availableVersion = null) =>
    [
        .. TrayMenu.Build(Actions([]), isPaused, availableVersion).Items.Cast<object>().Select(entry => entry switch
        {
            Separator => Divider,
            MenuItem { Header: string text } => text,
            _ => throw new InvalidOperationException($"Unexpected menu entry: {entry}"),
        }),
    ];

    private static TrayActions Actions(List<string> calls) => new(
        TogglePanel: () => calls.Add(nameof(TrayActions.TogglePanel)),
        ShowPanel: () => calls.Add(nameof(TrayActions.ShowPanel)),
        TogglePause: () => calls.Add(nameof(TrayActions.TogglePause)),
        OpenViewer: () => calls.Add(nameof(TrayActions.OpenViewer)),
        OpenSettings: () => calls.Add(nameof(TrayActions.OpenSettings)),
        OpenUpdate: () => calls.Add(nameof(TrayActions.OpenUpdate)),
        Quit: () => calls.Add(nameof(TrayActions.Quit)));
}
