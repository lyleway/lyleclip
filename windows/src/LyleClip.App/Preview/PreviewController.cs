using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using LyleClip.App.Panel;
using LyleClip.Core.Settings;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Preview;

/// <summary>
/// 预览气泡的指挥:模型里"正在预览"、光标项变化时更新内容,面板滚动或内容尺寸变化时重新摆放。
/// 气泡是面板的附属,面板收起它就收起。
/// </summary>
internal sealed class PreviewController : IDisposable
{
    private readonly PanelViewModel _model;
    private readonly PanelWindow _panel;
    private readonly PreviewWindow _window;
    private PreviewPayload? _payload;
    private bool _refreshQueued;

    public PreviewController(CardServices services, PanelWindow panel)
    {
        _model = services.Model;
        _panel = panel;
        // 拷贝按钮按用户设置的默认粘贴方式放进剪贴板,返回是否成功
        var content = new PreviewContent(services.FileIcons, () => _payload is { } payload && _model.Copy([payload.Item]));
        _window = new PreviewWindow(content);
        _window.ContentSizeChanged += Place;
        panel.List.ViewportChanged += Place;
        panel.IsVisibleChanged += OnPanelVisibilityChanged;
        _model.PropertyChanged += OnModelChanged;
    }

    public void Dispose()
    {
        _model.PropertyChanged -= OnModelChanged;
        _panel.IsVisibleChanged -= OnPanelVisibilityChanged;
        _window.ContentSizeChanged -= Place;
        _window.Close();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(PanelViewModel.IsPreviewing) or nameof(PanelViewModel.SelectedItem) or nameof(PanelViewModel.Items)) QueueRefresh();
    }

    private void OnPanelVisibilityChanged(object? sender, DependencyPropertyChangedEventArgs e) => QueueRefresh();

    /// <summary>
    /// 一次按键会引发好几次变化,合并成一次刷新;并且放到布局之后:
    /// 光标卡片滚动到可见位置、生成出来之后才能量到它的位置。
    /// </summary>
    private void QueueRefresh()
    {
        if (_refreshQueued) return;
        _refreshQueued = true;
        _panel.Dispatcher.InvokeAsync(Refresh, DispatcherPriority.Loaded);
    }

    private void Refresh()
    {
        _refreshQueued = false;
        if (!_panel.IsVisible || _model.CurrentPreview() is not { } payload)
        {
            Hide();
            return;
        }
        // 列表刷新(比如新复制了一条)后光标项没有变化时,不必重画内容:否则正在阅读的长文本会跳回顶部
        if (payload != _payload)
        {
            _payload = payload;
            _window.Present(payload);
        }
        Place();
    }

    private void Place()
    {
        if (_payload is null) return;
        var handle = _panel.Handle;
        var preferLeft = _model.Settings.Current.Placement == PanelPlacement.Right;
        _window.Place(WindowPlacement.BoundsOf(handle), _panel.List.CursorCenterY(), preferLeft, Screens.Containing(handle));
    }

    private void Hide()
    {
        _payload = null;
        if (_window.IsVisible) _window.Hide();
    }
}
