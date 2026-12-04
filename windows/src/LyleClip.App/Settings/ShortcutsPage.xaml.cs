using System.Windows;
using System.Windows.Controls;
using LyleClip.Presentation;

namespace LyleClip.App.Settings;

internal sealed partial class ShortcutsPage : UserControl
{
    public ShortcutsPage() => InitializeComponent();

    private void OnRestoreDefaults(object sender, RoutedEventArgs e) => ((SettingsViewModel)DataContext).RestoreDefaultShortcuts();
}
