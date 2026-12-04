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

    private bool _isSettling;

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
        // 窗口大小跟着内容走,不能反过来:画布不限制它的子元素,内容想要多大就排多大,
        // 与窗口当前多大无关,量出来的尺寸才是内容真正需要的
        Content = new Canvas { Children = { Layout } };
        // 量尺寸时自己触发的变化不必通知:量出来的结果已经包含了它们
        Layout.SizeChanged += (_, _) =>
        {
            if (!_isSettling) ContentSizeChanged?.Invoke();
        };
    }

    /// <summary>内容排版后的大小变了(异步加载、虚拟化的列表排完版等),窗口的大小要跟着重新定。</summary>
    public event Action? ContentSizeChanged;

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
    /// 内容排版稳定之后的大小。内容里有元素变了(换了文字)或排版时发现第一次量得不准(虚拟化的列表),
    /// 它们的重新测量只记在布局队列里,手动量一次碰不到,窗口就会按过时的大小定死;
    /// 所以排一次版,再交给 WPF 自己的布局循环处理完队列,读到的才是内容最终的大小。
    /// </summary>
    private Size SettledSize()
    {
        _isSettling = true;
        try
        {
            Layout.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Layout.Arrange(new Rect(Layout.DesiredSize));
            Layout.UpdateLayout();
            return Layout.DesiredSize;
        }
        finally
        {
            _isSettling = false;
        }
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
