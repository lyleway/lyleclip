using LyleClip.Core.Capture;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using static LyleClip.TestKit.Samples;

namespace LyleClip.Core.Tests;

public sealed class CaptureServiceTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    private (CaptureService Service, Core.Storage.ClipStore Store, SettingsStore Settings) Create()
    {
        var store = _space.Store();
        var settings = new SettingsStore(Path.Combine(_space.Directory, "settings.json"));
        return (new CaptureService(store, settings), store, settings);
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
    public void CopyingTheSameContentAgainDoesNotAddAnEntry()
    {
        var (service, store, _) = Create();
        service.Capture(new ClipboardSnapshot { Text = "again" });
        service.Capture(new ClipboardSnapshot { Text = "  again\n" });
        Assert.Single(All(store));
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
