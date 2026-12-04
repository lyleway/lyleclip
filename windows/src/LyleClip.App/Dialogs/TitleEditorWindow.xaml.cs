using System.Windows;

namespace LyleClip.App.Dialogs;

/// <summary>给一条剪贴取标题。清空文本再保存就是去掉标题,所以保存始终可用。</summary>
internal sealed partial class TitleEditorWindow : EditorWindow
{
    private readonly Action<string> _onSave;

    public TitleEditorWindow(string? title, Action<string> onSave)
    {
        InitializeComponent();
        _onSave = onSave;
        Input.Text = title ?? "";
        Loaded += (_, _) =>
        {
            Input.Focus();
            Input.SelectAll();
        };
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        _onSave(Input.Text);
        Close();
    }
}
