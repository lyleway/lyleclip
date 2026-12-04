using System.Windows;
using LyleClip.Presentation;

namespace LyleClip.App.Dialogs;

/// <summary>全新安装后第一次启动的欢迎窗口:告诉用户怎么唤出面板。</summary>
internal sealed partial class WelcomeWindow : Window
{
    public WelcomeWindow(string shortcut)
    {
        InitializeComponent();
        Message.Text = UiText.Format(Strings.WelcomeMessage, shortcut);
    }

    private void OnGetStarted(object sender, RoutedEventArgs e) => Close();
}
