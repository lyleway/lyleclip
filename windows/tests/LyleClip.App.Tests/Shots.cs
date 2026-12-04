using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LyleClip.App.Tests;

/// <summary>
/// 界面截图。每个窗口存两张:渲染图(只含窗口里的内容,逐像素稳定,用来核对排版)与屏幕截图
/// (系统合成之后的样子:标题栏、圆角、半透明背景)。持续集成把它们作为产物保存,发布前人工核对。
/// </summary>
internal static class Shots
{
    /// <summary>半透明与圆角之外的区域垫上中性灰,明暗两种主题的窗口边缘都看得清。</summary>
    private static readonly SolidColorBrush Backdrop = new(Color.FromRgb(0x8C, 0x8C, 0x8C));

    public static string Directory { get; } = Environment.GetEnvironmentVariable("LYLECLIP_SHOTS") is { Length: > 0 } custom
        ? custom
        : Path.Combine(AppContext.BaseDirectory, "shots");

    public static string Theme(bool dark) => dark ? "dark" : "light";

    /// <summary>保存窗口的渲染图;窗口已显示在屏幕上时再保存一张屏幕截图。</summary>
    public static void Save(string name, Window window)
    {
        Save(name, (FrameworkElement)window);
        if (window.IsVisible) Screenshot.Save(Path.Combine(Directory, $"{name}.screen.png"), new WindowInteropHelper(window).Handle);
    }

    /// <summary>保存元素的渲染图。</summary>
    public static void Save(string name, FrameworkElement element)
    {
        var size = new Rect(0, 0, Math.Ceiling(element.ActualWidth), Math.Ceiling(element.ActualHeight));
        Assert.True(size.Width > 0 && size.Height > 0, $"'{name}' has no size: it was not laid out");
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Backdrop, null, size);
            context.DrawRectangle(new VisualBrush(element), null, size);
        }
        var image = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        Screenshot.Write(Path.Combine(Directory, $"{name}.png"), image);
    }
}
