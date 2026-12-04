using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LyleClip.Core;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Overlay;

/// <summary>
/// 一条几秒后自己消失的提示,出现在鼠标所在屏幕的底部中央。面板收起之后用户仍需要知道的事靠它告知
/// (比如内容已复制、但要自己按 Ctrl+V)。它不抢焦点,用户的输入照常进入原来的应用。
/// </summary>
internal sealed class ToastWindow : OverlayWindow
{
    private const double MaxTextWidth = 380;
    private const double BottomGap = 24;
    private const double ShadowOpacity = 0.2;
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(5);

    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = MaxTextWidth, FontSize = 13 };
    private readonly DispatcherTimer _timer = new() { Interval = Lifetime };

    public ToastWindow()
    {
        _text.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        var card = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(16, 10, 16, 10), Child = _text, Effect = CreateShadow(ShadowOpacity) };
        card.SetResourceReference(Border.BackgroundProperty, "BubbleFill");
        card.SetResourceReference(Border.BorderBrushProperty, "BubbleStroke");
        Layout.Children.Add(card);
        _timer.Tick += (_, _) => Dismiss();
    }

    /// <summary>显示一条提示;已有提示在显示时换成新的并重新计时。</summary>
    public void Display(string message)
    {
        _text.Text = message;
        var screen = Screens.UnderCursor();
        var (width, height) = MeasurePixels(screen.Scale);
        var work = screen.WorkArea;
        // 窗口比内容大出一圈阴影边距:内容的下沿要落在距工作区底边 BottomGap 处
        var bottom = work.Bottom - PanelGeometry.Pixels(BottomGap - ShadowInset, screen.Scale);
        var left = work.Left + (work.Width - width) / 2;
        ShowAt(new PixelRect(left, bottom - height, left + width, bottom));
        _timer.Stop();
        _timer.Start();
    }

    private void Dismiss()
    {
        _timer.Stop();
        Hide();
    }
}
