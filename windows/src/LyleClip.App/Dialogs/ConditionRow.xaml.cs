using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using LyleClip.Core;
using LyleClip.Presentation;

namespace LyleClip.App.Dialogs;

/// <summary>智能列表编辑器里的一行条件。DataContext 是这一行的 <see cref="ConditionDraft"/>,增删行与可选应用来自窗口的 <see cref="SmartListEditorModel"/>。</summary>
internal sealed partial class ConditionRow : UserControl
{
    private ConditionDraft? _draft;
    private SmartListEditorModel? _editor;

    public ConditionRow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        // 占位文字只在输入框为空时显示,否则会叠在输入的内容底下
        Input.TextChanged += (_, _) => Placeholder.Visibility = Visible(Input.Text.Length == 0);
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_draft is not null) _draft.PropertyChanged -= OnDraftChanged;
        _draft = e.NewValue as ConditionDraft;
        if (_draft is not null) _draft.PropertyChanged += OnDraftChanged;
        ShowValueEditor();
    }

    /// <summary>窗口要等行进入界面树之后才找得到,可选应用与"能不能删除"只能到这时才能取。</summary>
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _editor = Window.GetWindow(this)?.DataContext as SmartListEditorModel;
        if (_editor is null || _draft is null) return;
        _editor.PropertyChanged += OnEditorChanged;
        // 第一项是"未选择"的提示项,与 macOS 版的下拉框一致
        AppBox.ItemsSource = new List<AppIdentity>([new AppIdentity("", Strings.EditorChooseApp), .. _editor.AppChoices(_draft)]);
        RemoveButton.IsEnabled = _editor.CanRemoveRows;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_editor is not null) _editor.PropertyChanged -= OnEditorChanged;
        if (_draft is not null) _draft.PropertyChanged -= OnDraftChanged;
    }

    private void OnDraftChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConditionDraft.Field)) ShowValueEditor();
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SmartListEditorModel.CanRemoveRows) && _editor is not null) RemoveButton.IsEnabled = _editor.CanRemoveRows;
    }

    private void ShowValueEditor()
    {
        var field = _draft?.Field;
        PeriodBox.Visibility = Visible(field == ConditionField.CreationDate);
        AppBox.Visibility = Visible(field == ConditionField.SourceApp);
        KindBox.Visibility = Visible(field == ConditionField.ContentType);
        TextPart.Visibility = Visible(field is ConditionField.TextContains or ConditionField.FileExtension);
        Placeholder.Text = field == ConditionField.FileExtension ? Strings.EditorExtensionPlaceholder : Strings.EditorTextPlaceholder;
    }

    private static Visibility Visible(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (_draft is not null) _editor?.RemoveRow(_draft);
    }

    private void OnAdd(object sender, RoutedEventArgs e)
    {
        if (_draft is not null) _editor?.AddRowAfter(_draft);
    }
}
