using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace LyleClip.App.Tests;

/// <summary>
/// 内容被布局裁掉:元素要的空间比父元素分给它的大,WPF 就按分到的空间把它裁掉。
/// 折行后多出的一行文字、窄了一点点的按钮标签,就是这样消失的。显示出来的窗口里不允许出现。
/// </summary>
internal static class LayoutClipping
{
    /// <summary>布局取整带来的零头不算裁剪(单位:与布局一致的设备无关像素)。</summary>
    private const double Tolerance = 1.0;

    /// <summary>检查此刻显示着的所有窗口;<paramref name="state"/> 说明这是界面的哪一种状态,失败时好找。</summary>
    public static void AssertNone(string state = "at the end of the test")
    {
        var clipped = Application.Current.Windows.OfType<Window>().Where(window => window.IsVisible).SelectMany(Find).ToList();
        Assert.True(clipped.Count == 0, $"{clipped.Count} element(s) are cut off by the layout ({state}):{Environment.NewLine}{string.Join(Environment.NewLine, clipped)}");
    }

    private static IEnumerable<string> Find(Window window) =>
        window.Descendants<FrameworkElement>().Where(element => element.IsVisible && IsClipped(element)).Select(element => $"{window.GetType().Name}: {Describe(element)}")
            .Concat(OutsideTheWindow(window));

    /// <summary>浮层窗口的内容放在不限制大小的画布里:窗口比内容小时内容不会被压扁,而是被窗口的边界裁掉。</summary>
    private static IEnumerable<string> OutsideTheWindow(Window window) =>
        window.Content is Canvas canvas
            ? canvas.Children.OfType<FrameworkElement>()
                .Where(root => root.DesiredSize.Width > window.ActualWidth + Tolerance || root.DesiredSize.Height > window.ActualHeight + Tolerance)
                .Select(root => $"{window.GetType().Name}: its content needs {root.DesiredSize.Width:0.#} x {root.DesiredSize.Height:0.#} but the window is only {window.ActualWidth:0.#} x {window.ActualHeight:0.#}")
            : [];

    private static bool IsClipped(FrameworkElement element)
    {
        var slot = LayoutInformation.GetLayoutSlot(element);
        return element.DesiredSize.Width > slot.Width + Tolerance || element.DesiredSize.Height > slot.Height + Tolerance;
    }

    /// <summary>元素的类型、名字与它的文字,加上它要的和分到的空间;再列出它的祖先,好在界面里把它找出来。</summary>
    private static string Describe(FrameworkElement element)
    {
        var slot = LayoutInformation.GetLayoutSlot(element);
        var text = element is TextBlock block ? $" \"{Shorten(block.Text)}\"" : "";
        var name = element.Name.Length > 0 ? $" #{element.Name}" : "";
        return $"{element.GetType().Name}{name}{text} needs {element.DesiredSize.Width:0.#} x {element.DesiredSize.Height:0.#} but got {slot.Width:0.#} x {slot.Height:0.#} (in {Ancestors(element)})";
    }

    private static string Ancestors(FrameworkElement element)
    {
        List<string> chain = [];
        for (var parent = VisualTreeHelper.GetParent(element); parent is not null and not Window; parent = VisualTreeHelper.GetParent(parent))
        {
            var name = (parent as FrameworkElement)?.Name;
            chain.Add(string.IsNullOrEmpty(name) ? parent.GetType().Name : $"{parent.GetType().Name}#{name}");
        }
        return string.Join(" < ", chain.Take(6));
    }

    private static string Shorten(string text) => text.Length <= 40 ? text : text[..40] + "…";
}
