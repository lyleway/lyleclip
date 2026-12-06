using System.Windows.Threading;
using LyleClip.App.Dialogs;
using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Hosting;

/// <summary>设置窗口需要宿主完成的动作:开机启动、备份导入导出、应用选择、快捷键录制期间的暂停。</summary>
internal sealed partial class AppHost
{
    private SettingsActions BuildSettingsActions()
    {
        var login = LoginItem.ForThisApp();
        return new SettingsActions
        {
            IsLaunchAtLoginEnabled = () => login.IsEnabled,
            TrySetLaunchAtLogin = login.TrySetEnabled,
            ClearHistory = _model.ClearHistory,
            RevealDataFolder = () => ShellActions.OpenFolder(_launch.Paths.Directory),
            ExportBackup = ExportBackupAsync,
            ImportBackup = ImportBackupAsync,
            RunningApps = ListRunningApps,
            ChooseApplication = ChooseApplication,
            KnownApps = KnownApps,
            SuspendHotKeys = SuspendHotKeys,
            UnavailableHotKeys = () => _unavailableHotKeys,
            Updates = _updates,
        };
    }

    private ClipArchive Archive => new(_store, YieldToUi);

    /// <summary>每处理一批图片就让界面线程喘口气,备份进行时设置窗口不会卡住。</summary>
    private static async Task YieldToUi() => await Dispatcher.Yield(DispatcherPriority.Background);

    private async Task<TransferOutcome?> ExportBackupAsync(IProgress<ArchiveProgress> progress)
    {
        var fileName = UiText.Format(Strings.BackupFileName, DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        if (FileDialogs.PickSavePath(_windows.Find(SettingsWindowId), fileName, Strings.BackupFileFilter, ClipArchive.FileExtension) is not { } path) return null;
        return new TransferOutcome.Exported(await Archive.ExportAsync(path, progress));
    }

    private async Task<TransferOutcome?> ImportBackupAsync(IProgress<ArchiveProgress> progress)
    {
        if (FileDialogs.PickOpenPath(_windows.Find(SettingsWindowId), Strings.ImportBackupPrompt, Strings.BackupFileFilter, ClipArchive.FileExtension) is not { } path) return null;
        var settings = _launch.Settings.Current;
        var summary = await Archive.ImportBackupAsync(path, settings.MaxItems, settings.RetentionDays, progress);
        StartIndexing();
        return new TransferOutcome.Imported(summary);
    }

    /// <summary>列出正在运行的应用,顺便把它们的图标存下来:用户选中之后,忽略列表里才有图标可显示。</summary>
    private IReadOnlyList<AppIdentity> ListRunningApps()
    {
        var apps = RunningApps.List();
        foreach (var app in apps) _appIcons.Remember(app.Id);
        return apps;
    }

    private AppIdentity? ChooseApplication()
    {
        if (FileDialogs.PickApplication(_windows.Find(SettingsWindowId)) is not { } path) return null;
        var app = RunningApps.Describe(path);
        _appIcons.Remember(app.Id);
        return app;
    }

    /// <summary>录制快捷键期间注销全部全局快捷键,返回的对象释放时按当前设置重新注册。</summary>
    private Scope SuspendHotKeys()
    {
        foreach (var slot in HotKeySlots.All) _hotKeys.Unregister((int)slot);
        return new Scope(RegisterHotKeys);
    }
}
