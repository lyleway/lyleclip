using LyleClip.Platform.Shell;
using Windows.Win32;

namespace LyleClip.Platform.Tests;

public class TrayIconTests
{
    private const uint CallbackMessage = 0x8001;
    private const uint SelectEvent = 0x400;
    private const uint KeySelectEvent = 0x401;
    private const uint ContextMenuEvent = 0x7B;
    private const uint MouseMoveEvent = 0x200;

    private static nint Event(uint kind) => (nint)(kind | (1u << 16));

    private static nuint Point(int x, int y) => (nuint)(uint)((ushort)x | ((ushort)y << 16));

    [Fact]
    public Task SelectingTheIconWithTheMouseOrTheKeyboardRaisesSelected() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Tray", receivesBroadcasts: true);
        using var tray = new TrayIcon(window);
        var selected = 0;
        tray.Selected += () => selected++;

        Desktop.Send(window.Handle, CallbackMessage, 0, Event(SelectEvent));
        Desktop.Send(window.Handle, CallbackMessage, 0, Event(KeySelectEvent));
        Desktop.Send(window.Handle, CallbackMessage, 0, Event(MouseMoveEvent));

        Assert.Equal(2, selected);
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheContextMenuRequestCarriesScreenCoordinatesIncludingNegativeOnes() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Tray", receivesBroadcasts: true);
        using var tray = new TrayIcon(window);
        var requests = new List<(int X, int Y)>();
        tray.ContextRequested += (x, y) => requests.Add((x, y));

        Desktop.Send(window.Handle, CallbackMessage, Point(1850, 1040), Event(ContextMenuEvent));
        Desktop.Send(window.Handle, CallbackMessage, Point(-120, 30), Event(ContextMenuEvent));

        Assert.Equal([(1850, 1040), (-120, 30)], requests);
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheIconAppearsInTheNotificationAreaAndIsRemovedWhenHidden() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Tray", receivesBroadcasts: true);
        using var tray = new TrayIcon(window);
        using var icon = NativeIcon.Load(Path.Combine(Environment.SystemDirectory, "notepad.exe"), NativeIcon.SmallSize)
            ?? throw new InvalidOperationException("notepad.exe has no icon");

        tray.Show(icon.Handle, "LyleClip");
        var shown = tray.Bounds();
        tray.Hide();

        Assert.NotNull(shown);
        Assert.True(shown.Value.Width > 0 && shown.Value.Height > 0, $"icon bounds {shown}");
        Assert.Null(tray.Bounds());
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheIconIsKeptWhenTheTaskbarAnnouncesItselfWhileTheIconStillExists() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Tray", receivesBroadcasts: true);
        using var tray = new TrayIcon(window);
        using var icon = NativeIcon.Load(Path.Combine(Environment.SystemDirectory, "notepad.exe"), NativeIcon.SmallSize)!;
        tray.Show(icon.Handle, "LyleClip");

        Desktop.Send(window.Handle, PInvoke.RegisterWindowMessage("TaskbarCreated"));
        var afterAnnouncement = tray.Bounds();
        tray.Hide();

        Assert.NotNull(afterAnnouncement);
        Assert.Null(tray.Bounds());
        return Task.CompletedTask;
    });

    [Fact]
    public Task AHiddenIconIsNotBroughtBackByATaskbarAnnouncement() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Tray", receivesBroadcasts: true);
        using var tray = new TrayIcon(window);
        using var icon = NativeIcon.Load(Path.Combine(Environment.SystemDirectory, "notepad.exe"), NativeIcon.SmallSize)!;
        tray.Show(icon.Handle, "LyleClip");
        tray.Hide();

        Desktop.Send(window.Handle, PInvoke.RegisterWindowMessage("TaskbarCreated"));

        Assert.Null(tray.Bounds());
        return Task.CompletedTask;
    });
}
