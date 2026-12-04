using System.ComponentModel;
using System.Diagnostics;
using LyleClip.App.Preview;
using LyleClip.App.Theming;
using LyleClip.Core;
using LyleClip.Platform.Input;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>
/// 面板的生命周期:定位、显示与收起、固定、失去焦点时收起,以及与预览气泡的联动。
/// 面板窗口只管外观;何时出现、放在哪里、何时消失都在这里决定。
/// </summary>
internal sealed class PanelController : IDisposable
{
    /// <summary>
    /// 点击托盘图标时,任务栏先抢走焦点使面板收起,随后才收到托盘的点击通知。
    /// 这段时间内的点击要理解成"关掉面板",而不是"再打开"。
    /// </summary>
    private static readonly TimeSpan TrayClickGrace = TimeSpan.FromMilliseconds(500);

    private readonly PanelViewModel _model;
    private readonly ForegroundTracker _foreground;
    private readonly PreviewController _preview;
    private long _focusLossHideAt;

    public PanelController(CardServices services, ThemeManager theme, ForegroundTracker foreground)
    {
        _model = services.Model;
        _foreground = foreground;
        Window = new PanelWindow(services, theme);
        _preview = new PreviewController(services, Window);
        Window.Deactivated += OnDeactivated;
        _model.PropertyChanged += OnModelChanged;
    }

    public PanelWindow Window { get; }

    public bool IsVisible => Window.IsVisible;

    /// <summary>
    /// 快捷键:面板不在屏幕上就唤出,在就收起。固定的面板不会被收起:
    /// 没有键盘焦点时再按一次把焦点带回来,有焦点时把焦点还给原应用。
    /// </summary>
    public void Toggle(bool atCursor)
    {
        if (!IsVisible || (_model.IsPinned && !Window.IsActive)) Show(atCursor);
        else Dismiss();
    }

    public void ToggleFromTray()
    {
        if (Stopwatch.GetElapsedTime(_focusLossHideAt) < TrayClickGrace) return;
        Toggle(atCursor: false);
    }

    public void Show(bool atCursor)
    {
        // 面板拿走焦点之前先记下用户正在用的窗口,粘贴要还给它
        _foreground.Capture();
        _model.PrepareForShow();
        var handle = Window.Handle;
        // 固定的面板留在用户放的位置,再次唤出只是把键盘焦点带回来
        var keepsPosition = _model.IsPinned && IsVisible;
        if (!keepsPosition) Place(handle, atCursor);
        if (!IsVisible)
        {
            Window.Show();
            // 窗口第一次显示时 WPF 会按自己的算法重设大小,再摆一次才是想要的位置
            Place(handle, atCursor);
        }
        if (!WindowActivation.Take(handle)) Log.Error("The panel could not take the keyboard focus");
        // 搜索框在窗口显示之前还拿不到焦点,PrepareForShow 里的那次请求要在这里补上
        Window.FocusSearch();
    }

    /// <summary>
    /// 用户离开面板:Esc、粘贴、拷贝、打开别的窗口。普通面板就此收起;固定的面板留在屏幕上,只把键盘焦点还给原应用。
    /// </summary>
    public void Dismiss()
    {
        if (!_model.IsPinned)
        {
            Hide();
            return;
        }
        if (Window.IsActive) _ = _foreground.RestoreAsync();
    }

    public void Dispose()
    {
        Window.Deactivated -= OnDeactivated;
        _model.PropertyChanged -= OnModelChanged;
        _preview.Dispose();
        Window.Close();
    }

    private void Place(nint handle, bool atCursor) =>
        WindowPlacement.Place(handle, PanelGeometry.Frame(Screens.UnderCursor(), _model.Settings.Current.Placement, atCursor));

    private void Hide()
    {
        if (!IsVisible) return;
        _model.IsPreviewing = false;
        Window.Hide();
    }

    /// <summary>点击别的窗口、打开别的窗口都会使面板失去焦点,面板随即收起;固定的面板除外。</summary>
    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (_model.IsPinned || !IsVisible) return;
        _focusLossHideAt = Stopwatch.GetTimestamp();
        Hide();
    }

    /// <summary>
    /// 取消固定后面板又是"失去焦点就收起"。固定的面板点击时不会激活,此刻若没有焦点要先拿回来,
    /// 否则之后点别处不会有失焦通知,面板就收不掉了。
    /// </summary>
    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PanelViewModel.IsPinned) || _model.IsPinned || !IsVisible || Window.IsActive) return;
        WindowActivation.Take(Window.Handle);
    }
}
