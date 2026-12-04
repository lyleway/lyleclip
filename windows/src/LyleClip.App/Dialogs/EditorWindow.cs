using System.Windows;
using System.Windows.Input;

namespace LyleClip.App.Dialogs;

/// <summary>编辑器窗口的共同行为:Esc 与"取消"按钮都是放弃修改并关闭。</summary>
internal abstract class EditorWindow : Window
{
    protected void OnCancel(object sender, RoutedEventArgs e) => Close();

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        Close();
    }
}
