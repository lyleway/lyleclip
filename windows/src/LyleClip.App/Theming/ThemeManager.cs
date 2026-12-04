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
    /// <summary>App.xaml 里调色板是合并字典的第一项,换主题就是替换这一项。</summary>
    private const int PaletteSlot = 0;

    private static readonly Uri Light = new("/LyleClip;component/Theming/Palette.Light.xaml", UriKind.Relative);
    private static readonly Uri Dark = new("/LyleClip;component/Theming/Palette.Dark.xaml", UriKind.Relative);

    private readonly SystemTheme _system;
    private readonly ResourceDictionary _resources;

    public ThemeManager(SystemTheme system, ResourceDictionary resources)
    {
        _system = system;
        _resources = resources;
        system.Changed += Apply;
        Apply();
    }

    public bool IsDark => _system.IsDark;

    /// <summary>主题或强调色换过之后触发;已经按旧色值生成的内容(位图、画刷快照)借此重新生成。</summary>
    public event Action? Changed;

    private void Apply()
    {
        _resources.MergedDictionaries[PaletteSlot] = new ResourceDictionary { Source = _system.IsDark ? Dark : Light };
        var accent = Color.FromRgb(Channel(_system.Accent.Red), Channel(_system.Accent.Green), Channel(_system.Accent.Blue));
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
