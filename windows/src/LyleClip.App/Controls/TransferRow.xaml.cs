using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Theming;
using LyleClip.Presentation;

namespace LyleClip.App.Controls;

/// <summary>设置里一项导入或导出:左边是开始按钮,右边随任务状态显示进度、结果或失败原因。DataContext 是它的 <see cref="DataTransferModel"/>。</summary>
internal sealed partial class TransferRow : UserControl
{
    private DataTransferModel? _model;

    public TransferRow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    public string Title
    {
        set => Start.Content = value;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_model is not null) _model.PropertyChanged -= OnModelChanged;
        _model = e.NewValue as DataTransferModel;
        if (_model is not null) _model.PropertyChanged += OnModelChanged;
        Refresh();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private async void OnStart(object sender, RoutedEventArgs e)
    {
        if (_model is not null) await _model.StartAsync();
    }

    private void Refresh()
    {
        if (_model is null) return;
        var status = _model.Status;
        var running = status.Kind == TransferStatusKind.Running;
        Start.IsEnabled = !_model.IsRunning;
        Progress.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        Progress.IsIndeterminate = running && status.Progress is null;
        Progress.Value = status.Progress ?? 0;

        Glyph.Text = status.Kind switch
        {
            TransferStatusKind.Success => IconGlyphs.Check,
            TransferStatusKind.Failure => IconGlyphs.Warning,
            _ => "",
        };
        Glyph.Visibility = Glyph.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Glyph.SetResourceReference(TextBlock.ForegroundProperty, status.Kind == TransferStatusKind.Failure ? "WarningText" : "SuccessText");
        Headline.Text = status.Headline;
        Notes.Text = string.Join('\n', status.Notes);
    }
}
