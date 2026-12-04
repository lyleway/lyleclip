using LyleClip.Core.Capture;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Platform.Clipboard;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Platform.Tests;

/// <summary>从另一个应用里按下复制,到出现在历史里:监听器、采集规则与存储串起来的端到端行为。</summary>
public class CapturePipelineTests
{
    private sealed class Rig : IDisposable
    {
        private readonly TestWorkspace _space = new();
        private readonly MessageWindow _window = new("LyleClip.Tests.Pipeline");
        private readonly ClipboardMonitor _monitor;

        private Rig(TargetApp target)
        {
            Target = target;
            Store = _space.Store();
            Settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
            var capture = new CaptureService(Store, Settings);
            capture.Captured += draft => Announced.Add(draft);
            _monitor = new ClipboardMonitor(_window, snapshot => capture.Capture(snapshot));
            _monitor.Start();
        }

        public TargetApp Target { get; }

        public ClipStore Store { get; }

        public SettingsStore Settings { get; }

        public List<ClipDraft> Announced { get; } = [];

        public IReadOnlyList<ClipItem> History => All(Store);

        public static async Task<Rig> StartAsync()
        {
            var target = await TargetApp.StartAsync();
            await Desktop.BringToFrontAsync(target.Window);
            return new Rig(target);
        }

        public Task WaitForHistoryAsync(int count) => UiThread.WaitUntilAsync(() => History.Count == count, $"{count} history entries (have {History.Count})", 10_000);

        public void Dispose()
        {
            _monitor.Dispose();
            _window.Dispose();
            Target.Dispose();
            _space.Dispose();
        }
    }

    [Fact]
    public Task AnApplicationThatFlushesItsClipboardStillProducesOneEntryAndOneAnnouncement() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-text-flushed", "flushed copy");
        await rig.WaitForHistoryAsync(1);
        await UiThread.AssertStaysAsync(() => rig.Announced.Count > 1 || rig.History.Count > 1, "one copy must be one entry and one announcement", 1000);

        Assert.Equal("flushed copy", rig.History[0].Preview);
    });

    [Fact]
    public Task TextImagesAndFilesBecomeEntriesOfTheRightKindWithTheirSource() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-text", "some text");
        await rig.WaitForHistoryAsync(1);
        await rig.Target.SendAsync("copy-image");
        await rig.WaitForHistoryAsync(2);
        await rig.Target.SendAsync("copy-files", @"C:\data\a.txt" + "\n" + @"C:\data\b.txt");
        await rig.WaitForHistoryAsync(3);

        var files = rig.History[0];
        var image = rig.History[1];
        var text = rig.History[2];
        Assert.Equal(ClipKind.File, files.Kind);
        Assert.Equal(@"C:\data\a.txt" + "\n" + @"C:\data\b.txt", rig.Store.FullContent(files.Id));
        Assert.Equal(ClipKind.Image, image.Kind);
        Assert.True(File.Exists(rig.Store.ImagePath(image)), "the image file must be stored");
        Assert.Equal(ClipKind.Text, text.Kind);
        Assert.All(rig.History, item => Assert.Equal(TargetApp.ExecutableName, item.SourceAppId));
        Assert.All(rig.History, item => Assert.Contains("TestTarget", item.SourceName, StringComparison.OrdinalIgnoreCase));
    });

    [Fact]
    public Task RichTextKeepsItsSourceFormatsInTheStore() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-rich", "styled");
        await rig.WaitForHistoryAsync(1);

        var rich = Assert.IsType<RichClipboardData>(rig.Store.RichData(rig.History[0].Id));
        Assert.Contains("<b>styled</b>", System.Text.Encoding.UTF8.GetString(rich.Html!), StringComparison.Ordinal);
        Assert.Contains(@"\rtf1", System.Text.Encoding.UTF8.GetString(rich.Rtf!), StringComparison.Ordinal);
    });

    [Fact]
    public Task SecretsAndExcludedApplicationsNeverReachTheHistory() => UiThread.RunAsync(async () =>
    {
        using var rig = await Rig.StartAsync();

        await rig.Target.SendAsync("copy-secret");
        await rig.Target.SendAsync("copy-history-disabled");
        rig.Settings.Update(settings => settings with { Exclusion = settings.Exclusion with { AppIds = [.. settings.Exclusion.AppIds, TargetApp.ExecutableName] } });
        await rig.Target.SendAsync("copy-text", "from an excluded application");
        await UiThread.AssertStaysAsync(() => rig.History.Count > 0, "secrets and excluded applications must stay out of the history", 1200);

        rig.Settings.Update(settings => settings with { Exclusion = new ExclusionRules() });
        await rig.Target.SendAsync("copy-text", "visible again");
        await rig.WaitForHistoryAsync(1);

        Assert.Equal("visible again", rig.History[0].Preview);
        Assert.Single(rig.Announced);
    });
}
