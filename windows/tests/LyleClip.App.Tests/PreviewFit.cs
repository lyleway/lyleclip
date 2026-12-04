using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Preview;

namespace LyleClip.App.Tests;

/// <summary>
/// 预览气泡的窗口大小在显示之前按内容量好、之后就定死了,所以它必须刚好容下内容:
/// 小了,工具栏之类就被窗口裁掉;大了,说明还留着上一条预览的尺寸。
/// 布局裁剪检查看不出前一种:父元素按窗口大小压低了子元素"想要的大小",它们看上去并不缺空间。
/// </summary>
internal static class PreviewFit
{
    /// <summary>窗口取整到整数像素带来的零头。</summary>
    private const double Tolerance = 1.0;

    /// <summary>气泡刚好容下内容时返回 null,否则返回说明。<paramref name="state"/> 说明这是哪一种预览,失败时好找。</summary>
    public static string? Problem(PreviewWindow bubble, string state)
    {
        // 窗口里的内容根(窗口减去四周的阴影边距)就是气泡本体
        var body = (FrameworkElement)bubble.Content;
        var toolbar = bubble.Descendants<PreviewToolbar>().Single();
        var toolbarBottom = toolbar.TranslatePoint(new Point(0, toolbar.ActualHeight), body).Y;
        var spareBelow = body.ActualHeight - PreviewWindow.ContentPadding - toolbarBottom;
        var expectedWidth = PreviewContent.ContentWidth + (2 * PreviewWindow.ContentPadding) + BubbleShape.ArrowWidth;

        if (Math.Abs(spareBelow) <= Tolerance && Math.Abs(body.ActualWidth - expectedWidth) <= Tolerance) return null;
        return $"The preview bubble of {state} does not fit its content: it is {body.ActualWidth:0.#} x {body.ActualHeight:0.#} (expected width {expectedWidth:0.#}); " +
            $"the toolbar ends at {toolbarBottom:0.#}, which leaves {spareBelow:0.#} of spare room below it (expected 0). {Content(bubble)}";
    }

    private static string Content(PreviewWindow bubble)
    {
        var content = bubble.Descendants<PreviewContent>().Single();
        var paragraphs = bubble.Descendants<ParagraphBlock>().Where(paragraph => paragraph.IsVisible).ToList();
        var scroller = bubble.Descendants<ScrollViewer>().FirstOrDefault(viewer => viewer.IsVisible);
        var text = scroller is null ? "no text view" : $"text view extent {scroller.ExtentHeight:0.#}, viewport {scroller.ViewportHeight:0.#}, {paragraphs.Count} paragraph(s) of {paragraphs.Sum(paragraph => paragraph.ActualHeight):0.#} in total";
        var layout = (FrameworkElement)bubble.Content;
        layout.InvalidateMeasure();
        layout.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return $"Content is {content.ActualWidth:0.#} x {content.ActualHeight:0.#}; {text}; measured again from scratch the window wants {layout.DesiredSize.Width:0.#} x {layout.DesiredSize.Height:0.#}.";
    }
}
