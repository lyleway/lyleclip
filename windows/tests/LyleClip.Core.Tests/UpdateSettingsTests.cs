using LyleClip.Core.Settings;

namespace LyleClip.Core.Tests;

public sealed class UpdateSettingsTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    private string SettingsPath => Path.Combine(_space.Directory, "settings.json");

    public void Dispose() => _space.Dispose();

    [Fact]
    public void AutomaticChecksAreOnByDefault() => Assert.True(new AppSettings().ChecksForUpdates);

    [Fact]
    public void SettingsSavedBeforeTheOptionExistedGainTheDefaultAndKeepEverythingElse()
    {
        var settings = SettingsJson.Read("""{"maxItems": 7, "autoPaste": false}""");

        Assert.True(settings.ChecksForUpdates);
        Assert.Equal(7, settings.MaxItems);
        Assert.False(settings.AutoPaste);
    }

    [Fact]
    public void TurningThemOffPersistsAcrossStoreInstances()
    {
        new SettingsStore(SettingsPath).Update(settings => settings with { ChecksForUpdates = false });

        Assert.False(new SettingsStore(SettingsPath).Current.ChecksForUpdates);
    }

    [Fact]
    public void AnInvalidValueFallsBackToOnWithoutResettingOtherFields()
    {
        var settings = SettingsJson.Read("""{"checksForUpdates": "maybe", "maxItems": 42}""");

        Assert.True(settings.ChecksForUpdates);
        Assert.Equal(42, settings.MaxItems);
    }

    [Fact]
    public void TheFileUsesAStableReadableName() =>
        Assert.Contains("\"checksForUpdates\": false", SettingsJson.Write(new AppSettings { ChecksForUpdates = false }), StringComparison.Ordinal);
}
