using LyleClip.Core.Capture;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Core.Tests;

public sealed class CaptureServiceTests : IDisposable
{
    private readonly TestWorkspace _space = new();
    private readonly ManualClock _clock = new(DateTimeOffset.UtcNow);

    public void Dispose() => _space.Dispose();

    private (CaptureService Service, Core.Storage.ClipStore Store, SettingsStore Settings) Create()
    {
        var store = _space.Store();
        var settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
        return (new CaptureService(store, settings, _clock), store, settings);
    }

    [Fact]
    public void ACapturedSnapshotBecomesAHistoryEntryAndIsAnnounced()
    {
        var (service, store, _) = Create();
        List<ClipDraft> announced = [];
        service.Captured += announced.Add;

        var draft = service.Capture(new ClipboardSnapshot { Text = "hello", SourceAppId = "notepad.exe", SourceName = "Notepad" });

        Assert.NotNull(draft);
        var item = Assert.Single(All(store));
        Assert.Equal("hello", item.Preview);
        Assert.Equal("Notepad", item.SourceName);
        Assert.Equal([draft], announced);
    }

    [Fact]
    public void IgnoredContentIsNeitherSavedNorAnnounced()
    {
        var (service, store, _) = Create();
        var announced = 0;
        service.Captured += _ => announced++;

        Assert.Null(service.Capture(new ClipboardSnapshot { Text = "secret", SourceAppId = "1password.exe" }));
        Assert.Null(service.Capture(new ClipboardSnapshot { Text = "secret", Formats = ["ExcludeClipboardContentFromMonitorProcessing"] }));
        Assert.Null(service.Capture(new ClipboardSnapshot { Text = "   " }));

        Assert.Empty(All(store));
        Assert.Equal(0, announced);
    }

    [Fact]
    public void ChangedExclusionRulesApplyToTheNextCapture()
    {
        var (service, store, settings) = Create();
        Assert.NotNull(service.Capture(new ClipboardSnapshot { Text = "token-1234" }));

        settings.Update(current => current with { Exclusion = current.Exclusion with { RegexPatterns = ["^token-"] } });
        Assert.Null(service.Capture(new ClipboardSnapshot { Text = "token-5678" }));
        Assert.Single(All(store));

        settings.Update(current => current with { Exclusion = current.Exclusion with { RegexPatterns = [] } });
        Assert.NotNull(service.Capture(new ClipboardSnapshot { Text = "token-5678" }));
        Assert.Equal(2, All(store).Count);
    }

    [Fact]
    public void HistoryIsTrimmedToTheConfiguredLimitAfterEachCapture()
    {
        var (service, store, settings) = Create();
        settings.Update(current => current with { MaxItems = 3 });

        foreach (var index in Enumerable.Range(0, 6)) service.Capture(new ClipboardSnapshot { Text = $"clip {index}" });

        Assert.Equal(["clip 5", "clip 4", "clip 3"], All(store).Select(item => item.Preview));
    }

    [Fact]
    public void CopyingTheSameContentAgainLaterDoesNotAddAnEntryButMovesItToTheTop()
    {
        var (service, store, _) = Create();
        service.Capture(new ClipboardSnapshot { Text = "again" });
        service.Capture(new ClipboardSnapshot { Text = "other" });
        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.NotNull(service.Capture(new ClipboardSnapshot { Text = "  again\n" }));

        Assert.Equal(["again", "other"], All(store).Select(item => item.Preview.Trim()));
    }

    [Fact]
    public void AnEchoOfTheSameCopyIsNeitherSavedNorAnnouncedAgain()
    {
        var (service, store, _) = Create();
        var announced = 0;
        service.Captured += _ => announced++;

        Assert.NotNull(service.Capture(new ClipboardSnapshot { Text = "copied once" }));
        _clock.Advance(TimeSpan.FromMilliseconds(200));
        Assert.Null(service.Capture(new ClipboardSnapshot { Text = "copied once", SourceName = "refreshed by the system" }));

        Assert.Equal(1, announced);
        Assert.Single(All(store));
    }

    [Fact]
    public void TheSameContentIsCapturedAgainOnceTheEchoWindowHasPassed()
    {
        var (service, _, _) = Create();
        var announced = 0;
        service.Captured += _ => announced++;

        service.Capture(new ClipboardSnapshot { Text = "repeat" });
        _clock.Advance(TimeSpan.FromSeconds(2));
        service.Capture(new ClipboardSnapshot { Text = "repeat" });

        Assert.Equal(2, announced);
    }

    [Fact]
    public void ADifferentCopyInBetweenMeansItIsNotAnEcho()
    {
        var (service, _, _) = Create();
        var announced = 0;
        service.Captured += _ => announced++;

        service.Capture(new ClipboardSnapshot { Text = "first" });
        service.Capture(new ClipboardSnapshot { Text = "second" });
        service.Capture(new ClipboardSnapshot { Text = "first" });

        Assert.Equal(3, announced);
    }

    [Fact]
    public void AnImageSnapshotIsStoredAsAnImage()
    {
        var (service, store, _) = Create();
        service.Capture(new ClipboardSnapshot { ImageData = [1, 2, 3, 4], ImageExtension = "png" });
        var item = Assert.Single(All(store));
        Assert.Equal(ClipKind.Image, item.Kind);
        Assert.True(File.Exists(store.ImagePath(item)));
    }
}
