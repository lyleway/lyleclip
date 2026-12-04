using LyleClip.Platform.Shell;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

/// <summary>屏幕、窗口摆放、正在运行的应用与窗口所属应用的查询。</summary>
public class DesktopIntegrationTests
{
    [Fact]
    public void TheScreenUnderTheCursorHasAUsableWorkArea()
    {
        var screen = Screens.UnderCursor();

        Assert.True(screen.WorkArea.Width >= 640, $"work area {screen.WorkArea}");
        Assert.True(screen.WorkArea.Height >= 400, $"work area {screen.WorkArea}");
        Assert.InRange(screen.Scale, 1.0, 6.0);
    }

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

    [Fact]
    public Task RunningAppsListsOtherProgramsWindowsOncePerProgram() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();

        var apps = RunningApps.List();

        var found = Assert.Single(apps, app => app.Id == TargetApp.ExecutableName);
        Assert.Contains("TestTarget", found.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(apps.Count, apps.Select(app => app.Id).Distinct().Count());
        Assert.Equal(apps.OrderBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase), apps);
        Assert.DoesNotContain(apps, app => app.Id == Path.GetFileName(Environment.ProcessPath)?.ToLowerInvariant());
    });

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
