using System.Text.RegularExpressions;
using System.Windows;

namespace LyleClip.App.Tests;

public partial class ResourceTests
{
    /// <summary>XAML 里引用资源的写法,以及代码里按字符串键引用的写法。</summary>
    [GeneratedRegex(@"\{(?:Dynamic|Static)Resource\s+(?:ResourceKey=)?([^\s,}{]+)")]
    private static partial Regex XamlReference();

    [GeneratedRegex(@"(?:SetResourceReference\([^,]+,\s*|FindResource\()\s*""([^""]+)""\s*[,)]")]
    private static partial Regex CodeReference();

    [GeneratedRegex(@"x:Key=""([^""]+)""")]
    private static partial Regex Definition();

    [Fact]
    public Task BothPalettesDefineTheSameResources() => Wpf.RunAsync(() =>
    {
        var light = LoadPalette("Light");
        var dark = LoadPalette("Dark");
        Assert.Equal(Describe(light), Describe(dark));
    });

    /// <summary>
    /// 每个被引用的资源键都有定义。键写错了,界面不报错:颜色退回默认值,文字可能变成看不见的黑底黑字。
    /// 运行时才拼出的键(语法高亮的各种颜色)由渲染测试覆盖。
    /// </summary>
    [Fact]
    public Task EveryReferencedResourceIsDefined() => Wpf.RunAsync(() =>
    {
        var missing = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var (path, text) in Sources("*.xaml"))
        {
            var local = Definition().Matches(text).Select(match => match.Groups[1].Value).ToHashSet();
            foreach (var key in XamlReference().Matches(text).Select(match => match.Groups[1].Value))
            {
                if (!local.Contains(key) && Application.Current.TryFindResource(key) is null) missing.Add($"{path}: {key}");
            }
        }
        foreach (var (path, text) in Sources("*.cs"))
        {
            foreach (var key in CodeReference().Matches(text).Select(match => match.Groups[1].Value))
            {
                if (Application.Current.TryFindResource(key) is null) missing.Add($"{path}: {key}");
            }
        }
        Assert.True(missing.Count == 0, $"Resources are referenced but never defined:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    });

    /// <summary>
    /// 样式、画刷这类资源在第一次被取用时才真正创建,写错的属性名(比如给 Setter 指定了一个不是依赖属性的属性)
    /// 要到那时才报错,而且只有用到它的窗口会崩。这里把每一项都取一遍。
    /// </summary>
    [Fact]
    public Task EveryResourceCanBeCreated() => Wpf.RunAsync(() =>
    {
        var failures = new List<string>();
        foreach (var (name, dictionary) in new[] { ("Palette.Light", LoadPalette("Light")), ("Palette.Dark", LoadPalette("Dark")), ("Styles", Load("Styles")) })
        {
            foreach (var key in dictionary.Keys.Cast<object>())
            {
                try
                {
                    Assert.NotNull(dictionary[key]);
                }
                catch (Exception error)
                {
                    failures.Add($"{name}: {key}: {(error.InnerException ?? error).Message}");
                }
            }
        }
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    });

    private static ResourceDictionary Load(string name) => new() { Source = new Uri($"/LyleClip;component/Theming/{name}.xaml", UriKind.Relative) };

    private static ResourceDictionary LoadPalette(string name) =>
        Load($"Palette.{name}");

    /// <summary>键与值的类型:换了主题,每个键仍要是同一种资源(颜色还是画刷),引用它的地方才不会出错。</summary>
    private static string[] Describe(ResourceDictionary palette) =>
        [.. palette.Keys.Cast<object>().Select(key => $"{key}: {palette[key]!.GetType().Name}").Order(StringComparer.Ordinal)];

    /// <summary>应用项目里的源文件,路径相对于项目目录。测试在解决方案目录之外运行时找不到它们,直接失败而不是静默通过。</summary>
    private static IEnumerable<(string Path, string Text)> Sources(string pattern)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "LyleClip.slnx"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var project = Path.Combine(directory.FullName, "src", "LyleClip.App");
        return Directory.EnumerateFiles(project, pattern, SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(path => (Path.GetRelativePath(project, path), File.ReadAllText(path)));
    }
}
