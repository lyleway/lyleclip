using System.Windows;
using LyleClip.App.Panel;
using LyleClip.App.Preview;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.DesktopKit;
using LyleClip.Platform.Input;

namespace LyleClip.App.Tests;

/// <summary>面板在三种列表样式、两种主题下都能显示出每一种内容;预览气泡对每一种内容都排版正常。</summary>
public class PanelRenderTests
{
    [Theory]
    [InlineData(ListStyle.Cards, false)]
    [InlineData(ListStyle.Cards, true)]
    [InlineData(ListStyle.Compact, false)]
    [InlineData(ListStyle.Compact, true)]
    [InlineData(ListStyle.Grid, false)]
    [InlineData(ListStyle.Grid, true)]
    public Task PanelShowsEveryKindOfClip(ListStyle style, bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        using var scenario = new Scenario();
        scenario.Settings.Update(settings => settings with { ListStyle = style });
        scenario.SeedSamples();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        Assert.True(panel.IsVisible);
        Assert.NotEmpty(panel.Window.List.Descendants<ClipCard>());
        Shots.Save($"panel-{style.ToString().ToLowerInvariant()}-{Shots.Theme(dark)}", panel.Window);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PanelWithoutHistoryExplainsWhatToDo(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        using var scenario = new Scenario();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        Assert.Empty(panel.Window.List.Descendants<ClipCard>());
        Shots.Save($"panel-empty-{Shots.Theme(dark)}", panel.Window);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task PreviewBubbleRendersEveryKind(bool dark) => Wpf.RunAsync(async () =>
    {
        Wpf.UseTheme(dark);
        using var scenario = new Scenario();
        scenario.SeedSamples();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        foreach (var kind in Enum.GetValues<ClipKind>())
        {
            scenario.Model.IsPreviewing = false;
            scenario.Model.Select(scenario.Model.Items.First(item => item.Kind == kind));
            scenario.Model.IsPreviewing = true;
            await Wpf.IdleAsync();
            var bubble = Application.Current.Windows.OfType<PreviewWindow>().Single();
            await UiThread.WaitUntilAsync(() => bubble.IsVisible, $"the preview of a {kind} clip to be on screen");
            Shots.Save($"preview-{kind.ToString().ToLowerInvariant()}-{Shots.Theme(dark)}", bubble);
        }

        // 一整段长文字:气泡要在最大尺寸内排下它,多出的部分可以滚动
        scenario.Model.Select(scenario.Model.Items.First(item => item.Preview.StartsWith("Meeting notes", StringComparison.Ordinal)));
        await Wpf.IdleAsync();
        var longBubble = Application.Current.Windows.OfType<PreviewWindow>().Single();
        await UiThread.WaitUntilAsync(() => longBubble.IsVisible, "the preview of the long text to be on screen");
        Shots.Save($"preview-longtext-{Shots.Theme(dark)}", longBubble);
    });
}
