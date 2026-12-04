using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using LyleClip.Core;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Overlay;

/// <summary>
/// 浮在其他窗口之上、不抢焦点的透明窗口,预览气泡与提示条共用。位置与大小以物理像素计算并设置;
/// 阴影画在窗口里(窗口比内容每边大出一圈 <see cref="ShadowInset"/>),而不是交给系统,阴影才与内容的形状一致。
/// </summary>
internal abstract class OverlayWindow : Window
{
    public const double ShadowInset = PreviewLayout.ShadowInset;

    private const double ShadowBlur = 24;

    /// <summary>量与排交替的上限。内容正常两三轮就稳定了;上限只是防止两个尺寸来回跳时转不出来。</summary>
    private const int MaxSettlePasses = 5;

    protected OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        // 位置与大小由 ShowAt 直接设置;WPF 自己按内容定大小会与之打架
        SizeToContent = SizeToContent.Manual;
        Layout.Margin = new Thickness(ShadowInset);
        Content = Layout;
    }

    /// <summary>窗口内容的根:子类把内容放进来,四周的阴影边距已经留好。</summary>
    protected Grid Layout { get; } = new();

    protected static DropShadowEffect CreateShadow(double opacity) => new()
    {
        BlurRadius = ShadowBlur,
        ShadowDepth = 4,
        Direction = 270,
        Opacity = opacity,
        Color = Colors.Black,
    };

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowStyles.MakeNonActivating(new WindowInteropHelper(this).Handle);
    }

    /// <summary>
    /// 内容(含阴影边距)按指定缩放比例换算成物理像素的尺寸。零头只进不舍:窗口哪怕只比内容窄一点点,
    /// 自动换行的文字就会多折出一行,而窗口的高度已经定死,多出的那一行会被裁掉。
    /// </summary>
    protected (int Width, int Height) MeasurePixels(double scale)
    {
        var size = SettledSize();
        return ((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale));
    }

    /// <summary>
    /// 内容排版稳定之后的大小。虚拟化的列表第一次量只能给出估计,排过一次版才知道真实高度;
    /// WPF 自己的布局循环会量了再排、排了再量,直到不再变化,手动量一次就只看得到第一轮的结果。
    /// </summary>
    private Size SettledSize()
    {
        var unbounded = new Size(double.PositiveInfinity, double.PositiveInfinity);
        Layout.Measure(unbounded);
        for (var pass = 0; pass < MaxSettlePasses; pass++)
        {
            var before = Layout.DesiredSize;
            Layout.Arrange(new Rect(before));
            Layout.Measure(unbounded);
            if (Layout.DesiredSize == before) break;
        }
        return Layout.DesiredSize;
    }

    /// <summary>把窗口摆到指定位置并显示。没有显示过的窗口先摆好再显示,免得在别处闪一下。</summary>
    protected void ShowAt(PixelRect frame)
    {
        var handle = new WindowInteropHelper(this).EnsureHandle();
        WindowPlacement.Place(handle, frame);
        if (IsVisible) return;
        Show();
        // 窗口第一次显示时 WPF 会按自己的算法重设大小,再摆一次才是想要的位置
        WindowPlacement.Place(handle, frame);
    }
}
