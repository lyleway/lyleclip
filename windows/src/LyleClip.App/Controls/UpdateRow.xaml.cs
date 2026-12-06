using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Theming;
using LyleClip.Presentation;

namespace LyleClip.App.Controls;

/// <summary>
/// 关于页里的检查更新:上面一行说检查结果,下面是检查按钮,发现新版本时旁边多一个去看新版本的按钮。
/// DataContext 是应用共用的 <see cref="UpdateViewModel"/>,它比这个窗口活得久,所以只能用弱事件监听。
/// </summary>
internal sealed partial class UpdateRow : UserControl
{
    private UpdateViewModel? _model;

    public UpdateRow()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_model is not null) PropertyChangedEventManager.RemoveHandler(_model, OnModelChanged, string.Empty);
        _model = e.NewValue as UpdateViewModel;
        if (_model is not null) PropertyChangedEventManager.AddHandler(_model, OnModelChanged, string.Empty);
        Refresh();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private async void OnCheck(object sender, RoutedEventArgs e)
    {
        if (_model is not null) await _model.CheckNowAsync();
    }

    private void OnViewRelease(object sender, RoutedEventArgs e) => _model?.OpenAvailableRelease();

    private void Refresh()
    {
        if (_model is null) return;
        var status = _model.Status;
        StatusLine.Visibility = status.Kind == UpdateStatusKind.Hidden ? Visibility.Collapsed : Visibility.Visible;
        Progress.Visibility = status.Kind == UpdateStatusKind.Checking ? Visibility.Visible : Visibility.Collapsed;
        Glyph.Text = status.Kind switch
        {
            UpdateStatusKind.UpToDate => IconGlyphs.Check,
            UpdateStatusKind.Failed => IconGlyphs.Warning,
            UpdateStatusKind.Available => IconGlyphs.Download,
            _ => "",
        };
        Glyph.Visibility = Glyph.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Glyph.SetResourceReference(TextBlock.ForegroundProperty, status.Kind switch
        {
            UpdateStatusKind.Failed => "WarningText",
            UpdateStatusKind.UpToDate => "SuccessText",
            _ => "TextPrimary",
        });
        Headline.Text = status.Text;
        Check.IsEnabled = !_model.IsChecking;
        View.Visibility = _model.Available is null ? Visibility.Collapsed : Visibility.Visible;
    }
}
