using System.Windows;
using System.Windows.Media;
using LyleClip.Core.Clips;
using LyleClip.Platform.Shell;

namespace LyleClip.App.Theming;

/// <summary>
/// 把系统的明暗主题与强调色落到应用资源上:换一份调色板字典,界面里所有 DynamicResource 引用随之刷新。
/// 标准控件(设置窗口里的复选框、下拉框)的外观由 Fluent 主题自己跟随系统,这里只管我们自绘的部分。
/// </summary>
internal sealed class ThemeManager
{
    private static readonly Uri Light = new("/LyleClip;component/Theming/Palette.Light.xaml", UriKind.Relative);
    private static readonly Uri Dark = new("/LyleClip;component/Theming/Palette.Dark.xaml", UriKind.Relative);

    private readonly ResourceDictionary _resources;

    /// <summary>当前生效的调色板。系统主题的字典也合并在同一个集合里,不能靠固定下标找它。</summary>
    private ResourceDictionary _palette;

    public ThemeManager(SystemTheme system, ResourceDictionary resources)
    {
        _resources = resources;
        _palette = resources.MergedDictionaries.Single(dictionary => dictionary.Source?.OriginalString.Contains("Palette.", StringComparison.Ordinal) == true);
        system.Changed += () => Apply(system.IsDark, system.Accent);
        Apply(system.IsDark, system.Accent);
    }

    public bool IsDark { get; private set; }

    /// <summary>主题或强调色换过之后触发;已经按旧色值生成的内容(位图、画刷快照)借此重新生成。</summary>
    public event Action? Changed;

    /// <summary>按给定的明暗与强调色换调色板。启动与系统主题变化时取自系统;测试直接指定,才能覆盖两种主题。</summary>
    public void Apply(bool isDark, RgbaColor accentColor)
    {
        IsDark = isDark;
        var next = new ResourceDictionary { Source = isDark ? Dark : Light };
        _resources.MergedDictionaries[_resources.MergedDictionaries.IndexOf(_palette)] = next;
        _palette = next;
        var accent = Color.FromRgb(Channel(accentColor.Red), Channel(accentColor.Green), Channel(accentColor.Blue));
        _resources["AccentColor"] = accent;
        _resources["AccentBrush"] = Frozen(accent);
        Changed?.Invoke();
    }

    private static byte Channel(double value) => (byte)Math.Round(value * 255);

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

/// <summary>用户列表的八种颜色,与 macOS 版取同一组色值。</summary>
internal static class ListColors
{
    private static readonly Dictionary<ListColor, Color> Colors = new()
    {
        [ListColor.Cyan] = Rgb(0.10, 0.62, 0.86),
        [ListColor.Blue] = Rgb(0.12, 0.43, 0.93),
        [ListColor.Purple] = Rgb(0.42, 0.25, 0.90),
        [ListColor.Pink] = Rgb(0.90, 0.22, 0.78),
        [ListColor.Red] = Rgb(0.90, 0.25, 0.25),
        [ListColor.Orange] = Rgb(0.93, 0.52, 0.10),
        [ListColor.Green] = Rgb(0.16, 0.67, 0.35),
        [ListColor.Gray] = Rgb(0.45, 0.47, 0.52),
    };

    public static Color Of(ListColor color) => Colors[color];

    public static SolidColorBrush Brush(ListColor color, double opacity = 1)
    {
        var brush = new SolidColorBrush(Colors[color]) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static Color Rgb(double red, double green, double blue) =>
        Color.FromRgb((byte)Math.Round(red * 255), (byte)Math.Round(green * 255), (byte)Math.Round(blue * 255));
}
