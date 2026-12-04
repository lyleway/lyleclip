using LyleClip.App.Panel;
using LyleClip.Core.Settings;
using LyleClip.Platform.Input;

namespace LyleClip.App.Tests;

/// <summary>面板在三种列表样式、两种主题下都能显示出每一种内容。</summary>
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
}
