using LyleClip.Core;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

public class WindowOwnerTests
{
    [Fact]
    public Task AWindowKnowsWhichApplicationOwnsIt() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();
        var window = new HWND(target.Window);

        Assert.Equal((uint)target.ProcessId, WindowOwner.ProcessId(window));
        var identity = Assert.IsType<AppIdentity>(WindowOwner.Identity(window));
        Assert.Equal(TargetApp.ExecutableName, identity.Id);
        Assert.Contains("TestTarget", identity.Name, StringComparison.OrdinalIgnoreCase);
        Assert.False(WindowOwner.IsIsolatedFromInput(window));
    });

    [Fact]
    public void NoWindowHasNoOwner()
    {
        Assert.Null(WindowOwner.Identity(HWND.Null));
        Assert.Null(WindowOwner.Identity(new HWND(0x7FFF_FFF0)));
    }
}
