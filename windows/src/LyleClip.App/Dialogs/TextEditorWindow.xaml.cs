using System.Windows;
using System.Windows.Input;
using LyleClip.Presentation;

namespace LyleClip.App.Dialogs;

/// <summary>多行文本编辑器,用于编辑已有的文本剪贴与新建文本剪贴。Ctrl+Enter 保存(Enter 是换行)。</summary>
internal sealed partial class TextEditorWindow : EditorWindow
{
    private readonly TextEditorModel _model;
    private readonly Action<string> _onSave;

    public TextEditorWindow(string title, TextEditorModel model, Action<string> onSave)
    {
        InitializeComponent();
        Title = title;
        _model = model;
        _onSave = onSave;
        DataContext = model;
        DialogSizing.LimitHeightToScreen(this);
        Loaded += (_, _) => Editor.Focus();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key != Key.Enter || e.KeyboardDevice.Modifiers != ModifierKeys.Control) return;
        e.Handled = true;
        Save();
    }

    private void OnSave(object sender, RoutedEventArgs e) => Save();

    private void Save()
    {
        if (!_model.CanSave) return;
        _onSave(_model.Text);
        Close();
    }
}
