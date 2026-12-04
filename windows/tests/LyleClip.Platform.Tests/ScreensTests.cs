using LyleClip.Platform.Shell;

namespace LyleClip.Platform.Tests;

public class ScreensTests
{
    [Fact]
    public void TheScreenUnderTheCursorHasAUsableWorkArea()
    {
        var screen = Screens.UnderCursor();

        Assert.True(screen.WorkArea.Width >= 640, $"work area {screen.WorkArea}");
        Assert.True(screen.WorkArea.Height >= 400, $"work area {screen.WorkArea}");
        Assert.InRange(screen.Scale, 1.0, 6.0);
    }
}
