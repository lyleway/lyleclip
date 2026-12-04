using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Panel;
using LyleClip.App.Preview;
using LyleClip.Core.Clips;
using LyleClip.Platform.Input;

namespace LyleClip.App.Tests;

/// <summary>预览气泡对每一种内容都排版正常,窗口的大小始终刚好容下内容。</summary>
public class PreviewBubbleTests
{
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
            var bubble = await SettledBubbleAsync(kind);
            Display.AssertSound($"preview of a {kind} clip");
            Shots.Save($"preview-{kind.ToString().ToLowerInvariant()}-{Appearance.Name(dark, language)}", bubble);
            if (PreviewFit.Problem(bubble, $"a {kind} clip") is { } problem) problems.Add(problem);
        }

        // 一整段长文字:气泡要在最大尺寸内排下它,多出的部分可以滚动
        scenario.Model.Select(scenario.Model.Items.First(item => item.Preview.StartsWith("Meeting notes", StringComparison.Ordinal)));
        var longBubble = await SettledBubbleAsync(ClipKind.Text);
        Display.AssertSound("preview of the long text");
        Shots.Save($"preview-longtext-{Appearance.Name(dark, language)}", longBubble);
        if (PreviewFit.Problem(longBubble, "the long text") is { } longProblem) problems.Add(longProblem);

        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems));
    });

    /// <summary>
    /// 换到 DPI 不同的屏幕、切换主题时,WPF 会把整棵树从头量一遍。
    /// 气泡的轮廓只是背景,不能因此越量越大。
    /// </summary>
    [Fact]
    public Task ABubbleMeasuredAgainFromScratchKeepsItsSize() => Wpf.RunAsync(async () =>
    {
        using var scenario = new Scenario();
        scenario.SeedSamples();
        using var foreground = new ForegroundTracker();
        using var panel = new PanelController(scenario.Services, Wpf.Theme, foreground);
        panel.Show(atCursor: false);
        scenario.Model.Select(scenario.Model.Items.First(item => item.Kind == ClipKind.Text));
        scenario.Model.IsPreviewing = true;
        var bubble = await SettledBubbleAsync(ClipKind.Text);

        const int rounds = 6;
        for (var round = 0; round < rounds; round++)
        {
            foreach (var element in bubble.Descendants<UIElement>().ToList()) element.InvalidateMeasure();
            await Wpf.IdleAsync();
        }

        Assert.Null(PreviewFit.Problem(bubble, $"a text clip measured again {rounds} times"));
    });

    /// <summary>预览的气泡显示出来、内容排完版之后的样子。图片在后台解码,解码完内容才变大,窗口要跟着变大。</summary>
    private static async Task<PreviewWindow> SettledBubbleAsync(ClipKind kind)
    {
        await Wpf.IdleAsync();
        var bubble = Application.Current.Windows.OfType<PreviewWindow>().Single();
        await UiThread.WaitUntilAsync(() => bubble.IsVisible, $"the preview of a {kind} clip to be on screen");
        if (kind == ClipKind.Image)
        {
            await UiThread.WaitUntilAsync(() => bubble.Descendants<Image>().Any(image => image.IsVisible && image.Source is not null), "the preview image to be decoded");
        }
        await Wpf.IdleAsync();
        return bubble;
    }
}
