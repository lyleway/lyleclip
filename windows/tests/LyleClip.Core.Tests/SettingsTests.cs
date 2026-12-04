using LyleClip.Core.Settings;

namespace LyleClip.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    private string SettingsPath => Path.Combine(_space.Directory, "settings.json");

    public void Dispose() => _space.Dispose();

    [Fact]
    public void MissingFieldsFallBackWithoutResettingOthers()
    {
        var settings = SettingsJson.Read("""{"maxItems": 42, "listStyle": "grid", "exclusion": {"regexPatterns": ["^a$"]}, "unknownFutureKey": 1}""");
        Assert.Equal(42, settings.MaxItems);
        Assert.Equal(ListStyle.Grid, settings.ListStyle);
        Assert.Equal(["^a$"], settings.Exclusion.RegexPatterns);
        Assert.Equal(ExclusionRules.DefaultAppIds, settings.Exclusion.AppIds);
        Assert.Equal(HotKeySpec.DefaultPanel, settings.HotKey);
        Assert.True(settings.AutoPaste);
    }

    [Fact]
    public void InvalidFieldValuesFallBackIndividually()
    {
        var settings = SettingsJson.Read("""{"maxItems": "many", "placement": "left", "listStyle": "hologram", "language": 7}""");
        Assert.Equal(1000, settings.MaxItems);
        Assert.Equal(PanelPlacement.Left, settings.Placement);
        Assert.Equal(ListStyle.Cards, settings.ListStyle);
        Assert.Equal(AppLanguage.System, settings.Language);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json at all")]
    [InlineData("[1, 2, 3]")]
    [InlineData("null")]
    public void AnUnreadableFileGivesTheDefaultSettings(string content) => Assert.Equal(new AppSettings(), SettingsJson.Read(content));

    [Fact]
    public void HistoryLimitGrowsToTheSmallestChoiceThatHoldsEverything()
    {
        var settings = new AppSettings { MaxItems = 1000 };
        Assert.Equal(1000, settings.HistoryLimit(900));
        Assert.Equal(1000, settings.HistoryLimit(1000));
        Assert.Equal(5000, settings.HistoryLimit(1001));
        Assert.Equal(5000, settings.HistoryLimit(4524));
        Assert.Equal(10000, settings.HistoryLimit(5001));
        Assert.Equal(0, settings.HistoryLimit(10001));

        Assert.Equal(0, (settings with { MaxItems = 0 }).HistoryLimit(1_000_000));
    }

    [Fact]
    public void HistoryLimitChoicesAreAscendingSoTheSmallestFittingOneIsFirst() =>
        Assert.Equal(AppSettings.HistoryLimitChoices.Order(), AppSettings.HistoryLimitChoices);

    [Fact]
    public void PersistsAcrossStoreInstances()
    {
        var first = new SettingsStore(SettingsPath);
        first.Update(settings => settings with
        {
            Placement = PanelPlacement.Left,
            HotKey = new HotKeySpec(0x48, HotKeyModifiers.Control | HotKeyModifiers.Alt),
        });

        var second = new SettingsStore(SettingsPath);
        Assert.Equal(first.Current, second.Current);
        Assert.Equal(PanelPlacement.Left, second.Current.Placement);
        Assert.Equal(new HotKeySpec(0x48, HotKeyModifiers.Control | HotKeyModifiers.Alt), second.Current.HotKey);
    }

    [Fact]
    public void ASaveLeavesNoTemporaryFileBehind()
    {
        new SettingsStore(SettingsPath).Update(settings => settings with { MaxItems = 5 });
        Assert.Equal(["settings.json"], Directory.GetFiles(_space.Directory).Select(Path.GetFileName));
    }

    [Fact]
    public void ChangedFiresOnceWithThePreviousSettingsAndNotForAnUnchangedUpdate()
    {
        var store = new SettingsStore(SettingsPath);
        var previous = new List<AppSettings>();
        store.Changed += previous.Add;

        store.Update(settings => settings with { PlainTextByDefault = true });
        store.Update(settings => settings with { PlainTextByDefault = true });

        Assert.Single(previous);
        Assert.False(previous[0].PlainTextByDefault);
        Assert.True(store.Current.PlainTextByDefault);
    }

    [Fact]
    public void AFailedSaveKeepsTheSettingsOfThisRun()
    {
        var blocker = Path.Combine(_space.Directory, "blocker");
        File.WriteAllText(blocker, "a file where a folder is needed");
        var store = new SettingsStore(Path.Combine(blocker, "settings.json"));

        store.Update(settings => settings with { MaxItems = 77 });

        Assert.Equal(77, store.Current.MaxItems);
    }

    [Fact]
    public void SettingsSavedBeforeTheNewOptionsExistedKeepEverythingAndGainDefaults()
    {
        var settings = SettingsJson.Read("""{"maxItems": 7, "autoPaste": false}""");
        Assert.Equal(7, settings.MaxItems);
        Assert.False(settings.AutoPaste);
        Assert.True(settings.MoveToTopAfterPasting);
        Assert.False(settings.PlaysSoundOnCopy);
        Assert.Null(settings.PasteLatestPlainTextHotKey);
        Assert.Null(settings.PauseHotKey);
        Assert.True(settings.ShowsTrayIcon);
    }

    [Fact]
    public void AHiddenTrayIconPersists()
    {
        Assert.True(new AppSettings().ShowsTrayIcon);
        new SettingsStore(SettingsPath).Update(settings => settings with { ShowsTrayIcon = false });
        Assert.False(new SettingsStore(SettingsPath).Current.ShowsTrayIcon);
    }

    [Fact]
    public void TheTrayIconStaysVisibleWhileRecordingIsPausedEvenWhenHidden()
    {
        var settings = new AppSettings();
        Assert.True(settings.IsTrayIconVisible(whileRecordingPaused: false));
        Assert.True(settings.IsTrayIconVisible(whileRecordingPaused: true));

        settings = settings with { ShowsTrayIcon = false };
        Assert.False(settings.IsTrayIconVisible(whileRecordingPaused: false));
        Assert.True(settings.IsTrayIconVisible(whileRecordingPaused: true));
    }

    [Fact]
    public void OptionalHotKeysAndTogglesPersistAndCanBeCleared()
    {
        var cursor = new HotKeySpec(0x43, HotKeyModifiers.Win | HotKeyModifiers.Alt);
        var plainText = new HotKeySpec(0x56, HotKeyModifiers.Control | HotKeyModifiers.Alt);
        var pause = new HotKeySpec(0x50, HotKeyModifiers.Control | HotKeyModifiers.Alt);
        var first = new SettingsStore(SettingsPath);
        first.Update(settings => settings with
        {
            CursorHotKey = cursor,
            PasteLatestPlainTextHotKey = plainText,
            PauseHotKey = pause,
            MoveToTopAfterPasting = false,
            PlaysSoundOnCopy = true,
        });

        var second = new SettingsStore(SettingsPath);
        Assert.Equal(first.Current, second.Current);

        second.Update(settings => settings with { CursorHotKey = null, PauseHotKey = null });
        var third = new SettingsStore(SettingsPath);
        Assert.Null(third.Current.CursorHotKey);
        Assert.Null(third.Current.PauseHotKey);
        Assert.Equal(plainText, third.Current.PasteLatestPlainTextHotKey);
        Assert.False(third.Current.MoveToTopAfterPasting);
    }

    [Fact]
    public void AssignedHotKeysListsOnlyTheShortcutsThatAreSet()
    {
        var settings = new AppSettings();
        Assert.Equal([HotKeySpec.DefaultPanel], settings.AssignedHotKeys);

        var cursor = new HotKeySpec(0x43, HotKeyModifiers.Win | HotKeyModifiers.Alt);
        var pause = new HotKeySpec(0x50, HotKeyModifiers.Control | HotKeyModifiers.Alt);
        settings = settings with { CursorHotKey = cursor, PauseHotKey = pause };
        Assert.Equal([HotKeySpec.DefaultPanel, cursor, pause], settings.AssignedHotKeys);
    }

    [Fact]
    public void DefaultHotKeysMatchDocumentedShortcuts()
    {
        // 0x56 = V;Win32 的修饰键掩码:Alt 1、Ctrl 2、Shift 4、Win 8
        Assert.Equal(new HotKeySpec(0x56, (HotKeyModifiers)(8 | 1)), HotKeySpec.DefaultPanel);

        // 其余快捷键默认不占用系统的任何组合
        var settings = new AppSettings();
        Assert.Equal(HotKeySpec.DefaultPanel, settings.HotKey);
        Assert.All(HotKeySlots.All.Where(slot => !slot.IsRequired()), slot => Assert.Null(settings.Get(slot)));
    }

    [Fact]
    public void SettingsFileUsesStableReadableNames()
    {
        var json = SettingsJson.Write(new AppSettings { Language = AppLanguage.SimplifiedChinese });
        Assert.Contains("\"language\": \"simplifiedChinese\"", json, StringComparison.Ordinal);
        Assert.Contains("\"listStyle\": \"cards\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("assignedHotKeys", json, StringComparison.Ordinal);
    }
}
