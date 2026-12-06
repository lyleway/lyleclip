using System.Windows;
using System.Windows.Controls;
using LyleClip.Presentation;

namespace LyleClip.App.Settings;

internal sealed partial class AboutPage : UserControl
{
    public AboutPage()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
            UpdateBlock.Visibility = (e.NewValue as SettingsViewModel)?.Updates is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
