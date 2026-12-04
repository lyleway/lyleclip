using LyleClip.Core;

namespace LyleClip.Presentation.Tests;

public class PopupAnchorTests
{
    private static readonly PixelRect Work = new(0, 0, 1920, 1040);

    [Fact]
    public void AMenuFromTheBottomTaskbarGrowsUpwardFromItsEdge() =>
        Assert.Equal(new PopupAnchor(1800, 1040, PopupSide.Above), PopupAnchor.For(1800, 1060, Work));

    [Fact]
    public void AMenuFromATopTaskbarGrowsDownwardFromItsEdge() =>
        Assert.Equal(new PopupAnchor(1800, 48, PopupSide.Below), PopupAnchor.For(1800, 20, new PixelRect(0, 48, 1920, 1080)));

    [Fact]
    public void AMenuFromASideTaskbarGrowsTowardTheScreen()
    {
        Assert.Equal(new PopupAnchor(1872, 600, PopupSide.LeftOf), PopupAnchor.For(1900, 600, new PixelRect(0, 0, 1872, 1080)));
        Assert.Equal(new PopupAnchor(60, 600, PopupSide.RightOf), PopupAnchor.For(30, 600, new PixelRect(60, 0, 1920, 1080)));
    }

    [Fact]
    public void AClickInsideTheWorkAreaOpensTheMenuRightThere() =>
        Assert.Equal(new PopupAnchor(900, 500, PopupSide.Below), PopupAnchor.For(900, 500, Work));
}
