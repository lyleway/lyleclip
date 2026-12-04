using System.Windows;
using System.Windows.Media;
using LyleClip.Core.Clips;

namespace LyleClip.App.Panel;

/// <summary>
/// 一种颜色的来源:随主题变化的资源(切换明暗时自动刷新),或固定的画刷(代码卡片的深色底、颜色卡片的颜色本身)。
/// </summary>
internal readonly record struct Paint(string? ResourceKey, Brush? Fixed)
{
    public static Paint Resource(string key) => new(key, null);

    public static Paint Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return new Paint(null, brush);
    }

    public void Apply(FrameworkElement target, DependencyProperty property)
    {
        if (ResourceKey is { } key) target.SetResourceReference(property, key);
        else target.SetValue(property, Fixed);
    }
}

/// <summary>卡片配色:随内容类型变化。代码卡片是深色底,颜色卡片用颜色本身作底、按亮度选黑字或白字。</summary>
internal sealed record CardPalette(Paint Background, Paint Primary, Paint Secondary, Paint Meta)
{
    private static readonly CardPalette Default = new(
        Paint.Resource("CardFill"), Paint.Resource("TextPrimary"), Paint.Resource("TextSecondary"), Paint.Resource("TextSecondary"));

    private static readonly CardPalette Code = new(
        Paint.Resource("CodeBackground"), Paint.Resource("CodePrimary"), Paint.Resource("CodeSecondary"), Paint.Resource("CodeMeta"));

    private static readonly CardPalette OnLight = Tinted(Color.FromArgb(0xC7, 0, 0, 0), Color.FromArgb(0x8C, 0, 0, 0));
    private static readonly CardPalette OnDark = Tinted(Color.FromArgb(0xE0, 255, 255, 255), Color.FromArgb(0xA6, 255, 255, 255));

    public static CardPalette For(ClipItem item)
    {
        switch (item.Kind)
        {
            case ClipKind.Code:
                return Code;
            case ClipKind.Color when ColorParser.Parse(item.Preview) is { } color:
                var fill = Paint.Solid(Color.FromArgb(Channel(color.Alpha), Channel(color.Red), Channel(color.Green), Channel(color.Blue)));
                var text = color.PrefersDarkText ? OnLight : OnDark;
                return text with { Background = fill };
            default:
                return Default;
        }
    }

    private static CardPalette Tinted(Color primary, Color secondary) =>
        new(default, Paint.Solid(primary), Paint.Solid(secondary), Paint.Solid(secondary));

    private static byte Channel(double value) => (byte)Math.Round(value * 255);
}
