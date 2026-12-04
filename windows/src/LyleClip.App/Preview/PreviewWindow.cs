using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using LyleClip.App.Overlay;
using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Presentation;

namespace LyleClip.App.Preview;

/// <summary>预览气泡的窗口:紧贴面板,箭头指向被选中的卡片。</summary>
internal sealed class PreviewWindow : OverlayWindow
{
    internal const double ContentPadding = 18;
    private const double ShadowOpacity = 0.28;

    private readonly PreviewContent _content;
    private readonly BubbleShape _bubble = new() { StrokeThickness = 1 };
    private readonly Border _padding = new();

    public PreviewWindow(PreviewContent content)
    {
        _content = content;
        _bubble.SetResourceReference(Shape.StrokeProperty, "BubbleStroke");
        _bubble.Effect = CreateShadow(ShadowOpacity);
        _padding.Child = content;
        Layout.Children.Add(_bubble);
        Layout.Children.Add(_padding);
    }

    /// <summary>换上要预览的内容。尺寸要等 <see cref="Place"/> 才会定下来。</summary>
    public void Present(PreviewPayload payload)
    {
        _content.Show(payload);
        _bubble.SetResourceReference(Shape.FillProperty, payload.Item.Kind == ClipKind.Code ? "CodeBackground" : "BubbleFill");
    }

    /// <summary>按内容的尺寸把气泡摆在面板旁边,箭头指向被选中的卡片。</summary>
    public void Place(PixelRect panel, int? cardCenterY, bool preferLeft, ScreenArea screen)
    {
        // 箭头在哪一侧决定内边距加在哪一侧,但两种情况总宽度相同,所以先按任一侧量出尺寸
        SetArrowSide(trailing: true);
        var (width, height) = MeasurePixels(screen.Scale);
        var frame = PreviewPlacement.Compute(panel, cardCenterY, preferLeft, width, height, screen.WorkArea, PreviewMetrics.ForScale(screen.Scale));
        SetArrowSide(frame.ArrowOnTrailingEdge);
        _bubble.ArrowCenterY = frame.ArrowY / screen.Scale;
        ShowAt(frame.Window);
    }

    private void SetArrowSide(bool trailing)
    {
        _bubble.ArrowOnTrailingEdge = trailing;
        var arrow = BubbleShape.ArrowWidth;
        _padding.Padding = new Thickness(ContentPadding + (trailing ? 0 : arrow), ContentPadding, ContentPadding + (trailing ? arrow : 0), ContentPadding);
    }
}
