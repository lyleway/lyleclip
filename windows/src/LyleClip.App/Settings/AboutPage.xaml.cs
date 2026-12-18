using System.Windows;
using System.Windows.Controls;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Settings;

internal sealed partial class AboutPage : UserControl
{
    private const string RepositoryUrl = "https://github.com/lyleway/lyleclip";
    private const string XUrl = "https://x.com/lylewayio";

    public AboutPage()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
            UpdateBlock.Visibility = (e.NewValue as SettingsViewModel)?.Updates is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnOpenRepository(object sender, RoutedEventArgs e) => ShellActions.OpenLink(RepositoryUrl);

    private void OnOpenX(object sender, RoutedEventArgs e) => ShellActions.OpenLink(XUrl);
}
