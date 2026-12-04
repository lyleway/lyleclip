using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace LyleClip.App.Preview;

/// <summary>带箭头的气泡轮廓。箭头在左沿或右沿,尖端指向面板上被选中的卡片。</summary>
internal sealed class BubbleShape : Shape
{
    public const double ArrowWidth = 10;
    private const double ArrowHeight = 18;
    private const double CornerRadius = 20;

    public static readonly DependencyProperty ArrowOnTrailingEdgeProperty = DependencyProperty.Register(
        nameof(ArrowOnTrailingEdge), typeof(bool), typeof(BubbleShape), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ArrowCenterYProperty = DependencyProperty.Register(
        nameof(ArrowCenterY), typeof(double), typeof(BubbleShape), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>气泡在面板左侧时箭头在它的右沿。</summary>
    public bool ArrowOnTrailingEdge
    {
        get => (bool)GetValue(ArrowOnTrailingEdgeProperty);
        set => SetValue(ArrowOnTrailingEdgeProperty, value);
    }

    /// <summary>箭头中心到气泡上沿的距离。</summary>
    public double ArrowCenterY
    {
        get => (double)GetValue(ArrowCenterYProperty);
        set => SetValue(ArrowCenterYProperty, value);
    }

    /// <summary>
    /// 轮廓只是背景,大小由气泡里的内容决定,不能反过来参与量尺寸:否则它按上一次排版的大小(外加描边)去量,
    /// 窗口只能变大不能变小,每量一次还多涨一点。
    /// </summary>
    protected override Size MeasureOverride(Size constraint) => default;

    protected override Geometry DefiningGeometry
    {
        get
        {
            var size = RenderSize;
            var geometry = new StreamGeometry();
            using (var context = geometry.Open()) Draw(context, size);
            geometry.Freeze();
            return geometry;
        }
    }

    private void Draw(StreamGeometryContext context, Size size)
    {
        var trailing = ArrowOnTrailingEdge;
        // 箭头占用的宽度在轮廓之内:本体是去掉箭头那一侧后剩下的矩形
        var left = trailing ? 0 : ArrowWidth;
        var right = trailing ? size.Width - ArrowWidth : size.Width;
        var bottom = size.Height;
        var limit = CornerRadius + ArrowHeight / 2;
        var arrowY = Math.Max(limit, Math.Min(ArrowCenterY, bottom - limit));
        var radius = new Size(CornerRadius, CornerRadius);

        context.BeginFigure(new Point(left + CornerRadius, 0), isFilled: true, isClosed: true);
        context.LineTo(new Point(right - CornerRadius, 0), true, false);
        context.ArcTo(new Point(right, CornerRadius), radius, 0, false, SweepDirection.Clockwise, true, false);
        if (trailing) ArrowDown(context, right, arrowY, size.Width);
        context.LineTo(new Point(right, bottom - CornerRadius), true, false);
        context.ArcTo(new Point(right - CornerRadius, bottom), radius, 0, false, SweepDirection.Clockwise, true, false);
        context.LineTo(new Point(left + CornerRadius, bottom), true, false);
        context.ArcTo(new Point(left, bottom - CornerRadius), radius, 0, false, SweepDirection.Clockwise, true, false);
        if (!trailing) ArrowUp(context, left, arrowY, 0);
        context.LineTo(new Point(left, CornerRadius), true, false);
        context.ArcTo(new Point(left + CornerRadius, 0), radius, 0, false, SweepDirection.Clockwise, true, false);
    }

    /// <summary>沿右沿向下走时经过箭头:先到箭头上底边,再到尖端,再回到下底边。</summary>
    private static void ArrowDown(StreamGeometryContext context, double edgeX, double centerY, double tipX)
    {
        context.LineTo(new Point(edgeX, centerY - ArrowHeight / 2), true, false);
        context.LineTo(new Point(tipX, centerY), true, false);
        context.LineTo(new Point(edgeX, centerY + ArrowHeight / 2), true, false);
    }

    /// <summary>沿左沿向上走时经过箭头:先到箭头下底边,再到尖端,再回到上底边。</summary>
    private static void ArrowUp(StreamGeometryContext context, double edgeX, double centerY, double tipX)
    {
        context.LineTo(new Point(edgeX, centerY + ArrowHeight / 2), true, false);
        context.LineTo(new Point(tipX, centerY), true, false);
        context.LineTo(new Point(edgeX, centerY - ArrowHeight / 2), true, false);
    }
}
