using System.Windows;
using System.Windows.Controls;
using LyleClip.Presentation;

namespace LyleClip.App.Dialogs;

/// <summary>新建或编辑列表:名称与颜色;模型是智能列表时再多一块条件编辑。</summary>
internal sealed partial class ListEditorWindow : EditorWindow
{
    private const double PlainWidth = 400;
    private const double SmartWidth = 600;

    private readonly ListEditorModel _model;
    private readonly Action _onSave;

    public ListEditorWindow(string title, ListEditorModel model, Action onSave)
    {
        InitializeComponent();
        Title = title;
        _model = model;
        _onSave = onSave;
        DataContext = model;
        Width = model is SmartListEditorModel ? SmartWidth : PlainWidth;
        if (model is SmartListEditorModel) Rules.Content = new SmartRulesEditor();
        DialogSizing.LimitHeightToScreen(this);
        NameBox.TextChanged += (_, _) => RefreshPlaceholder();
        RefreshPlaceholder();
        Loaded += (_, _) => NameBox.Focus();
    }

    private void RefreshPlaceholder() => NamePlaceholder.Visibility = NameBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!_model.CanSave) return;
        _onSave();
        Close();
    }
}
