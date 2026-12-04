using System.Text;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Platform.Clipboard;

namespace LyleClip.Platform.Tests;

/// <summary>另一个进程里的应用复制内容,监听器要及时、完整、不重复地采集到,并带上来源。</summary>
public class ClipboardMonitorTests
{
    private sealed class Rig : IDisposable
    {
        private readonly MessageWindow _window = new("LyleClip.Tests.Monitor");

        private Rig(TargetApp target)
        {
            Target = target;
            Monitor = new ClipboardMonitor(_window, Snapshots.Add);
            Monitor.Start();
        }

        public TargetApp Target { get; }

        public ClipboardMonitor Monitor { get; }

        public List<ClipboardSnapshot> Snapshots { get; } = [];

        /// <summary>目标应用要在前台:用户复制时,前台的就是正在使用的应用,来源识别依赖这一点。</summary>
        public static async Task<Rig> StartAsync()
        {
            var target = await TargetApp.StartAsync();
            await Desktop.BringToFrontAsync(target.Window);
            return new Rig(target);
        }

        public Task WaitForSnapshotsAsync(int count) => UiThread.WaitUntilAsync(() => Snapshots.Count >= count, $"{count} captured snapshot(s)", 10_000);

        public void Dispose()
        {
            Monitor.Dispose();
            _window.Dispose();
            Target.Dispose();
        }
    }

    [Fact]
    public Task ACopyInAnotherApplicationIsCapturedWithItsSource() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-text", "from another app");
        await rig.WaitForSnapshotsAsync(1);

        var snapshot = Assert.Single(rig.Snapshots);
        Assert.Equal("from another app", snapshot.Text);
        Assert.Equal(TargetApp.ExecutableName, snapshot.SourceAppId);
        Assert.Contains("TestTarget", snapshot.SourceName, StringComparison.OrdinalIgnoreCase);
    });

    [Fact]
    public Task RichTextArrivesWithItsHtmlAndRtf() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-rich", "hello");
        await rig.WaitForSnapshotsAsync(1);

        var snapshot = rig.Snapshots[0];
        Assert.Equal("hello", snapshot.Text);
        Assert.Contains(@"\rtf1", Encoding.UTF8.GetString(snapshot.Rtf!), StringComparison.Ordinal);
        Assert.Contains("<b>hello</b>", Encoding.UTF8.GetString(snapshot.Html!), StringComparison.Ordinal);
    });

    [Fact]
    public Task AnImageArrivesAsAPngWithTheRightColors() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-image");
        await rig.WaitForSnapshotsAsync(1);

        var snapshot = rig.Snapshots[0];
        Assert.Null(snapshot.Text);
        var (width, height, bgra) = TestImages.Decode(Assert.IsType<byte[]>(snapshot.ImageData));
        Assert.Equal((4, 2), (width, height));
        TestImages.AssertPixel(TestImages.Red, bgra, 0);
        TestImages.AssertPixel(TestImages.Blue, bgra, 3);
    });

    [Fact]
    public Task CopiedFilesArriveAsPaths() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        var first = Path.Combine(Path.GetTempPath(), "lyleclip monitor one.txt");
        var second = Path.Combine(Path.GetTempPath(), "二.txt");

        await rig.Target.SendAsync("copy-files", $"{first}\n{second}");
        await rig.WaitForSnapshotsAsync(1);

        Assert.Equal([first, second], rig.Snapshots[0].FilePaths);
    });

    [Fact]
    public Task PasswordManagerStyleCopiesCarryThePrivacyFormats() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-secret");
        await rig.WaitForSnapshotsAsync(1);
        await rig.Target.SendAsync("copy-history-disabled");
        await rig.WaitForSnapshotsAsync(2);

        Assert.Contains("ExcludeClipboardContentFromMonitorProcessing", rig.Snapshots[0].Formats);
        Assert.Contains(ExclusionRules.HistoryDisabledFormat, rig.Snapshots[1].Formats);
    });

    [Fact]
    public Task OneCopyIsCapturedOnceEvenIfItIsAlsoReadOnDemand() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-text", "once");
        await rig.Monitor.CaptureNowAsync();
        await UiThread.AssertStaysAsync(() => rig.Snapshots.Count > 1, "the same copy must not be captured twice", 800);

        Assert.Equal("once", Assert.Single(rig.Snapshots).Text);
    });

    [Fact]
    public Task AReadOnDemandDoesNotNeedTheChangeNotification() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        rig.Monitor.Dispose();

        await rig.Target.SendAsync("copy-text", "no notification");
        await rig.Monitor.CaptureNowAsync();

        Assert.Equal("no notification", Assert.Single(rig.Snapshots).Text);
    });

    [Fact]
    public Task AReadOnDemandWaitsForTheReadAlreadyUnderWay() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        rig.Monitor.Dispose();
        await rig.Target.SendAsync("copy-text", "under way");

        var first = rig.Monitor.CaptureNowAsync();
        await rig.Monitor.CaptureNowAsync();

        // 调用方马上要去历史里取最新一条:第二次调用不能抢在第一次读完之前返回
        Assert.Equal("under way", Assert.Single(rig.Snapshots).Text);
        await first;
    });

    [Fact]
    public Task PausedChangesAreSkippedAndNotCapturedAfterResuming() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        rig.Monitor.IsPaused = true;

        await rig.Target.SendAsync("copy-text", "while paused");
        await UiThread.AssertStaysAsync(() => rig.Snapshots.Count > 0, "nothing is captured while paused", 800);
        rig.Monitor.IsPaused = false;
        await rig.Target.SendAsync("copy-text", "after resuming");
        await rig.WaitForSnapshotsAsync(1);
        await UiThread.AssertStaysAsync(() => rig.Snapshots.Count > 1, "the paused copy must not show up later", 800);

        Assert.Equal("after resuming", Assert.Single(rig.Snapshots).Text);
    });

    [Fact]
    public Task ABurstOfCopiesEndsWithTheLastOneAndNeverRepeats() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        for (var index = 1; index <= 6; index++) await rig.Target.SendAsync("copy-text", $"copy {index}");
        await UiThread.WaitUntilAsync(() => rig.Snapshots.Count > 0 && rig.Snapshots[^1].Text == "copy 6", "the last copy to be captured", 10_000);
        await UiThread.AssertStaysAsync(() => rig.Snapshots[^1].Text != "copy 6", "nothing is captured after the last copy", 500);

        var texts = rig.Snapshots.Select(snapshot => snapshot.Text!).ToList();
        Assert.Equal(texts.Distinct().Count(), texts.Count);
        Assert.Equal(texts.Order(StringComparer.Ordinal), texts);
    });

    [Fact]
    public Task TheProgramsOwnWritesAreNotCaptured() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        using var owner = new MessageWindow("LyleClip.Tests.Writer");

        Assert.True(new ClipboardWriter(owner).Write(new ClipboardPayload { Text = "pasted by us" }));

        await UiThread.AssertStaysAsync(() => rig.Snapshots.Count > 0, "pasting must not create a new history entry", 800);
    });

    [Fact]
    public Task AStoppedMonitorCapturesNothing() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();
        rig.Monitor.Dispose();

        await rig.Target.SendAsync("copy-text", "nobody listens");

        await UiThread.AssertStaysAsync(() => rig.Snapshots.Count > 0, "a disposed monitor must stay silent", 800);
    });
}
