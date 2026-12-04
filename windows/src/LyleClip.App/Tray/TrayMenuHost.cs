using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using LyleClip.Core;
using LyleClip.Platform.Input;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Tray;

/// <summary>
/// 托盘菜单的宿主:屏幕上点击处的一个 1 像素透明窗口。WPF 的菜单必须挂在一个前台窗口上,
/// 点菜单以外的地方才会收起;而本程序没有常驻的窗口,所以菜单打开时临时放一个,关闭时撤走。
/// </summary>
internal sealed class TrayMenuHost : Window
{
    public TrayMenuHost()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Width = 1;
        Height = 1;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowStyles.HideFromSwitcher(new WindowInteropHelper(this).Handle);
    }

    /// <summary>在屏幕坐标 (<paramref name="x"/>, <paramref name="y"/>)(物理像素)处打开菜单。</summary>
    public void Open(ContextMenu menu, int x, int y)
    {
        var anchor = PopupAnchor.For(x, y, Screens.At(x, y).WorkArea);
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var spot = new PixelRect(anchor.X, anchor.Y, anchor.X + 1, anchor.Y + 1);
        WindowPlacement.Place(handle, spot);
        Show();
        WindowPlacement.Place(handle, spot);
        WindowActivation.Take(handle);

        menu.PlacementTarget = this;
        menu.Placement = anchor.Side switch
        {
            PopupSide.Above => PlacementMode.Top,
            PopupSide.LeftOf => PlacementMode.Left,
            PopupSide.RightOf => PlacementMode.Right,
            _ => PlacementMode.Bottom,
        };
        menu.Closed += OnMenuClosed;
        menu.IsOpen = true;
    }

    private void OnMenuClosed(object sender, RoutedEventArgs e)
    {
        ((ContextMenu)sender).Closed -= OnMenuClosed;
        Hide();
    }
}
