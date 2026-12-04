using System.Windows;
using System.Windows.Controls;
using LyleClip.App.Overlay;
using LyleClip.App.Preview;

namespace LyleClip.App.Tests;

/// <summary>
/// 预览气泡的窗口大小是按内容量出来的,所以它必须刚好容下内容:
/// 小了,工具栏之类就被窗口裁掉;大了,说明还留着上一条预览的尺寸。
/// 并且内容本身的排版要符合设计:宽度固定,工具栏紧贴正文下方,内边距四周一致。
/// </summary>
internal static class PreviewFit
{
    /// <summary>窗口取整到整数像素带来的零头。</summary>
    private const double Tolerance = 1.0;

    /// <summary>气泡刚好容下内容时返回 null,否则返回说明。<paramref name="state"/> 说明这是哪一种预览,失败时好找。</summary>
    public static string? Problem(PreviewWindow bubble, string state)
    {
        // 窗口里的内容根(画布里唯一的子元素,四周留着阴影边距)就是气泡本体
        var body = (FrameworkElement)((Canvas)bubble.Content).Children[0];
        var toolbar = bubble.Descendants<PreviewToolbar>().Single();
        var toolbarBottom = toolbar.TranslatePoint(new Point(0, toolbar.ActualHeight), body).Y;
        var spareBelow = body.ActualHeight - PreviewWindow.ContentPadding - toolbarBottom;
        var expectedWidth = PreviewContent.ContentWidth + (2 * PreviewWindow.ContentPadding) + BubbleShape.ArrowWidth;
        // 窗口比内容每边大出一圈阴影边距
        var spareWindowWidth = bubble.ActualWidth - body.ActualWidth - (2 * OverlayWindow.ShadowInset);
        var spareWindowHeight = bubble.ActualHeight - body.ActualHeight - (2 * OverlayWindow.ShadowInset);

        if (Math.Abs(spareBelow) <= Tolerance && Math.Abs(body.ActualWidth - expectedWidth) <= Tolerance
            && Math.Abs(spareWindowWidth) <= Tolerance && Math.Abs(spareWindowHeight) <= Tolerance) return null;
        return $"The preview bubble of {state} does not fit its content: it is {body.ActualWidth:0.#} x {body.ActualHeight:0.#} (expected width {expectedWidth:0.#}); " +
            $"the toolbar ends at {toolbarBottom:0.#}, which leaves {spareBelow:0.#} of spare room below it (expected 0); " +
            $"the window has {spareWindowWidth:0.#} x {spareWindowHeight:0.#} of spare room around the bubble (expected 0 x 0). {Content(bubble, body)}";
    }

    private static string Content(PreviewWindow bubble, FrameworkElement body)
    {
        var content = bubble.Descendants<PreviewContent>().Single();
        var paragraphs = bubble.Descendants<ParagraphBlock>().Where(paragraph => paragraph.IsVisible).ToList();
        var scroller = bubble.Descendants<ScrollViewer>().FirstOrDefault(viewer => viewer.IsVisible);
        var text = scroller is null ? "no text view" : $"text view extent {scroller.ExtentHeight:0.#}, viewport {scroller.ViewportHeight:0.#}, {paragraphs.Count} paragraph(s) of {paragraphs.Sum(paragraph => paragraph.ActualHeight):0.#} in total";
        return $"Content is {content.ActualWidth:0.#} x {content.ActualHeight:0.#}; {text}; the window is {bubble.ActualWidth:0.#} x {bubble.ActualHeight:0.#} and its layout now wants {body.DesiredSize.Width:0.#} x {body.DesiredSize.Height:0.#}.";
    }
}
