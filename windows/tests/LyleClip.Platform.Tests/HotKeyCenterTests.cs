using LyleClip.Core.Settings;
using LyleClip.Platform.Input;
using static LyleClip.DesktopKit.VirtualKey;

namespace LyleClip.Platform.Tests;

public class HotKeyCenterTests
{
    private const HotKeyModifiers CtrlAltShift = HotKeyModifiers.Control | HotKeyModifiers.Alt | HotKeyModifiers.Shift;

    /// <summary>Ctrl+Alt+Shift+F13…F24 没有任何程序使用,不会与系统或其他快捷键冲突。</summary>
    private static HotKeySpec Chord(VirtualKey key) => new((uint)key, CtrlAltShift);

    private static void Press(VirtualKey key) => Desktop.Chord(Control, Alt, Shift, key);

    [Fact]
    public Task PressingARegisteredChordRunsItsActionOnce() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var center = new HotKeyCenter(window);
        var runs = 0;
        Assert.Equal(HotKeyRegistration.Registered, center.Register(1, Chord(F13), () => runs++));

        Press(F13);

        await UiThread.WaitUntilAsync(() => runs == 1, "the hotkey action to run");
        await UiThread.AssertStaysAsync(() => runs > 1, "one key press must run the action once", 400);
    });

    [Fact]
    public Task HoldingTheKeyDownDoesNotRepeatTheAction() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var center = new HotKeyCenter(window);
        var runs = 0;
        center.Register(1, Chord(F13), () => runs++);

        Desktop.Chord(6, Control, Alt, Shift, F13);

        await UiThread.WaitUntilAsync(() => runs == 1, "the hotkey action to run");
        await UiThread.AssertStaysAsync(() => runs > 1, "auto-repeat must not trigger the action again", 400);
    });

    [Fact]
    public Task EachChordRunsItsOwnAction() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var center = new HotKeyCenter(window);
        List<string> runs = [];
        center.Register(1, Chord(F13), () => runs.Add("first"));
        center.Register(2, Chord(F14), () => runs.Add("second"));

        Press(F14);
        await UiThread.WaitUntilAsync(() => runs.Count == 1, "the second action to run");
        Press(F13);
        await UiThread.WaitUntilAsync(() => runs.Count == 2, "the first action to run");

        Assert.Equal(["second", "first"], runs);
    });

    [Fact]
    public Task AChordTakenByAnotherWindowIsReportedAsInUse() => UiThread.RunAsync(() =>
    {
        using var firstWindow = new MessageWindow("LyleClip.Tests.HotKeys.First");
        using var secondWindow = new MessageWindow("LyleClip.Tests.HotKeys.Second");
        using var first = new HotKeyCenter(firstWindow);
        using var second = new HotKeyCenter(secondWindow);

        Assert.Equal(HotKeyRegistration.Registered, first.Register(1, Chord(F13), () => { }));

        Assert.Equal(HotKeyRegistration.InUse, second.Register(1, Chord(F13), () => { }));
        return Task.CompletedTask;
    });

    [Fact]
    public Task ReRegisteringAnIdMovesItToTheNewChord() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var center = new HotKeyCenter(window);
        var runs = 0;
        center.Register(1, Chord(F13), () => runs++);
        center.Register(1, Chord(F14), () => runs++);

        Press(F13);
        await UiThread.AssertStaysAsync(() => runs > 0, "the old chord must no longer work", 400);
        Press(F14);

        await UiThread.WaitUntilAsync(() => runs == 1, "the new chord to work");
    });

    [Fact]
    public Task AFailedReRegistrationLeavesNoStaleChordBehind() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var otherWindow = new MessageWindow("LyleClip.Tests.HotKeys.Other");
        using var center = new HotKeyCenter(window);
        using var other = new HotKeyCenter(otherWindow);
        var runs = 0;
        other.Register(9, Chord(F14), () => { });
        center.Register(1, Chord(F13), () => runs++);

        Assert.Equal(HotKeyRegistration.InUse, center.Register(1, Chord(F14), () => runs++));

        Press(F13);
        await UiThread.AssertStaysAsync(() => runs > 0, "after a failed move the id must not keep its old chord", 400);
    });

    [Fact]
    public Task UnregisteringStopsTheChordAndFreesItForOthers() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var center = new HotKeyCenter(window);
        var runs = 0;
        center.Register(1, Chord(F13), () => runs++);

        center.Unregister(1);
        Press(F13);

        await UiThread.AssertStaysAsync(() => runs > 0, "an unregistered chord must not run", 400);
        using var otherWindow = new MessageWindow("LyleClip.Tests.HotKeys.Other");
        using var other = new HotKeyCenter(otherWindow);
        Assert.Equal(HotKeyRegistration.Registered, other.Register(1, Chord(F13), () => { }));
    });

    [Fact]
    public Task DisposingReleasesEveryChord() => UiThread.RunAsync(() =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        var center = new HotKeyCenter(window);
        center.Register(1, Chord(F13), () => { });
        center.Register(2, Chord(F14), () => { });

        center.Dispose();

        using var otherWindow = new MessageWindow("LyleClip.Tests.HotKeys.Other");
        using var other = new HotKeyCenter(otherWindow);
        Assert.Equal(HotKeyRegistration.Registered, other.Register(1, Chord(F13), () => { }));
        Assert.Equal(HotKeyRegistration.Registered, other.Register(2, Chord(F14), () => { }));
        return Task.CompletedTask;
    });

    [Fact]
    public Task TheDefaultChordsAreFreeOnAFreshWindowsAndWork() => UiThread.RunAsync(async () =>
    {
        using var window = new MessageWindow("LyleClip.Tests.HotKeys");
        using var center = new HotKeyCenter(window);
        var runs = 0;

        Assert.Equal(HotKeyRegistration.Registered, center.Register(1, HotKeySpec.DefaultPanel, () => runs++));
        Assert.Equal(HotKeyRegistration.Registered, center.Register(2, HotKeySpec.DefaultCursor, () => runs += 10));

        Desktop.Chord(LeftWin, Alt, V);
        await UiThread.WaitUntilAsync(() => runs == 1, "Win+Alt+V to run the panel action");
        Desktop.Chord(Control, LeftWin, Alt, V);
        await UiThread.WaitUntilAsync(() => runs == 11, "Ctrl+Win+Alt+V to run the cursor action");
    });
}
