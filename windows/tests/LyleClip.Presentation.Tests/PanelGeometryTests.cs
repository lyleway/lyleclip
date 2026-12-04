using LyleClip.Core;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation.Tests;

public class PanelGeometryTests
{
    private static readonly PixelRect Desktop = new(0, 0, 1920, 1040);

    private static CursorScreen Screen(PixelRect work, double scale = 1, int cursorX = 960, int cursorY = 500) =>
        new(new ScreenArea(work, scale), cursorX, cursorY);

    [Fact]
    public void ThePanelHugsTheChosenEdgeAtItsFullHeight()
    {
        Assert.Equal(new PixelRect(1612, 8, 1912, 728), PanelGeometry.Frame(Screen(Desktop), PanelPlacement.Right, atCursor: false));
        Assert.Equal(new PixelRect(8, 8, 308, 728), PanelGeometry.Frame(Screen(Desktop), PanelPlacement.Left, atCursor: false));
    }

    [Fact]
    public void LengthsScaleWithTheMonitorTheyAreShownOn()
    {
        var work = new PixelRect(0, 0, 2880, 1560);

        var frame = PanelGeometry.Frame(Screen(work, scale: 1.5), PanelPlacement.Right, atCursor: false);

        Assert.Equal(new PixelRect(2418, 12, 2868, 1092), frame);
    }

    [Fact]
    public void AShortScreenShrinksThePanelToFitWithItsMargins()
    {
        var frame = PanelGeometry.Frame(Screen(new PixelRect(0, 0, 1280, 600)), PanelPlacement.Right, atCursor: false);

        Assert.Equal(584, frame.Height);
        Assert.Equal(8, frame.Top);
    }

    [Fact]
    public void AtTheCursorThePanelIsCenteredOnItAndStartsJustAboveIt()
    {
        var frame = PanelGeometry.Frame(Screen(Desktop, cursorX: 960, cursorY: 200), PanelPlacement.Right, atCursor: true);

        Assert.Equal(new PixelRect(810, 160, 1110, 880), frame);
    }

    [Fact]
    public void AtTheCursorThePanelIsPulledBackInsideTheWorkArea()
    {
        var nearBottomLeft = PanelGeometry.Frame(Screen(Desktop, cursorX: 10, cursorY: 900), PanelPlacement.Right, atCursor: true);
        var nearTopRight = PanelGeometry.Frame(Screen(Desktop, cursorX: 1915, cursorY: 0), PanelPlacement.Right, atCursor: true);

        Assert.Equal(new PixelRect(8, 312, 308, 1032), nearBottomLeft);
        Assert.Equal(new PixelRect(1612, 8, 1912, 728), nearTopRight);
    }

    [Fact]
    public void ASecondaryMonitorToTheLeftUsesItsOwnNegativeCoordinates()
    {
        var work = new PixelRect(-1920, 0, 0, 1040);

        Assert.Equal(new PixelRect(-308, 8, -8, 728), PanelGeometry.Frame(Screen(work), PanelPlacement.Right, atCursor: false));
    }

    [Fact]
    public void AWorkAreaSmallerThanThePanelStillKeepsItsTopLeftCornerVisible()
    {
        var frame = PanelGeometry.Frame(Screen(new PixelRect(0, 0, 200, 100)), PanelPlacement.Right, atCursor: false);

        Assert.Equal(new PixelRect(8, 8, 308, 92), frame);
    }
}
