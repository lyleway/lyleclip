using LyleClip.Core;
using LyleClip.Platform.Shell;

namespace LyleClip.Platform.Tests;

public class WindowPlacementTests
{
    [Fact]
    public Task AWindowIsPlacedAtExactPhysicalPixelsWithoutStealingTheForeground() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();
        using var panel = new FakePanel();
        await panel.ShowAsync();
        await Desktop.BringToFrontAsync(target.Window);

        WindowPlacement.Place(panel.Handle, new PixelRect(120, 140, 520, 440));

        Assert.Equal((120, 140, 400, 300), Desktop.Bounds(panel.Handle));
        Assert.Equal(target.Window, Desktop.Foreground);
    });
}
