using LyleClip.Core;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation.Tests;

public sealed class SettingsExclusionTests : IDisposable
{
    private readonly SettingsHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    private SettingsViewModel Model => _harness.Model;

    private ExclusionRules Rules => _harness.Store.Current.Exclusion;

    [Fact]
    public void DefaultAppsShowTheirBuiltInNames()
    {
        Assert.Equal(ExclusionRules.DefaultAppIds, Model.ExcludedApps.Select(app => app.Id));
        Assert.Equal("1Password", Model.ExcludedApps.Single(app => app.Id == "1password.exe").Name);
        Assert.Equal("KeePassXC", Model.ExcludedApps.Single(app => app.Id == "keepassxc.exe").Name);
    }

    [Fact]
    public void AppsFromTheHistoryShowTheNameTheyWereCopiedUnder()
    {
        _harness.Actions.KnownApps = () => [SettingsHarness.App("slack.exe", "Slack")];
        _harness.Store.Update(settings => settings with { Exclusion = settings.Exclusion with { AppIds = [.. settings.Exclusion.AppIds, "slack.exe", "mystery.exe"] } });

        Assert.Equal("Slack", Model.ExcludedApps.Single(app => app.Id == "slack.exe").Name);
        // 哪里都查不到名字时,显示可执行文件名比空白有用
        Assert.Equal("mystery.exe", Model.ExcludedApps.Single(app => app.Id == "mystery.exe").Name);
    }

    [Fact]
    public void BuiltInNamesWinOverHistoryNames()
    {
        _harness.Actions.KnownApps = () => [SettingsHarness.App("1password.exe", "1password (helper)")];
        Assert.Equal("1Password", Model.ExcludedApps.Single(app => app.Id == "1password.exe").Name);
    }

    [Fact]
    public void AddingAnAppRemembersItsName()
    {
        Model.AddApp(SettingsHarness.App("code.exe", "Visual Studio Code"));

        Assert.Contains("code.exe", Rules.AppIds);
        Assert.Equal("Visual Studio Code", Model.ExcludedApps.Single(app => app.Id == "code.exe").Name);
    }

    [Fact]
    public void AnAppIsNeverListedTwiceWhateverTheCase()
    {
        Model.AddApp(SettingsHarness.App("code.exe", "Code"));
        Model.AddApp(SettingsHarness.App("CODE.EXE", "Code"));

        Assert.Single(Rules.AppIds, id => string.Equals(id, "code.exe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RemovingAnAppIgnoresCase()
    {
        Model.RemoveApp("1PASSWORD.EXE");
        Assert.DoesNotContain("1password.exe", Rules.AppIds);
        Assert.Equal(ExclusionRules.DefaultAppIds.Count - 1, Rules.AppIds.Count);
    }

    [Fact]
    public void OnlyRunningAppsNotYetIgnoredCanBeAdded()
    {
        _harness.Actions.RunningApps = () =>
        [
            SettingsHarness.App("1password.exe", "1Password"),
            SettingsHarness.App("Code.exe", "Code"),
            SettingsHarness.App("notepad.exe", "Notepad"),
        ];
        Model.AddApp(SettingsHarness.App("code.exe", "Code"));

        Assert.Equal(["notepad.exe"], Model.AddableApps().Select(app => app.Id));
    }

    [Fact]
    public void ChoosingAProgramAddsItAndCancellingDoesNothing()
    {
        var chosen = SettingsHarness.App("tool.exe", "Tool");
        _harness.Actions.ChooseApplication = () => chosen;
        Model.ChooseAndAddApp();
        Assert.Contains("tool.exe", Rules.AppIds);

        var before = Rules;
        _harness.Actions.ChooseApplication = () => null;
        Model.ChooseAndAddApp();
        Assert.Equal(before, Rules);
    }

    // MARK: - 格式

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("MyCustomFormat", true)]
    [InlineData("  MyCustomFormat  ", true)]
    [InlineData("Clipboard Viewer Ignore", false)]
    public void OnlyNewNonBlankFormatsCanBeAdded(string draft, bool expected) => Assert.Equal(expected, Model.CanAddFormat(draft));

    [Fact]
    public void AddedFormatsAreTrimmedAndRemovable()
    {
        Model.AddFormat("  MyCustomFormat ");
        Assert.Contains("MyCustomFormat", Rules.ClipboardFormats);
        Assert.Equal(ExclusionRules.DefaultClipboardFormats.Count + 1, Model.IgnoredFormats.Count);

        Model.RemoveFormat("MyCustomFormat");
        Assert.DoesNotContain("MyCustomFormat", Rules.ClipboardFormats);
    }

    [Fact]
    public void AddingABlankOrDuplicateFormatChangesNothing()
    {
        var before = Rules;
        Model.AddFormat("  ");
        Model.AddFormat(ExclusionRules.DefaultClipboardFormats[0]);
        Assert.Equal(before, Rules);
    }

    // MARK: - 正则

    [Theory]
    [InlineData("^sk-[A-Za-z0-9]{20,}$", true)]
    [InlineData("  \\d{16}  ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("(unclosed", false)]
    [InlineData("[", false)]
    public void OnlyValidNonBlankPatternsCanBeAdded(string draft, bool expected) => Assert.Equal(expected, Model.CanAddPattern(draft));

    [Theory]
    [InlineData("(unclosed", true)]
    [InlineData("  [  ", true)]
    [InlineData("^ok$", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void OnlyANonBlankInvalidDraftIsFlagged(string draft, bool expected) => Assert.Equal(expected, SettingsViewModel.IsInvalidPattern(draft));

    [Fact]
    public void PatternsAreTrimmedDeduplicatedAndRemovable()
    {
        Model.AddPattern("  ^secret$ ");
        Model.AddPattern("^secret$");
        Assert.Equal(["^secret$"], Model.IgnoredPatterns);

        Model.RemovePattern("^secret$");
        Assert.Empty(Model.IgnoredPatterns);
    }

    [Fact]
    public void AnInvalidPatternIsNeverStored()
    {
        Model.AddPattern("(unclosed");
        Assert.Empty(Rules.RegexPatterns);
    }

    // MARK: - 恢复默认

    [Fact]
    public void RestoringDefaultsBringsBackTheBuiltInRulesAndDropsCustomOnes()
    {
        Model.AddApp(SettingsHarness.App("code.exe", "Code"));
        Model.RemoveApp("1password.exe");
        Model.AddFormat("MyCustomFormat");
        Model.AddPattern("^secret$");

        Model.RestoreDefaultExclusionRules();

        Assert.Equal(new ExclusionRules(), Rules);
        Assert.Equal(ExclusionRules.DefaultAppIds, Model.ExcludedApps.Select(app => app.Id));
    }

    [Fact]
    public void TheListsThatTheViewBindsToFollowEveryChange()
    {
        var changed = _harness.ChangedProperties();
        Model.AddPattern("^secret$");
        Assert.Contains(string.Empty, changed);
        Assert.Equal(["^secret$"], Model.IgnoredPatterns);
    }
}
