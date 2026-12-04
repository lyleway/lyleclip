using System.Windows;
using LyleClip.Presentation;

namespace LyleClip.App.Dialogs;

/// <summary>模态的确认框与提示框。按钮文字取自应用的界面语言,系统的 MessageBox 跟随的是系统语言。</summary>
internal sealed partial class MessageDialog : Window
{
    private MessageDialog(Window? owner, string heading, string? body, string? confirmText)
    {
        InitializeComponent();
        Owner = owner;
        if (owner is not null) WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = owner is null;
        Heading.Text = heading;
        Body.Text = body ?? "";
        Body.Visibility = string.IsNullOrEmpty(body) ? Visibility.Collapsed : Visibility.Visible;
        // 没有确认按钮时是单纯的提示:唯一的按钮是"关闭"
        CancelButton.Content = confirmText is null ? Strings.Close : Strings.Cancel;
        ConfirmButton.Content = confirmText;
        ConfirmButton.Visibility = confirmText is null ? Visibility.Collapsed : Visibility.Visible;
        Loaded += (_, _) => WindowCoordinator.Raise(this);
    }

    /// <summary>用户确认了才返回 true;关闭窗口或点取消都是 false。</summary>
    public static bool Confirm(Window? owner, string heading, string body, string confirmText) =>
        new MessageDialog(owner, heading, body, confirmText).ShowDialog() == true;

    public static void Notify(Window? owner, string message) => new MessageDialog(owner, message, null, null).ShowDialog();

    private void OnConfirm(object sender, RoutedEventArgs e) => DialogResult = true;
}
