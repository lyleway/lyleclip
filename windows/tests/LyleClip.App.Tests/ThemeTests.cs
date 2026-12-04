using System.Windows;

namespace LyleClip.App.Tests;

public class ThemeTests
{
    /// <summary>
    /// 系统切换明暗时,WPF 自己换 Fluent 主题的资源。应用的样式与调色板与它合并在同一个集合里,
    /// 换主题之后它们必须原样保留,否则整个界面会失去样式。
    /// </summary>
    [Fact]
    public Task SwitchingTheFluentThemeKeepsTheAppResources() => Wpf.RunAsync(() =>
    {
        var trace = new List<string> { $"initial: {Merged()}" };
        foreach (var mode in new[] { ThemeMode.Dark, ThemeMode.Light, ThemeMode.Dark })
        {
            Application.Current.ThemeMode = mode;
            trace.Add($"{mode}: {Merged()}");
        }
        var report = string.Join(Environment.NewLine, trace);
        Assert.True(Application.Current.TryFindResource("FormWindow") is not null, $"The app styles were lost{Environment.NewLine}{report}");
        Assert.True(Application.Current.TryFindResource("TextPrimary") is not null, $"The palette was lost{Environment.NewLine}{report}");
    });

    [Fact]
    public Task EveryStyleIsFoundInTheApplicationResources() => Wpf.RunAsync(() =>
    {
        var styles = new ResourceDictionary { Source = new Uri("/LyleClip;component/Theming/Styles.xaml", UriKind.Relative) };
        var report = styles.Keys.Cast<object>()
            .Select(key => $"{key}: standalone={Describe(styles[key])}, application={Describe(Application.Current.TryFindResource(key))}")
            .ToList();
        report.Add($"theme mode: {Application.Current.ThemeMode.Value}; merged: {Merged()}");
        Assert.True(report.All(line => !line.Contains("application=null", StringComparison.Ordinal)), string.Join(Environment.NewLine, report));
    });

    private static string Describe(object? value) => value?.GetType().Name ?? "null";

    private static string Merged() =>
        string.Join(" | ", Application.Current.Resources.MergedDictionaries.Select(dictionary => dictionary.Source?.OriginalString ?? "(no source)"));
}
