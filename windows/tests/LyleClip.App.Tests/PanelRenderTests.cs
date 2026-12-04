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
    /// <summary>三种列表样式,每种都在各个外观下各来一遍。</summary>
    public static TheoryData<ListStyle, bool, string> EveryStyleInEveryAppearance
    {
        get
        {
            var data = new TheoryData<ListStyle, bool, string>();
            foreach (var style in Enum.GetValues<ListStyle>())
            {
                foreach (var (dark, language) in Appearance.Combinations) data.Add(style, dark, language);
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(EveryStyleInEveryAppearance))]
    public Task PanelShowsEveryKindOfClip(ListStyle style, bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        using var scenario = new Scenario();
        scenario.Settings.Update(settings => settings with { ListStyle = style });
        scenario.SeedSamples();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        Assert.True(panel.IsVisible);
        Assert.NotEmpty(panel.Window.List.Descendants<ClipCard>());
        Shots.Save($"panel-{style.ToString().ToLowerInvariant()}-{Appearance.Name(dark, language)}", panel.Window);
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task PanelWithoutHistoryExplainsWhatToDo(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        using var scenario = new Scenario();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        Assert.Empty(panel.Window.List.Descendants<ClipCard>());
        Shots.Save($"panel-empty-{Appearance.Name(dark, language)}", panel.Window);
    });

    [Theory]
    [MemberData(nameof(Appearance.All), MemberType = typeof(Appearance))]
    public Task PreviewBubbleRendersEveryKind(bool dark, string language) => Wpf.RunAsync(async () =>
    {
        Wpf.Use(dark, language);
        using var scenario = new Scenario();
        scenario.SeedSamples();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        await Wpf.IdleAsync();

        // 每一种都先存好截图再汇总问题,一次运行就能看全
        List<string> problems = [];
        foreach (var kind in Enum.GetValues<ClipKind>())
        {
            scenario.Model.IsPreviewing = false;
            scenario.Model.Select(scenario.Model.Items.First(item => item.Kind == kind));
            scenario.Model.IsPreviewing = true;
            await Wpf.IdleAsync();
            var bubble = Application.Current.Windows.OfType<PreviewWindow>().Single();
            await UiThread.WaitUntilAsync(() => bubble.IsVisible, $"the preview of a {kind} clip to be on screen");
            Display.AssertSound($"preview of a {kind} clip");
            Shots.Save($"preview-{kind.ToString().ToLowerInvariant()}-{Appearance.Name(dark, language)}", bubble);
            if (PreviewFit.Problem(bubble, $"a {kind} clip") is { } problem) problems.Add(problem);
        }

        // 一整段长文字:气泡要在最大尺寸内排下它,多出的部分可以滚动
        scenario.Model.Select(scenario.Model.Items.First(item => item.Preview.StartsWith("Meeting notes", StringComparison.Ordinal)));
        await Wpf.IdleAsync();
        var longBubble = Application.Current.Windows.OfType<PreviewWindow>().Single();
        await UiThread.WaitUntilAsync(() => longBubble.IsVisible, "the preview of the long text to be on screen");
        Display.AssertSound("preview of the long text");
        Shots.Save($"preview-longtext-{Appearance.Name(dark, language)}", longBubble);
        if (PreviewFit.Problem(longBubble, "the long text") is { } longProblem) problems.Add(longProblem);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    });
}
