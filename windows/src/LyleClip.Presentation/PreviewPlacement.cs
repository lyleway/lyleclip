using LyleClip.Core;

namespace LyleClip.Presentation;

/// <summary>预览气泡的版式常量(界面单位)。窗口比气泡本体每边大出阴影的 <see cref="ShadowInset"/>。</summary>
public static class PreviewLayout
{
    public const double ShadowInset = 18;

    /// <summary>箭头中心到气泡上沿的距离:气泡上沿比被选中卡片的中线高出同样多,箭头正对那张卡片。</summary>
    public const double ArrowOffset = 40;

    /// <summary>箭头尖到面板的距离。</summary>
    public const double GapToPanel = 6;
}

/// <summary>预览气泡的版式常量换算成物理像素后的值。</summary>
public readonly record struct PreviewMetrics(int Inset, int ArrowOffset, int Gap)
{
    public static PreviewMetrics ForScale(double scale) => new(
        PanelGeometry.Pixels(PreviewLayout.ShadowInset, scale),
        PanelGeometry.Pixels(PreviewLayout.ArrowOffset, scale),
        PanelGeometry.Pixels(PreviewLayout.GapToPanel, scale));
}

/// <param name="Window">气泡窗口的位置与大小(含阴影边距)。</param>
/// <param name="ArrowY">箭头中心到气泡本体上沿的距离。</param>
/// <param name="ArrowOnTrailingEdge">气泡在面板左侧时箭头在它的右沿,指向面板。</param>
public readonly record struct PreviewFrame(PixelRect Window, int ArrowY, bool ArrowOnTrailingEdge);

/// <summary>预览气泡紧贴面板的另一侧,箭头指向被选中的卡片。全部为物理像素,纵向向下。</summary>
public static class PreviewPlacement
{
    /// <param name="cardCenterY">被选中卡片的纵向中线;未知时箭头指向面板顶部附近。</param>
    /// <param name="preferLeft">气泡首选放在面板左侧;那一侧(含屏幕边缘)放不下而另一侧放得下时换边。</param>
    /// <param name="width">窗口宽度,含阴影边距。</param>
    /// <param name="height">窗口高度,含阴影边距。</param>
    public static PreviewFrame Compute(
        PixelRect panel, int? cardCenterY, bool preferLeft, int width, int height, PixelRect work, PreviewMetrics metrics)
    {
        var body = width - 2 * metrics.Inset;
        var fitsLeft = panel.Left - metrics.Gap - body >= work.Left;
        var fitsRight = panel.Right + metrics.Gap + body <= work.Right;
        var onLeft = preferLeft ? fitsLeft || !fitsRight : !fitsRight && fitsLeft;

        var left = onLeft ? panel.Left - metrics.Gap - width + metrics.Inset : panel.Right + metrics.Gap - metrics.Inset;
        var anchorY = cardCenterY ?? panel.Top + metrics.ArrowOffset;
        // 气泡本体必须完整落在屏幕可用区域内;阴影边距可以伸到区域之外
        var highest = work.Top - metrics.Inset;
        var lowest = work.Bottom - height + metrics.Inset;
        var top = Math.Max(highest, Math.Min(anchorY - metrics.ArrowOffset - metrics.Inset, lowest));

        return new PreviewFrame(new PixelRect(left, top, left + width, top + height), anchorY - top - metrics.Inset, onLeft);
    }
}
