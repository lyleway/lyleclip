using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Controls;

/// <summary>枚举值转成本地化的显示名,下拉框与提示文字的每一项用它显示文字。</summary>
internal sealed class UiNames : IValueConverter
{
    public static UiNames Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        ConditionField field => UiText.FieldName(field),
        DatePeriod period => UiText.PeriodName(period),
        ClipKind kind => UiText.KindName(kind),
        SmartMatch match => UiText.MatchName(match),
        ListColor color => UiText.ColorName(color),
        _ => throw new ArgumentOutOfRangeException(nameof(value)),
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>列表颜色转成画刷,颜色选择器的圆点用它填色。</summary>
internal sealed class ListColorBrushes : IValueConverter
{
    public static ListColorBrushes Instance { get; } = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ListColor color ? Theming.ListColors.Brush(color) : Brushes.Transparent;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
