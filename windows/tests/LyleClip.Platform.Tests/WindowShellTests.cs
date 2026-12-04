using System.Runtime.InteropServices;
using LyleClip.Platform.Input;
using LyleClip.Platform.Shell;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;

namespace LyleClip.Platform.Tests;

public class WindowShellTests
{
    private const uint SettingChange = 0x1A; // WM_SETTINGCHANGE

    [Fact]
    public Task TheBackdropIsAppliedExactlyWhenTheSystemSupportsIt() => UiThread.RunAsync(() =>
    {
        using var panel = new FakePanel();
        var window = panel.Handle;

        var applied = WindowEffects.TryApplyBackdrop(window);

        Assert.Equal(WindowEffects.SupportsBackdrop, applied);
        if (applied) Assert.Equal(3, Attribute(window, DWMWINDOWATTRIBUTE.DWMWA_SYSTEMBACKDROP_TYPE));
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheAppliedMaterialFollowsTheRequestedBrightness() => UiThread.RunAsync(() =>
    {
        using var panel = new FakePanel();
        var window = panel.Handle;

        Assert.True(WindowEffects.TrySetDark(window, true));
        Assert.Equal(1, Attribute(window, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE));
        Assert.True(WindowEffects.TrySetDark(window, false));
        Assert.Equal(0, Attribute(window, DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE));
        return Task.CompletedTask;
    });

    [Fact]
    public Task WindowsWithRoundedCornersAskTheSystemForThem() => UiThread.RunAsync(() =>
    {
        using var panel = new FakePanel();
        var window = panel.Handle;

        var rounded = WindowEffects.TryRoundCorners(window);

        if (WindowEffects.SupportsBackdrop) Assert.True(rounded);
        if (rounded) Assert.Equal(2, Attribute(window, DWMWINDOWATTRIBUTE.DWMWA_WINDOW_CORNER_PREFERENCE));
        return Task.CompletedTask;
    });

    [Fact]
    public Task ABackgroundWindowTakesTheForegroundForTheUserWhoJustAskedForIt() => UiThread.RunAsync(async () =>
    {
        using var target = await TargetApp.StartAsync();
        await Desktop.BringToFrontAsync(target.Window);
        using var panel = new FakePanel();
        panel.ShowWithoutActivating();
        Assert.Equal(target.Window, Desktop.Foreground);

        var taken = WindowActivation.Take(panel.Handle);

        Assert.True(taken, $"foreground is {Desktop.Describe(Desktop.Foreground)}");
        Assert.Equal(panel.Handle, Desktop.Foreground);
    });

    [Fact]
    public Task TakingAWindowThatIsAlreadyInFrontSucceedsWithoutDisturbingAnything() => UiThread.RunAsync(async () =>
    {
        using var panel = new FakePanel();
        await panel.ShowAsync();

        Assert.True(WindowActivation.Take(panel.Handle));
        Assert.Equal(panel.Handle, Desktop.Foreground);
    });

    [Fact]
    public Task TheThemeIsReReadWhenTheSystemAnnouncesAColorChange() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Theme", receivesBroadcasts: true);
        var theme = new SystemTheme(window);
        var changes = 0;
        theme.Changed += () => changes++;

        Announce(window.Handle, "ImmersiveColorSet");
        Announce(window.Handle, "intl");
        Announce(window.Handle, null);

        Assert.Equal(1, changes);
        Assert.Equal(SystemTheme.ReadIsDark(), theme.IsDark);
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheAccentColorIsOpaqueAndNotBlack() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.Theme", receivesBroadcasts: true);

        var accent = new SystemTheme(window).Accent;

        Assert.Equal(1.0, accent.Alpha);
        Assert.True(accent.Red + accent.Green + accent.Blue > 0, $"accent {accent}");
        return Task.CompletedTask;
    });

    private static void Announce(nint window, string? area)
    {
        var text = area is null ? 0 : Marshal.StringToHGlobalUni(area);
        try
        {
            Desktop.Send(window, SettingChange, 0, text);
        }
        finally
        {
            if (text != 0) Marshal.FreeHGlobal(text);
        }
    }

    private static unsafe int Attribute(nint window, DWMWINDOWATTRIBUTE attribute)
    {
        var value = -1;
        PInvoke.DwmGetWindowAttribute(new HWND(window), attribute, &value, sizeof(int)).ThrowOnFailure();
        return value;
    }
}
