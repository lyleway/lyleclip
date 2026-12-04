using LyleClip.Core.Settings;

namespace LyleClip.Core.Tests;

/// <summary>
/// 内置的忽略规则随版本增长。设置里存的是用户自己的完整列表,新增的默认项必须靠修订号补进老用户的列表,
/// 而且只补一次:用户删掉的项,下次启动不能再回来。
/// </summary>
public sealed class ExclusionDefaultsTests : IDisposable
{
    private readonly TestWorkspace _space = new();

    private string SettingsPath => Path.Combine(_space.Directory, "settings.json");

    public void Dispose() => _space.Dispose();

    private static ExclusionRules Read(string exclusionJson) => SettingsJson.Read($$"""{"exclusion": {{exclusionJson}}}""").Exclusion;

    [Fact]
    public void EveryDefaultAppHasANameForTheSettingsList() =>
        Assert.Equal(ExclusionRules.DefaultAppIds.Order(), ExclusionRules.DefaultAppNames.Keys.Order());

    [Fact]
    public void NewRulesStartAtTheLatestRevision() =>
        Assert.Equal(ExclusionRules.CurrentDefaultsRevision, new ExclusionRules().DefaultsRevision);

    [Fact]
    public void SettingsSavedBeforeARevisionGainItsDefaultsAndKeepEverythingElse()
    {
        // 修订号 0 早于所有内置默认项:只留了一个默认应用,另加了一个自己的应用
        var rules = Read("""{"appIds": ["1password.exe", "mine.exe"], "regexPatterns": ["^a$"], "defaultsRevision": 0}""");
        Assert.Equal(["1password.exe", "mine.exe"], rules.AppIds.Take(2));
        Assert.Equal(ExclusionRules.DefaultAppIds.Order(), rules.AppIds.Where(id => id != "mine.exe").Order());
        Assert.Equal(["^a$"], rules.RegexPatterns);
        Assert.Equal(ExclusionRules.CurrentDefaultsRevision, rules.DefaultsRevision);
    }

    [Fact]
    public void ADefaultTheUserRemovedDoesNotComeBack()
    {
        var rules = new ExclusionRules { AppIds = [.. ExclusionRules.DefaultAppIds.Where(id => id != "bitwarden.exe")] };
        var reloaded = SettingsJson.Read(SettingsJson.Write(new AppSettings { Exclusion = rules })).Exclusion;
        Assert.DoesNotContain("bitwarden.exe", reloaded.AppIds);
        Assert.Equal(rules, reloaded);
    }

    [Fact]
    public void ADefaultAlreadyInTheListIsNotAddedTwice() =>
        Assert.Single(Read("""{"appIds": ["1password.exe"], "defaultsRevision": 0}""").AppIds, "1password.exe");

    [Fact]
    public void ANewerRevisionIsNeverLowered()
    {
        var rules = Read("""{"defaultsRevision": 99, "appIds": []}""");
        Assert.Empty(rules.AppIds);
        Assert.Equal(99, rules.DefaultsRevision);
    }

    [Fact]
    public void OnlyEntriesNewerThanTheStoredRevisionAreAdded()
    {
        (string Value, int Since)[] defaults = [("a", 1), ("b", 2), ("c", 3)];
        Assert.Equal(["x", "b", "c"], ExclusionRules.AddingDefaults(defaults, ["x"], revision: 1));
        Assert.Equal(["x", "c", "b"], ExclusionRules.AddingDefaults(defaults, ["x", "c"], revision: 1));
        Assert.Empty(ExclusionRules.AddingDefaults(defaults, [], revision: 3));
    }

    /// <summary>真实路径:磁盘上躺着旧版本存下的设置文件。</summary>
    [Fact]
    public void TheUpgradeReachesStoredSettingsAndARemovalAfterwardsSticks()
    {
        File.WriteAllText(SettingsPath, """{"maxItems": 42, "exclusion": {"appIds": ["1password.exe"], "defaultsRevision": 0}}""");

        var upgraded = new SettingsStore(SettingsPath);
        Assert.Equal(ExclusionRules.DefaultAppIds.Count, upgraded.Current.Exclusion.AppIds.Count);
        Assert.Equal(42, upgraded.Current.MaxItems);

        upgraded.Update(settings => settings with { Exclusion = settings.Exclusion with { AppIds = ["1password.exe"] } });
        Assert.Equal(["1password.exe"], new SettingsStore(SettingsPath).Current.Exclusion.AppIds);
    }

    [Fact]
    public void RestoringTheDefaultRulesBringsBackEveryDefault()
    {
        var store = new SettingsStore(SettingsPath);
        store.Update(settings => settings with { Exclusion = settings.Exclusion with { AppIds = [] } });
        store.Update(settings => settings with { Exclusion = new ExclusionRules() });
        Assert.Equal(ExclusionRules.DefaultAppIds, store.Current.Exclusion.AppIds);
        Assert.Equal(ExclusionRules.DefaultClipboardFormats, store.Current.Exclusion.ClipboardFormats);
    }

    [Fact]
    public void RulesWithTheSameContentAreEqual()
    {
        Assert.Equal(new ExclusionRules(), new ExclusionRules());
        Assert.Equal(new ExclusionRules().GetHashCode(), new ExclusionRules().GetHashCode());
        Assert.NotEqual(new ExclusionRules(), new ExclusionRules { RegexPatterns = ["x"] });
    }
}
