using System.Windows;
using System.Windows.Controls;

namespace LyleClip.App.Controls;

/// <summary>设置里的一行:左边是说明文字,右边是作为内容的操作控件。外观在 Styles.xaml。</summary>
internal sealed class SettingRow : ContentControl
{
    public static readonly DependencyProperty LabelProperty =
        DependencyProperty.Register(nameof(Label), typeof(string), typeof(SettingRow), new PropertyMetadata(""));

    static SettingRow() =>
        DefaultStyleKeyProperty.OverrideMetadata(typeof(SettingRow), new FrameworkPropertyMetadata(typeof(SettingRow)));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }
}
