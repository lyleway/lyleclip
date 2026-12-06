using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Dialogs;
using LyleClip.App.Overlay;
using LyleClip.App.Settings;
using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Updates;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 每个窗口在明、暗两种主题下都能创建、显示并渲染:XAML 能解析、绑定与资源键没有写错、内容没有被截断。
/// 截图留作人工核对。
/// </summary>
public class WindowRenderTests
{
    private static readonly AppIdentity[] Apps =
    [
        new("chrome.exe", "Google Chrome"),
        new("code.exe", "Visual Studio Code"),
        new("winword.exe", "Microsoft Word"),
    ];

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task WelcomeWindowRenders(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        var window = new WelcomeWindow("Win + Alt + V");
        await Wpf.ShowAsync(window);
        Assert.Contains("Win + Alt + V", window.Message.Text, StringComparison.Ordinal);
        Shots.Save($"welcome-{Appearance.Name(dark, language)}", window);
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task SettingsWindowRendersEveryPage(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        using var scenario = new Scenario();
        using var updates = new UpdatesFixture(scenario);
        var actions = new SettingsActions { RunningApps = () => Apps, KnownApps = () => Apps, Updates = updates.Model };
        var window = new SettingsWindow(new SettingsViewModel(scenario.Settings, actions), scenario.Icons);
        await Wpf.ShowAsync(window);
        string[] pages = ["general", "shortcuts", "exclusions", "storage", "about"];
        for (var index = 0; index < pages.Length; index++)
        {
            window.Tabs.SelectedIndex = index;
            await Wpf.IdleAsync();
            Display.AssertSound($"settings page {pages[index]}");
            Shots.Save($"settings-{pages[index]}-{Appearance.Name(dark, language)}", window);
        }
    });

    /// <summary>"关于"页的检查更新一行说的每一种话:还没检查、正在检查、有新版本、已是最新、没检查成。</summary>
    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task AboutPageRendersEveryUpdateState(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        using var scenario = new Scenario();
        using var updates = new UpdatesFixture(scenario);
        var window = new SettingsWindow(new SettingsViewModel(scenario.Settings, updates.Actions), scenario.Icons);
        await Wpf.ShowAsync(window);
        window.Tabs.SelectedIndex = 4;
        await Wpf.IdleAsync();
        var check = window.ButtonLabeled(Strings.AboutCheckForUpdates);

        void Capture(string state)
        {
            Display.AssertSound($"about page, {state}");
            Shots.Save($"about-{state}-{Appearance.Name(dark, language)}", window);
        }

        Capture("idle");

        var answer = new TaskCompletionSource<ReleaseInfo?>();
        updates.Answer = () => answer.Task;
        await Ui.ClickAsync(check);
        Capture("checking");

        answer.SetResult(UpdatesFixture.Release("0.2.0"));
        await Wpf.IdleAsync();
        Capture("available");

        updates.Answer = () => Task.FromResult<ReleaseInfo?>(null);
        await Ui.ClickAsync(check);
        Capture("up-to-date");

        updates.Answer = () => throw new UpdateCheckException("offline");
        await Ui.ClickAsync(check);
        Capture("failed");
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task EditorsRender(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        using var scenario = new Scenario();
        var windows = new (string Name, Window Window)[]
        {
            ("editor-new-text", new TextEditorWindow(Strings.EditorNewTextClip, TextEditorModel.ForNewClip(), _ => { })),
            ("editor-text", new TextEditorWindow(Strings.EditorEditText, TextEditorModel.ForExistingText(Scenario.LongText), _ => { })),
            ("editor-title", new TitleEditorWindow("Release checklist", _ => { })),
            ("editor-list", new ListEditorWindow(Strings.EditorNewList, new ListEditorModel("Work", ListColor.Blue), () => { })),
            ("editor-smart-list", new ListEditorWindow(Strings.EditorNewSmartList, SmartList(scenario), () => { })),
        };
        foreach (var (name, window) in windows)
        {
            await Wpf.ShowAsync(window);
            Display.AssertSound(name);
            Shots.Save($"{name}-{Appearance.Name(dark, language)}", window);
            window.Close();
        }
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task ConfirmationDialogRenders(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        // 对话框是模态的:显示它的调用在关闭之前不会返回,所以不等待
        _ = Wpf.Dispatcher.InvokeAsync(() => MessageDialog.Confirm(null, Strings.ClearHistoryTitle, Strings.ClearHistoryMessage, Strings.ClearHistoryConfirm));
        await Wpf.IdleAsync();
        var dialog = Application.Current.Windows.OfType<MessageDialog>().Single();
        Shots.Save($"dialog-confirm-{Appearance.Name(dark, language)}", dialog);
        Assert.Contains(Strings.ClearHistoryTitle, dialog.Texts());
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task ClipboardViewerRenders(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        Clipboard.SetText("Hello from the clipboard viewer test");
        var window = new ClipboardViewerWindow();
        await Wpf.ShowAsync(window);
        Shots.Save($"viewer-{Appearance.Name(dark, language)}", window);
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task ToastRenders(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        var toast = new ToastWindow();
        // 一条要折成两行的长提示,与一条一行放得下的短提示
        foreach (var (name, message) in new[] { ("long", Strings.PanelManualPasteNeeded), ("short", Strings.PanelPasteFailed) })
        {
            toast.Display(message);
            await Wpf.IdleAsync();
            Display.AssertSound($"{name} toast");
            Shots.Save($"toast-{name}-{Appearance.Name(dark, language)}", toast);
        }
    });

    private static SmartListEditorModel SmartList(Scenario scenario)
    {
        var list = scenario.Store.CreateList(
            "Documents from Word",
            ListColor.Purple,
            new SmartListRules
            {
                Match = SmartMatch.Any,
                Conditions = [new SmartCondition.SourceApp("winword.exe"), new SmartCondition.ContentType(ClipKind.File), new SmartCondition.TextContains("release")],
            });
        return new SmartListEditorModel(list, Apps);
    }
}
