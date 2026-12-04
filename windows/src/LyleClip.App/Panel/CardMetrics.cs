using System.Windows;
using System.Windows.Controls;
using LyleClip.Core.Settings;

namespace LyleClip.App.Panel;

/// <summary>三种列表样式的卡片尺寸。数值与 macOS 版一致,单位是界面单位(DIP)。</summary>
internal sealed record CardMetrics(
    double IconSize,
    double IconGap,
    Dock IconDock,
    double FontSize,
    int Lines,
    double VerticalPadding,
    double MinHeight,
    double? FixedHeight,
    Thickness ColumnMargin,
    double ImageMaxHeight,
    bool ShowsDate,
    VerticalAlignment ShortcutAlignment)
{
    public const double HorizontalPadding = 14;

    private static readonly CardMetrics CardsStyle = new(
        IconSize: 28, IconGap: 12, IconDock: Dock.Left, FontSize: 12.5, Lines: 2, VerticalPadding: 12, MinHeight: 72, FixedHeight: null,
        ColumnMargin: new Thickness(0, 0, 12, 0), ImageMaxHeight: 84, ShowsDate: true, ShortcutAlignment: VerticalAlignment.Bottom);

    // 右侧留出的宽度要容得下 "Ctrl+9" 这样的提示
    private static readonly CardMetrics CompactStyle = new(
        IconSize: 18, IconGap: 10, IconDock: Dock.Left, FontSize: 12, Lines: 1, VerticalPadding: 8, MinHeight: 38, FixedHeight: null,
        ColumnMargin: new Thickness(0, 0, 44, 0), ImageMaxHeight: 0, ShowsDate: false, ShortcutAlignment: VerticalAlignment.Center);

    // 网格每格高度由内容决定时同一行会参差不齐,固定高度才整齐
    private static readonly CardMetrics GridStyle = new(
        IconSize: 16, IconGap: 6, IconDock: Dock.Top, FontSize: 11, Lines: 3, VerticalPadding: 12, MinHeight: 0, FixedHeight: 104,
        ColumnMargin: new Thickness(0, 0, 0, 12), ImageMaxHeight: 52, ShowsDate: false, ShortcutAlignment: VerticalAlignment.Bottom);

    public static CardMetrics For(ListStyle style) => style switch
    {
        ListStyle.Cards => CardsStyle,
        ListStyle.Compact => CompactStyle,
        ListStyle.Grid => GridStyle,
        _ => throw new ArgumentOutOfRangeException(nameof(style)),
    };
}
