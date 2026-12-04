using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Dialogs;
using LyleClip.Presentation;

namespace LyleClip.App.Settings;

internal sealed partial class StoragePage : UserControl
{
    public StoragePage() => InitializeComponent();

    private SettingsViewModel Model => (SettingsViewModel)DataContext;

    private void OnShowDataFolder(object sender, RoutedEventArgs e) => Model.RevealDataFolder();

    /// <summary>清空无法撤销,确认后才交给设置模型执行。</summary>
    private void OnClearHistory(object sender, RoutedEventArgs e)
    {
        if (MessageDialog.Confirm(Window.GetWindow(this), Strings.ClearHistoryTitle, Strings.ClearHistoryMessage, Strings.ClearHistoryConfirm))
        {
            Model.ClearHistory();
        }
    }
}
