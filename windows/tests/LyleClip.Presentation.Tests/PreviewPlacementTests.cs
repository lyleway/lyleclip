using LyleClip.Core;

namespace LyleClip.Presentation.Tests;

public class PreviewPlacementTests
{
    private static readonly PixelRect Desktop = new(0, 0, 1920, 1040);
    private static readonly PixelRect PanelOnRight = new(1612, 8, 1912, 728);
    private static readonly PreviewMetrics Metrics = PreviewMetrics.ForScale(1);

    // 内容 400 宽、300 高,加上两侧各 18 的阴影边距
    private const int Width = 436;
    private const int Height = 336;

    [Fact]
    public void TheBubbleSitsBesideThePanelWithItsArrowPointingAtTheCard()
    {
        var frame = PreviewPlacement.Compute(PanelOnRight, cardCenterY: 200, preferLeft: true, Width, Height, Desktop, Metrics);

        Assert.Equal(new PixelRect(1188, 142, 1624, 478), frame.Window);
        Assert.Equal(40, frame.ArrowY);
        Assert.True(frame.ArrowOnTrailingEdge);
    }

    [Fact]
    public void TheBubbleOfALeftPanelOpensToItsRight()
    {
        var panel = new PixelRect(8, 8, 308, 728);

        var frame = PreviewPlacement.Compute(panel, cardCenterY: 200, preferLeft: false, Width, Height, Desktop, Metrics);

        Assert.Equal(296, frame.Window.Left);
        Assert.False(frame.ArrowOnTrailingEdge);
    }

    [Fact]
    public void ABubbleNeverLeavesTheWorkAreaVerticallyAndTheArrowFollowsTheCard()
    {
        var screen = new PixelRect(0, 0, 1920, 700);

        var low = PreviewPlacement.Compute(PanelOnRight, cardCenterY: 690, preferLeft: true, Width, Height, screen, Metrics);
        var high = PreviewPlacement.Compute(PanelOnRight, cardCenterY: 10, preferLeft: true, Width, Height, screen, Metrics);

        Assert.Equal(700 - Height + 18, low.Window.Top);
        Assert.Equal(690 - low.Window.Top - 18, low.ArrowY);
        Assert.Equal(-18, high.Window.Top);
        Assert.Equal(10, high.ArrowY);
    }

    [Fact]
    public void WithoutAKnownCardTheArrowPointsNearThePanelTop()
    {
        var frame = PreviewPlacement.Compute(PanelOnRight, cardCenterY: null, preferLeft: true, Width, Height, Desktop, Metrics);

        Assert.Equal(PanelOnRight.Top - 18, frame.Window.Top);
        Assert.Equal(40, frame.ArrowY);
    }

    [Fact]
    public void ABubbleThatDoesNotFitOnTheChosenSideSwitchesToTheOtherOne()
    {
        // 光标处唤出的面板靠近屏幕左缘:左侧放不下 400 宽的气泡
        var panel = new PixelRect(100, 100, 400, 820);

        var frame = PreviewPlacement.Compute(panel, cardCenterY: 200, preferLeft: true, Width, Height, Desktop, Metrics);

        Assert.Equal(400 + 6 - 18, frame.Window.Left);
        Assert.False(frame.ArrowOnTrailingEdge);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void WhenNeitherSideFitsTheChosenSideIsKept(bool preferLeft, bool expectedOnLeft)
    {
        var narrow = new PixelRect(0, 0, 700, 1040);
        var panel = new PixelRect(200, 8, 500, 728);

        var frame = PreviewPlacement.Compute(panel, cardCenterY: 200, preferLeft, Width, Height, narrow, Metrics);

        Assert.Equal(expectedOnLeft, frame.ArrowOnTrailingEdge);
    }

    [Fact]
    public void MetricsScaleWithTheMonitor()
    {
        var metrics = PreviewMetrics.ForScale(1.5);

        Assert.Equal(new PreviewMetrics(27, 60, 9), metrics);
    }
}
