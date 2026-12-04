using LyleClip.Platform.Input;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace LyleClip.Platform.Tests;

public class ForegroundTrackerTests
{
    [Fact]
    public Task TheApplicationInUseBecomesTheTarget() => UiThread.RunAsync(async () =>
    {
        using var tracker = new ForegroundTracker();
        using var target = await TargetApp.StartAsync();

        await Desktop.BringToFrontAsync(target.Window);

        await UiThread.WaitUntilAsync(() => tracker.Target == target.Window, "the test target to be remembered");
        Assert.False(tracker.IsTargetIsolatedFromInput);
    });

    [Fact]
    public Task OwnWindowsAreNeverTheTarget() => UiThread.RunAsync(async () =>
    {
        using var tracker = new ForegroundTracker();
        using var target = await TargetApp.StartAsync();
        using var panel = new FakePanel();
        await Desktop.BringToFrontAsync(target.Window);
        await UiThread.WaitUntilAsync(() => tracker.Target == target.Window, "the test target to be remembered");

        await panel.ShowAsync();
        tracker.Capture();

        Assert.Equal(panel.Handle, Desktop.Foreground);
        Assert.Equal(target.Window, tracker.Target);
    });

    [Fact]
    public Task ReadingTheForegroundOnDemandDoesNotWaitForTheEvent() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        using var tracker = new ForegroundTracker();

        tracker.Capture();

        Assert.Equal(target.Window, tracker.Target);
    });

    [Fact]
    public Task RestoringBringsTheTargetBackToTheFront() => UiThread.RunAsync(async () =>
    {
        using var tracker = new ForegroundTracker();
        using var target = await TargetApp.StartAsync();
        using var panel = new FakePanel();
        await Desktop.BringToFrontAsync(target.Window);
        tracker.Capture();
        await panel.ShowAsync();
        panel.Hide();

        var restored = await tracker.RestoreAsync();

        Assert.True(restored);
        Assert.Equal(target.Window, Desktop.Foreground);
    });

    [Fact]
    public Task AClosedTargetCannotBeRestoredAndIsForgotten() => UiThread.RunAsync(async () =>
    {
        using var tracker = new ForegroundTracker();
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        tracker.Capture();
        Assert.Equal(target.Window, tracker.Target);

        target.Dispose();

        Assert.Equal(0, tracker.Target);
        Assert.False(await tracker.RestoreAsync());
        Assert.False(tracker.IsTargetIsolatedFromInput);
    });

    [Fact]
    public Task TheTaskbarIsNotAnApplication() => UiThread.RunAsync(async () =>
    {
        using var tracker = new ForegroundTracker();
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        tracker.Capture();
        var taskbar = Desktop.Taskbar;
        Assert.NotEqual(0, taskbar);

        PInvoke.SetForegroundWindow(new HWND(taskbar));
        await UiThread.WaitUntilAsync(() => Desktop.Foreground == taskbar, "the taskbar to become the foreground window");
        tracker.Capture();

        Assert.Equal(target.Window, tracker.Target);
    });
}
