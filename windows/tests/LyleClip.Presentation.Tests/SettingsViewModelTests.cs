using LyleClip.Core.Settings;
using LyleClip.Core.Storage;

namespace LyleClip.Presentation.Tests;

public sealed class SettingsViewModelTests : IDisposable
{
    private readonly SettingsHarness _harness = new();

    public void Dispose() => _harness.Dispose();

    private SettingsViewModel Model => _harness.Model;

    private AppSettings Current => _harness.Store.Current;

    [Fact]
    public void EveryPropertyWritesStraightToTheStore()
    {
        Model.ShowsTrayIcon = false;
        Model.Placement = PanelPlacement.Left;
        Model.ListStyle = ListStyle.Grid;
        Model.Language = AppLanguage.SimplifiedChinese;
        Model.AutoPaste = false;
        Model.PlainTextByDefault = true;
        Model.MoveToTopAfterPasting = false;
        Model.PlaysSoundOnCopy = true;
        Model.MaxItems = 500;
        Model.RetentionDays = 30;
        Model.ChecksForUpdates = false;

        Assert.Equal(
            new AppSettings
            {
                ShowsTrayIcon = false,
                Placement = PanelPlacement.Left,
                ListStyle = ListStyle.Grid,
                Language = AppLanguage.SimplifiedChinese,
                AutoPaste = false,
                PlainTextByDefault = true,
                MoveToTopAfterPasting = false,
                PlaysSoundOnCopy = true,
                MaxItems = 500,
                RetentionDays = 30,
                ChecksForUpdates = false,
            },
            Current);
    }

    [Fact]
    public void TheUpdateStateComesFromTheHostAndIsAbsentWithoutOne()
    {
        Assert.Null(Model.Updates);

        using var rig = new UpdateRig();
        var updates = rig.Create();
        _harness.Actions.Updates = updates;

        Assert.Same(updates, Model.Updates);
    }

    [Fact]
    public void PropertiesReadWhatTheStoreHolds()
    {
        _harness.Store.Update(settings => settings with { Placement = PanelPlacement.Left, MaxItems = 100 });

        Assert.Equal(PanelPlacement.Left, Model.Placement);
        Assert.Equal(100, Model.MaxItems);
    }

    [Fact]
    public void AChangeFromAnywhereRefreshesEveryBinding()
    {
        var changed = _harness.ChangedProperties();

        _harness.Store.Update(settings => settings with { AutoPaste = false });

        Assert.Contains(string.Empty, changed);
    }

    [Fact]
    public void DisposedModelsStopListening()
    {
        var changed = _harness.ChangedProperties();
        Model.Dispose();

        _harness.Store.Update(settings => settings with { AutoPaste = false });

        Assert.Empty(changed);
    }

    // MARK: - 登录时启动

    [Fact]
    public void LaunchAtLoginStartsFromTheSystemState()
    {
        _harness.Actions.IsLaunchAtLoginEnabled = () => true;
        Assert.True(Model.LaunchAtLogin);
    }

    [Fact]
    public void LaunchAtLoginIsAppliedWhenTheSystemAccepts()
    {
        var enabled = false;
        _harness.Actions.IsLaunchAtLoginEnabled = () => enabled;
        _harness.Actions.TrySetLaunchAtLogin = value =>
        {
            enabled = value;
            return true;
        };

        Model.LaunchAtLogin = true;

        Assert.True(Model.LaunchAtLogin);
        Assert.False(Model.LaunchAtLoginFailed);
        Assert.True(enabled);
    }

    [Fact]
    public void LaunchAtLoginSnapsBackAndExplainsWhenTheSystemRefuses()
    {
        _harness.Actions.IsLaunchAtLoginEnabled = () => false;
        _harness.Actions.TrySetLaunchAtLogin = _ => false;
        var changed = _harness.ChangedProperties();

        Model.LaunchAtLogin = true;

        Assert.False(Model.LaunchAtLogin);
        Assert.True(Model.LaunchAtLoginFailed);
        // 开关已经被用户拨过去了:界面必须被通知去读回真实状态,值本身并没有变
        Assert.Contains(nameof(SettingsViewModel.LaunchAtLogin), changed);
    }

    [Fact]
    public void ASuccessfulChangeClearsTheEarlierFailure()
    {
        var accept = false;
        var enabled = false;
        _harness.Actions.IsLaunchAtLoginEnabled = () => enabled;
        _harness.Actions.TrySetLaunchAtLogin = value =>
        {
            if (accept) enabled = value;
            return accept;
        };

        Model.LaunchAtLogin = true;
        Assert.True(Model.LaunchAtLoginFailed);

        accept = true;
        Model.LaunchAtLogin = true;
        Assert.False(Model.LaunchAtLoginFailed);
        Assert.True(Model.LaunchAtLogin);
    }

    // MARK: - 选项

    [Fact]
    public void HistoryLimitsOfferTheStandardStepsAndUnlimited()
    {
        Assert.Equal(
            ["100 items", "500 items", "1,000 items", "5,000 items", "10,000 items", "Unlimited"],
            Model.HistoryLimitChoices.Select(choice => choice.Label));
        Assert.Equal([100, 500, 1000, 5000, 10000, 0], Model.HistoryLimitChoices.Select(choice => choice.Value));
    }

    [Fact]
    public void ACustomHistoryLimitStaysSelectableInOrder()
    {
        // 导入历史时 "最多保留" 会被调到不在档位里的值,下拉框里没有它就会显示空白
        _harness.Store.Update(settings => settings with { MaxItems = 2500 });

        Assert.Equal([100, 500, 1000, 2500, 5000, 10000, 0], Model.HistoryLimitChoices.Select(choice => choice.Value));
        Assert.Equal("2,500 items", Model.HistoryLimitChoices.Single(choice => choice.Value == 2500).Label);
    }

    [Fact]
    public void RetentionOffersNeverAndTheStandardPeriods()
    {
        Assert.Equal(
            ["Never", "1 day", "7 days", "30 days", "90 days", "1 year"],
            Model.RetentionChoices.Select(choice => choice.Label));
        Assert.Equal([0, 1, 7, 30, 90, 365], Model.RetentionChoices.Select(choice => choice.Value));
    }

    [Fact]
    public void ACustomRetentionStaysSelectableInOrder()
    {
        _harness.Store.Update(settings => settings with { RetentionDays = 45 });
        Assert.Equal([0, 1, 7, 30, 45, 90, 365], Model.RetentionChoices.Select(choice => choice.Value));
    }

    [Fact]
    public void ChoiceLabelsFollowTheUiLanguage()
    {
        using var _ = UiCulture.Use("zh-Hans");
        var model = new SettingsViewModel(_harness.Store, new SettingsActions());
        Assert.Equal("不限", model.HistoryLimitChoices[^1].Label);
        Assert.Equal("从不", model.RetentionChoices[0].Label);
        Assert.Equal("屏幕右侧", model.PlacementChoices[0].Label);
        model.Dispose();
    }

    [Fact]
    public void ListStyleAndLanguageChoicesCoverEveryValue()
    {
        Assert.Equal(Enum.GetValues<ListStyle>(), Model.ListStyleChoices.Select(choice => choice.Value));
        Assert.Equal(Enum.GetValues<AppLanguage>(), Model.LanguageChoices.Select(choice => choice.Value));
        Assert.Equal(Enum.GetValues<PanelPlacement>(), Model.PlacementChoices.Select(choice => choice.Value));
    }

    // MARK: - 宿主动作

    [Fact]
    public void ClearHistoryAndRevealGoToTheHost()
    {
        var calls = new List<string>();
        _harness.Actions.ClearHistory = () => calls.Add("clear");
        _harness.Actions.RevealDataFolder = () => calls.Add("reveal");

        Model.ClearHistory();
        Model.RevealDataFolder();

        Assert.Equal(["clear", "reveal"], calls);
    }

    [Fact]
    public async Task BackupRunnersComeFromTheHost()
    {
        _harness.Actions.ExportBackup = _ => Task.FromResult<TransferOutcome?>(new TransferOutcome.Exported(7));
        _harness.Actions.ImportBackup = _ => Task.FromResult<TransferOutcome?>(new TransferOutcome.Imported(new ImportSummary(3)));

        await Model.BackupExport.StartAsync();
        await Model.BackupImport.StartAsync();

        Assert.Equal("Exported 7 items", Model.BackupExport.Status.Headline);
        Assert.Equal("Imported 3 items", Model.BackupImport.Status.Headline);
    }

    [Fact]
    public void PanelKeyTableFlipsShiftEnterWithThePlainTextSetting()
    {
        Assert.Equal("Paste as Plain Text", ShiftEnterHelp());

        Model.PlainTextByDefault = true;

        Assert.Equal("Paste with Original Formatting", ShiftEnterHelp());
    }

    [Fact]
    public void PanelKeyTableDescribesEveryRowInBothColumns()
    {
        Assert.Equal(20, Model.PanelKeys.Count);
        Assert.All(Model.PanelKeys, row => Assert.False(string.IsNullOrWhiteSpace(row.Keys) || string.IsNullOrWhiteSpace(row.Help)));
    }

    [Fact]
    public void AutomationCommandsAreRunnableCommandLines() =>
        Assert.Equal(
            ["LyleClip.exe --pause", "LyleClip.exe --resume", "LyleClip.exe --show", "LyleClip.exe --settings"],
            Model.AutomationCommands);

    private string ShiftEnterHelp() => Model.PanelKeys.Single(row => row.Keys == "Shift+Enter").Help;
}
