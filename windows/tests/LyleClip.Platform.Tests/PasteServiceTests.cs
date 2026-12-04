using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Platform.Clipboard;
using LyleClip.Platform.Input;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Platform.Tests;

/// <summary>完整的粘贴流程:写剪贴板、面板让出焦点、原应用拿回前台、按下 Ctrl+V,全部在真实的另一个进程里发生。</summary>
public class PasteServiceTests
{
    private sealed class Rig : IDisposable
    {
        private readonly TestWorkspace _space = new();
        private readonly MessageWindow _window = new("LyleClip.Tests.Paste");
        private readonly FakePanel _panel = new();

        private Rig(TargetApp target)
        {
            Target = target;
            Store = _space.Store();
            Settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
            Foreground = new ForegroundTracker();
            Service = new PasteService(Store, Settings, _window, Foreground, () =>
            {
                Dismissals++;
                _panel.Hide();
            });
            Service.ManualPasteNeeded += () => ManualPasteRequests++;
            Log.Sink = Mark;
        }

        public TargetApp Target { get; }

        public ClipStore Store { get; }

        public SettingsStore Settings { get; }

        public ForegroundTracker Foreground { get; }

        public PasteService Service { get; }

        public MessageWindow Owner => _window;

        public FakePanel Panel => _panel;

        public int Dismissals { get; private set; }

        public int ManualPasteRequests { get; private set; }

        public List<string> Logged { get; } = [];

        public static async Task<Rig> StartAsync()
        {
            var target = await TargetApp.StartAsync();
            await Desktop.BringToFrontAsync(target.Window);
            return new Rig(target);
        }

        public ClipItem Save(string text, DateTimeOffset? date = null)
        {
            var id = Store.Save(Make.Draft(text, date: date));
            return All(Store).Single(item => item.Id == id);
        }

        /// <summary>用户按下热键:先记下正在用的应用,面板出现并拿到前台。</summary>
        public async Task OpenPanelAsync()
        {
            Mark($"before capture: foreground {Desktop.Describe(Desktop.Foreground)}; input {Desktop.DescribeInput()}");
            Foreground.Capture();
            Mark($"captured: {Desktop.Describe(Foreground.Target)}");
            await _panel.ShowAsync();
            Mark($"panel is in front; input {Desktop.DescribeInput()}");
        }

        public void Mark(string message) => Logged.Add($"{DateTime.UtcNow:mm:ss.fff} {message}");

        public async Task WaitForTargetTextAsync(string expected)
        {
            try
            {
                await UiThread.WaitUntilAsync(() => Target.Text.Replace("\r\n", "\n", StringComparison.Ordinal) == expected, $"the target to contain '{expected}'", 10_000);
            }
            catch (Xunit.Sdk.XunitException failure)
            {
                // 没粘进去时,当时谁在前台、程序自己记了什么错误,是定位问题所需要的全部线索
                var journal = await Target.SendAsync("describe-journal");
                throw new InvalidOperationException(
                    $"{failure.Message}\nTarget text: '{Target.Text}'\nForeground: {Desktop.Describe(Desktop.Foreground)}\nPanel: {Desktop.Describe(Panel.Handle)}"
                    + $"\nMessage window: {Desktop.Describe(Owner.Handle)}\nTracker target: {Desktop.Describe(Foreground.Target)}\nTarget window: {Desktop.Describe(Target.Window)}"
                    + $"\nInput now: {Desktop.DescribeInput()}\nTest log: {string.Join(" | ", Logged)}\nPanel journal: {Panel.Journal}\nTarget journal: {journal}", failure);
            }
        }

        public Task AssertTargetUntouchedAsync(int durationMs = 700) =>
            UiThread.AssertStaysAsync(() => Target.Text.Length > 0, "nothing may be typed into the target", durationMs);

        public void Dispose()
        {
            Log.Sink = message => System.Diagnostics.Debug.WriteLine(message);
            Foreground.Dispose();
            _panel.Dispose();
            _window.Dispose();
            Target.Dispose();
            _space.Dispose();
        }
    }

    private static string ClipboardText() =>
        ClipboardInspector.Read().Single(entry => entry.Format == "CF_UNICODETEXT").TextPreview!.Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public Task PastingTypesTheItemIntoTheApplicationThatWasInUse() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var item = rig.Save("pasted text");
        await rig.OpenPanelAsync();

        rig.Mark("pasting");
        rig.Service.Paste([item], PasteMode.Original);

        await rig.WaitForTargetTextAsync("pasted text");
        Assert.Equal(1, rig.Dismissals);
        Assert.Equal(0, rig.ManualPasteRequests);
        Assert.Equal(rig.Target.Window, Desktop.Foreground);
    });

    [Fact]
    public Task LineBreaksSurviveThePaste() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var item = rig.Save("line 1\nline 2\n\nline 4");
        await rig.OpenPanelAsync();

        rig.Service.Paste([item], PasteMode.Original);

        await rig.WaitForTargetTextAsync("line 1\nline 2\n\nline 4");
    });

    [Fact]
    public Task SeveralItemsArePastedAsOneList() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var items = new[] { rig.Save("alpha"), rig.Save("beta") };
        await rig.OpenPanelAsync();

        rig.Service.Paste(items, PasteMode.List(ListMarker.Dash));

        await rig.WaitForTargetTextAsync(ClipTextJoiner.Join(["alpha", "beta"], PasteMode.List(ListMarker.Dash)));
    });

    [Fact]
    public Task PastingTwiceInARowWorksBothTimes() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var first = rig.Save("one");
        var second = rig.Save("two");

        await rig.OpenPanelAsync();
        rig.Mark("pasting the first");
        rig.Service.Paste([first], PasteMode.Original);
        await rig.WaitForTargetTextAsync("one");
        await rig.OpenPanelAsync();
        rig.Mark("pasting the second");
        rig.Service.Paste([second], PasteMode.Original);

        await rig.WaitForTargetTextAsync("onetwo");
        Assert.Equal(2, rig.Dismissals);
    });

    [Fact]
    public Task CopyingOnlyFillsTheClipboardAndLeavesTheApplicationAlone() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var item = rig.Save("just copied");
        await rig.OpenPanelAsync();

        Assert.True(rig.Service.Copy([item], PasteMode.Original));

        Assert.Equal("just copied", ClipboardText());
        Assert.Equal(1, rig.Dismissals);
        await rig.AssertTargetUntouchedAsync();
    });

    [Fact]
    public Task WithAutoPasteOffPastingOnlyCopies() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        rig.Settings.Update(settings => settings with { AutoPaste = false });
        var item = rig.Save("not typed");
        await rig.OpenPanelAsync();

        rig.Service.Paste([item], PasteMode.Original);

        Assert.Equal("not typed", ClipboardText());
        await rig.AssertTargetUntouchedAsync();
    });

    [Fact]
    public Task ThePastedItemMovesToTheTopUnlessThatIsTurnedOff() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var older = rig.Save("older", At(0));
        rig.Save("newer", At(10));

        Assert.True(rig.Service.Copy([older], PasteMode.Original));
        Assert.Equal("older", All(rig.Store)[0].Preview);

        rig.Settings.Update(settings => settings with { MoveToTopAfterPasting = false });
        var newest = All(rig.Store).Single(item => item.Preview == "newer");
        Assert.True(rig.Service.Copy([newest], PasteMode.Original));
        Assert.Equal("older", All(rig.Store)[0].Preview);
    });

    [Fact]
    public Task ModifiersTheUserStillHoldsAreWaitedForSoThePasteIsExactlyCtrlV() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var item = rig.Save("clean paste");
        await rig.OpenPanelAsync();

        // 用户按着 Shift 触发了热键:此时发出去的若是 Ctrl+Shift+V,文本框不会粘贴
        Desktop.Key(VIRTUAL_KEY.VK_LSHIFT, up: false);
        try
        {
            rig.Service.Paste([item], PasteMode.Original);
            await rig.AssertTargetUntouchedAsync(400);
        }
        finally
        {
            Desktop.Key(VIRTUAL_KEY.VK_LSHIFT, up: true);
        }

        await rig.WaitForTargetTextAsync("clean paste");
        // 应用看到的按键就是不带其他修饰键的 Ctrl+V
        Assert.Contains("key V down, modifiers Control |", await rig.Target.SendAsync("describe-journal") + " |");
    });

    [Fact]
    public Task AClosedApplicationStillGetsTheContentOnTheClipboard() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var item = rig.Save("for nobody");
        await rig.OpenPanelAsync();
        rig.Target.Dispose();

        rig.Service.Paste([item], PasteMode.Original);

        Assert.Equal("for nobody", ClipboardText());
        await UiThread.AssertStaysAsync(() => rig.ManualPasteRequests > 0, "a closed target is not a permission problem", 500);
    });

    [Fact]
    public Task ContentThatIsGoneChangesNothing() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        RawClipboard.Set(rig.Owner, RawClipboard.Text("what the user had"));
        var item = rig.Save("deleted before pasting");
        rig.Store.Delete(item.Id);
        await rig.OpenPanelAsync();

        Assert.False(rig.Service.Copy([item], PasteMode.Original));
        rig.Service.Paste([item], PasteMode.Original);

        Assert.Equal("what the user had", ClipboardText());
        Assert.Equal(0, rig.Dismissals);
        await rig.AssertTargetUntouchedAsync();
    });
}
