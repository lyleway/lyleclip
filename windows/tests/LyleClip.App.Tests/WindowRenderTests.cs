using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Dialogs;
using LyleClip.App.Overlay;
using LyleClip.App.Settings;
using LyleClip.Core;
using LyleClip.Core.Clips;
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
    [InlineData(false)]
    [InlineData(true)]
    public Task WelcomeWindowRenders(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        var window = new WelcomeWindow("Win + Alt + V");
        await Wpf.ShowAsync(window);
        Assert.Contains("Win + Alt + V", window.Message.Text, StringComparison.Ordinal);
        Shots.Save($"welcome-{Shots.Theme(dark)}", window);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SettingsWindowRendersEveryPage(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        using var scenario = new Scenario();
        var actions = new SettingsActions { RunningApps = () => Apps, KnownApps = () => Apps };
        var window = new SettingsWindow(new SettingsViewModel(scenario.Settings, actions), scenario.Icons);
        await Wpf.ShowAsync(window);
        string[] pages = ["general", "shortcuts", "exclusions", "storage", "about"];
        for (var index = 0; index < pages.Length; index++)
        {
            window.Tabs.SelectedIndex = index;
            await Wpf.IdleAsync();
            Shots.Save($"settings-{pages[index]}-{Shots.Theme(dark)}", window);
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EditorsRender(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        using var scenario = new Scenario();
        var windows = new (string Name, Window Window)[]
        {
            ("editor-new-text", new TextEditorWindow("New text clip", TextEditorModel.ForNewClip(), _ => { })),
            ("editor-text", new TextEditorWindow("Edit text", TextEditorModel.ForExistingText(Scenario.LongText), _ => { })),
            ("editor-title", new TitleEditorWindow("Release checklist", _ => { })),
            ("editor-list", new ListEditorWindow("New list", new ListEditorModel("Work", ListColor.Blue), () => { })),
            ("editor-smart-list", new ListEditorWindow("New smart list", SmartList(scenario), () => { })),
        };
        foreach (var (name, window) in windows)
        {
            await Wpf.ShowAsync(window);
            Shots.Save($"{name}-{Shots.Theme(dark)}", window);
            window.Close();
        }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ConfirmationDialogRenders(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        // 对话框是模态的:显示它的调用在关闭之前不会返回,所以不等待
        _ = Wpf.Dispatcher.InvokeAsync(() => MessageDialog.Confirm(null, "Delete all history?", "This cannot be undone.", "Delete"));
        await Wpf.IdleAsync();
        var dialog = Application.Current.Windows.OfType<MessageDialog>().Single();
        Shots.Save($"dialog-confirm-{Shots.Theme(dark)}", dialog);
        Assert.Contains("Delete all history?", dialog.Texts());
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ClipboardViewerRenders(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        Clipboard.SetText("Hello from the clipboard viewer test");
        var window = new ClipboardViewerWindow();
        await Wpf.ShowAsync(window);
        Shots.Save($"viewer-{Shots.Theme(dark)}", window);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ToastRenders(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        var toast = new ToastWindow();
        toast.Display("The paste could not be sent. Press Ctrl+V to paste.");
        await Wpf.IdleAsync();
        Shots.Save($"toast-{Shots.Theme(dark)}", toast);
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
