using System.Globalization;
using System.Windows.Data;
using LyleClip.App.Imaging;

namespace LyleClip.App.Controls;

/// <summary>应用标识转成它的图标;没有保存过图标时为 null,界面改显示通用符号。</summary>
internal sealed class AppIconConverter : IValueConverter
{
    /// <summary>XAML 里创建转换器时拿不到图标仓库,由页面在创建之后交给它。</summary>
    public AppIconStore? Store { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string appId ? Store?.Get(appId) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
