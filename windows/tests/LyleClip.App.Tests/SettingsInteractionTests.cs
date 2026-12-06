using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using LyleClip.App.Controls;
using LyleClip.App.Dialogs;
using LyleClip.App.Settings;
using LyleClip.Core.Settings;
using LyleClip.Core.Updates;
using LyleClip.DesktopKit;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>设置窗口里的每一种控件都拨动一遍:开关、下拉框、快捷键录制、忽略规则、清空历史的确认、备份。</summary>
public class SettingsInteractionTests
{
    private const int Shortcuts = 1;
    private const int Exclusions = 2;
    private const int Storage = 3;
    private const int About = 4;

    [Fact]
    public Task SwitchesWriteTheSettingsImmediately() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions());
        var before = scenario.Settings.Current;

        foreach (var text in new[] { Strings.GeneralShowTrayIcon, Strings.GeneralAutoPaste, Strings.GeneralPlainTextByDefault, Strings.GeneralMoveToTop, Strings.GeneralPlaySound })
        {
            await Ui.ClickAsync(window.CheckBoxLabeled(text));
        }

        var after = scenario.Settings.Current;
        Assert.Equal(!before.ShowsTrayIcon, after.ShowsTrayIcon);
        Assert.Equal(!before.AutoPaste, after.AutoPaste);
        Assert.Equal(!before.PlainTextByDefault, after.PlainTextByDefault);
        Assert.Equal(!before.MoveToTopAfterPasting, after.MoveToTopAfterPasting);
        Assert.Equal(!before.PlaysSoundOnCopy, after.PlaysSoundOnCopy);
    });

    [Fact]
    public Task DropDownsWriteTheSettingsImmediately() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions());

        await window.ComboOf(Strings.GeneralListStyle).SelectAsync(ListStyle.Compact);
        await window.ComboOf(Strings.GeneralPanelPosition).SelectAsync(PanelPlacement.Left);
        await window.ComboOf(Strings.GeneralLanguage).SelectAsync(AppLanguage.SimplifiedChinese);

        var settings = scenario.Settings.Current;
        Assert.Equal(ListStyle.Compact, settings.ListStyle);
        Assert.Equal(PanelPlacement.Left, settings.Placement);
        Assert.Equal(AppLanguage.SimplifiedChinese, settings.Language);
    });

    [Fact]
    public Task AFailedLaunchAtLoginChangeWarnsAndPutsTheSwitchBack() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions { TrySetLaunchAtLogin = _ => false });
        var box = window.CheckBoxLabeled(Strings.GeneralLaunchAtLogin);
        Assert.DoesNotContain(Strings.GeneralLaunchAtLoginFailed, window.Texts());

        await Ui.ClickAsync(box);

        Assert.Contains(Strings.GeneralLaunchAtLoginFailed, window.Texts());
        Assert.False(box.IsChecked, "the switch must show the real state again");
    });

    [Fact]
    public Task RecordingAShortcutStoresTheChordThatWasPressed() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions(), Shortcuts);
        await Desktop.BringToFrontAsync(new WindowInteropHelper(window).Handle);
        var box = window.Descendants<ShortcutBox>().Single(candidate => candidate.Field?.Slot == HotKeySlot.Panel);

        var (x, y) = Ui.CenterOnScreen(box);
        Pointer.Click(x, y);
        await UiThread.WaitUntilAsync(() => box.Field!.IsRecording, "the shortcut box to start recording");
        Assert.Equal(Strings.ShortcutTypePrompt, box.Content);

        Desktop.Chord(VirtualKey.Control, VirtualKey.Alt, VirtualKey.K);
        var expected = new HotKeySpec((uint)VirtualKey.K, HotKeyModifiers.Control | HotKeyModifiers.Alt);
        await UiThread.WaitUntilAsync(() => scenario.Settings.Current.HotKey == expected, "the recorded chord to be stored");
        Assert.False(box.Field!.IsRecording);
        Assert.Equal(HotKeyDisplay.Format(expected), box.Content);
    });

    [Fact]
    public Task EscapeStopsRecordingAndKeepsTheShortcut() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions(), Shortcuts);
        await Desktop.BringToFrontAsync(new WindowInteropHelper(window).Handle);
        var box = window.Descendants<ShortcutBox>().Single(candidate => candidate.Field?.Slot == HotKeySlot.Panel);
        var before = scenario.Settings.Current.HotKey;

        var (x, y) = Ui.CenterOnScreen(box);
        Pointer.Click(x, y);
        await UiThread.WaitUntilAsync(() => box.Field!.IsRecording, "the shortcut box to start recording");
        Desktop.Chord(VirtualKey.Escape);

        await UiThread.WaitUntilAsync(() => !box.Field!.IsRecording, "Escape to stop the recording");
        Assert.Equal(before, scenario.Settings.Current.HotKey);
        Assert.True(window.IsVisible, "Escape while recording must not close the window");
    });

    /// <summary>
    /// 隐式样式只按控件的确切类型匹配,按钮的派生控件拿不到它:快捷键输入框必须与别的按钮是同一套外观,
    /// 并且随明暗主题一起换,不能停在无主题的经典按钮上。
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AShortcutBoxLooksLikeEveryOtherButtonAndFollowsTheTheme(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, Appearance.English);
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions(), Shortcuts);
        var box = window.Descendants<ShortcutBox>().First();
        Assert.Same(Application.Current.FindResource(typeof(Button)), box.Style);

        Wpf.Use(!dark, Appearance.English);
        await Wpf.IdleAsync();

        Assert.Same(Application.Current.FindResource(typeof(Button)), box.Style);
    });

    [Fact]
    public Task AFormatCanBeAddedAndRemoved() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions(), Exclusions);
        var section = window.Exclusions.Formats;

        section.Input.Text = "MyCustomFormat";
        await Wpf.IdleAsync();
        await Ui.ClickAsync(section.AddButton);

        Assert.Contains("MyCustomFormat", scenario.Settings.Current.Exclusion.ClipboardFormats);
        Assert.Equal("", section.Input.Text);
        Assert.Contains("MyCustomFormat", section.Texts());

        await Ui.ClickAsync(section.Descendants<Button>().Single(button => button.Tag as string == "MyCustomFormat"));
        Assert.DoesNotContain("MyCustomFormat", scenario.Settings.Current.Exclusion.ClipboardFormats);
    });

    [Fact]
    public Task AnInvalidPatternIsFlaggedAndCannotBeAdded() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions(), Exclusions);
        var section = window.Exclusions.Patterns;
        Assert.NotEqual(Visibility.Visible, section.InvalidText.Visibility);

        section.Input.Text = "[unclosed";
        await Wpf.IdleAsync();
        Assert.Equal(Visibility.Visible, section.InvalidText.Visibility);
        Assert.False(section.AddButton.IsEnabled);

        section.Input.Text = @"^\d{16}$";
        await Wpf.IdleAsync();
        Assert.NotEqual(Visibility.Visible, section.InvalidText.Visibility);
        Assert.True(section.AddButton.IsEnabled);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ClearingTheHistoryNeedsConfirmation(bool confirm) => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var cleared = 0;
        var window = await OpenAsync(scenario, new SettingsActions { ClearHistory = () => cleared++ }, Storage);

        // 对话框是模态的:按下按钮的调用要等对话框关闭才结束,而点击经由消息队列异步送达,这里的 await 回来时对话框已经在屏幕上
        await Ui.ClickAsync(window.ButtonLabeled(Strings.StorageClearHistory));
        var dialog = Application.Current.Windows.OfType<MessageDialog>().Single();
        Assert.Equal(0, cleared);

        await Ui.ClickAsync(confirm ? dialog.ConfirmButton : dialog.CancelButton);

        Assert.Equal(confirm ? 1 : 0, cleared);
    });

    [Fact]
    public Task ExportingABackupShowsTheResult() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var actions = new SettingsActions { ExportBackup = _ => Task.FromResult<TransferOutcome?>(new TransferOutcome.Exported(8)) };
        var window = await OpenAsync(scenario, actions, Storage);

        await Ui.ClickAsync(window.ButtonLabeled(Strings.StorageExportBackup));

        await UiThread.WaitUntilAsync(() => window.Texts().Contains(UiText.Exported(8)), "the result of the export to be shown");
    });

    [Fact]
    public Task CheckingForUpdatesShowsTheResultAndOffersTheNewVersion() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        using var updates = new UpdatesFixture(scenario) { Answer = () => Task.FromResult<ReleaseInfo?>(UpdatesFixture.Release("0.2.0")) };
        var window = await OpenAsync(scenario, updates.Actions, About);
        var view = window.ButtonLabeled(Strings.AboutViewRelease);
        Assert.False(view.IsVisible, "there is nothing to view before a newer version is found");

        await Ui.ClickAsync(window.ButtonLabeled(Strings.AboutCheckForUpdates));

        Assert.Contains(UiText.Format(Strings.AboutUpdateAvailable, "0.2.0"), window.Texts());
        Assert.True(view.IsVisible);
        await Ui.ClickAsync(view);
        Assert.Equal([new Uri("https://github.com/lyleway/lyleclip/releases/tag/windows-v0.2.0")], updates.Opened);
    });

    [Fact]
    public Task AFailedUpdateCheckIsExplainedAndCanBeRetried() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        using var updates = new UpdatesFixture(scenario) { Answer = () => throw new UpdateCheckException("offline") };
        var window = await OpenAsync(scenario, updates.Actions, About);
        var check = window.ButtonLabeled(Strings.AboutCheckForUpdates);

        await Ui.ClickAsync(check);

        Assert.Contains(Strings.AboutCheckFailed, window.Texts());
        Assert.True(check.IsEnabled, "the user must be able to try again");
    });

    [Fact]
    public Task TheAutomaticCheckSwitchWritesTheSetting() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        using var updates = new UpdatesFixture(scenario);
        var window = await OpenAsync(scenario, updates.Actions, About);
        var box = window.CheckBoxLabeled(Strings.AboutCheckAutomatically);
        Assert.True(box.IsChecked, "automatic checks are on by default");

        await Ui.ClickAsync(box);

        Assert.False(scenario.Settings.Current.ChecksForUpdates);
    });

    [Fact]
    public Task WithoutUpdateStateTheAboutPageHasNoUpdateControls() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        var window = await OpenAsync(scenario, new SettingsActions(), About);

        // 折叠起来的控件连可视树都不进(从没排过版),所以断言"看不到",而不是"找得到但不可见"
        Assert.DoesNotContain(window.Descendants<ButtonBase>(), button => button.IsVisible && button.Content as string == Strings.AboutCheckForUpdates);
        Assert.DoesNotContain(window.Descendants<CheckBox>(), box => box.IsVisible && box.Content as string == Strings.AboutCheckAutomatically);
    });

    private static async Task<SettingsWindow> OpenAsync(Scenario scenario, SettingsActions actions, int page = 0)
    {
        var window = new SettingsWindow(new SettingsViewModel(scenario.Settings, actions), scenario.Icons);
        await Wpf.ShowAsync(window);
        window.Tabs.SelectedIndex = page;
        await Wpf.IdleAsync();
        return window;
    }
}
