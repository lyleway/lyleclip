using System.ComponentModel;
using LyleClip.Core;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

public sealed record LimitChoice(int Value, string Label);

public sealed record LanguageChoice(AppLanguage Value, string Label);

public sealed record PlacementChoice(PanelPlacement Value, string Label);

public sealed record ListStyleChoice(ListStyle Value, string Label);

/// <summary>
/// 设置窗口的状态与操作,与窗口技术无关。每个属性直接读写 <see cref="SettingsStore"/>:
/// 设置一改就生效、就保存,不存在"应用"按钮与未保存的中间状态。
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject, IDisposable
{
    private const string Executable = "LyleClip.exe";

    private static readonly int[] RetentionDayChoices = [0, 1, 7, 30, 90, 365];

    private readonly SettingsStore _store;
    private readonly SettingsActions _actions;
    private bool _launchAtLogin;
    private bool _launchAtLoginFailed;
    private IReadOnlyList<LimitChoice> _historyLimits = [];
    private IReadOnlyList<LimitChoice> _retentionChoices = [];
    private IDisposable? _hotKeySuspension;

    public SettingsViewModel(SettingsStore store, SettingsActions actions)
    {
        _store = store;
        _actions = actions;
        _launchAtLogin = actions.IsLaunchAtLoginEnabled();
        Shortcuts = [.. HotKeySlots.All.Select(slot => new ShortcutField(slot, store))];
        foreach (var field in Shortcuts) field.PropertyChanged += OnShortcutChanged;
        BackupExport = new DataTransferModel(TransferKind.Export, actions.ExportBackup);
        BackupImport = new DataTransferModel(TransferKind.Import, actions.ImportBackup);
        _historyLimits = HistoryLimitsFor(store.Current.MaxItems);
        _retentionChoices = RetentionChoicesFor(store.Current.RetentionDays);
        LearnKnownApps();
        RefreshExclusions();
        RefreshShortcuts();
        store.Changed += OnSettingsChanged;
    }

    public IReadOnlyList<ShortcutField> Shortcuts { get; }

    /// <summary>"面板中的快捷键"说明表;Shift+Enter 一行随"默认纯文本粘贴"变化。</summary>
    public IReadOnlyList<KeyHelp> PanelKeys => PanelKeyGuide.Rows(PlainTextByDefault);

    /// <summary>自动化工具能向运行中的程序下发的命令,每项是一整条命令行。</summary>
    public IReadOnlyList<string> AutomationCommands { get; } =
        [.. new[] { AppCommand.Pause, AppCommand.Resume, AppCommand.Show, AppCommand.Settings }.Select(command => $"{Executable} --{command.Name()}")];

    public DataTransferModel BackupExport { get; }

    public DataTransferModel BackupImport { get; }

    // MARK: - 通用

    public IReadOnlyList<PlacementChoice> PlacementChoices { get; } =
    [
        new(PanelPlacement.Right, Strings.GeneralRightEdge),
        new(PanelPlacement.Left, Strings.GeneralLeftEdge),
    ];

    public IReadOnlyList<ListStyleChoice> ListStyleChoices { get; } =
        [.. Enum.GetValues<ListStyle>().Select(style => new ListStyleChoice(style, UiText.ListStyleName(style)))];

    public IReadOnlyList<LanguageChoice> LanguageChoices { get; } =
    [
        new(AppLanguage.System, Strings.GeneralSystemDefault),
        new(AppLanguage.English, Strings.GeneralLanguageEnglish),
        new(AppLanguage.SimplifiedChinese, Strings.GeneralLanguageChinese),
    ];

    /// <summary>登录时启动。写入失败(组策略禁用启动项等)时开关还原,并给出说明。</summary>
    public bool LaunchAtLogin
    {
        get => _launchAtLogin;
        set
        {
            var accepted = _actions.TrySetLaunchAtLogin(value);
            LaunchAtLoginFailed = !accepted;
            _launchAtLogin = accepted ? value : _actions.IsLaunchAtLoginEnabled();
            // 失败时值没变,界面上的开关已经拨过去了,必须通知它读回真实状态
            Raise();
        }
    }

    public bool LaunchAtLoginFailed
    {
        get => _launchAtLoginFailed;
        private set => Set(ref _launchAtLoginFailed, value);
    }

    public bool ShowsTrayIcon
    {
        get => _store.Current.ShowsTrayIcon;
        set => Change(settings => settings with { ShowsTrayIcon = value });
    }

    public PanelPlacement Placement
    {
        get => _store.Current.Placement;
        set => Change(settings => settings with { Placement = value });
    }

    public ListStyle ListStyle
    {
        get => _store.Current.ListStyle;
        set => Change(settings => settings with { ListStyle = value });
    }

    public AppLanguage Language
    {
        get => _store.Current.Language;
        set => Change(settings => settings with { Language = value });
    }

    public bool AutoPaste
    {
        get => _store.Current.AutoPaste;
        set => Change(settings => settings with { AutoPaste = value });
    }

    public bool PlainTextByDefault
    {
        get => _store.Current.PlainTextByDefault;
        set => Change(settings => settings with { PlainTextByDefault = value });
    }

    public bool MoveToTopAfterPasting
    {
        get => _store.Current.MoveToTopAfterPasting;
        set => Change(settings => settings with { MoveToTopAfterPasting = value });
    }

    public bool PlaysSoundOnCopy
    {
        get => _store.Current.PlaysSoundOnCopy;
        set => Change(settings => settings with { PlaysSoundOnCopy = value });
    }

    // MARK: - 关于

    public UpdateViewModel? Updates => _actions.Updates;

    public bool ChecksForUpdates
    {
        get => _store.Current.ChecksForUpdates;
        set => Change(settings => settings with { ChecksForUpdates = value });
    }

    // MARK: - 快捷键

    public void RestoreDefaultShortcuts() => Change(settings => settings.WithDefaultHotKeys());

    // MARK: - 存储

    public IReadOnlyList<LimitChoice> HistoryLimitChoices => _historyLimits;

    public IReadOnlyList<LimitChoice> RetentionChoices => _retentionChoices;

    public int MaxItems
    {
        get => _store.Current.MaxItems;
        set => Change(settings => settings with { MaxItems = value });
    }

    public int RetentionDays
    {
        get => _store.Current.RetentionDays;
        set => Change(settings => settings with { RetentionDays = value });
    }

    public void ClearHistory() => _actions.ClearHistory();

    public void RevealDataFolder() => _actions.RevealDataFolder();

    public void Dispose()
    {
        _store.Changed -= OnSettingsChanged;
        _hotKeySuspension?.Dispose();
        _hotKeySuspension = null;
    }

    // MARK: - Private

    private void Change(Func<AppSettings, AppSettings> change) => _store.Update(change);

    /// <summary>只要有一个输入框在录制就暂停全局快捷键,全部录制结束后恢复。</summary>
    private void OnShortcutChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ShortcutField.IsRecording)) return;
        if (Shortcuts.Any(field => field.IsRecording))
        {
            _hotKeySuspension ??= _actions.SuspendHotKeys();
            return;
        }
        _hotKeySuspension?.Dispose();
        _hotKeySuspension = null;
    }

    private void OnSettingsChanged(AppSettings previous)
    {
        RefreshChoices();
        RefreshExclusions();
        RefreshShortcuts();
        // 空名字表示"所有属性都可能变了":设置可以从快捷键恢复、规则恢复等多处改动
        Raise(string.Empty);
    }

    /// <summary>当前值不在固定档位里(例如导入历史时调高了上限)也要出现在选项里,否则下拉框显示空白。</summary>
    private void RefreshChoices()
    {
        var limits = HistoryLimitsFor(MaxItems);
        if (!limits.SequenceEqual(_historyLimits)) _historyLimits = limits;
        var retention = RetentionChoicesFor(RetentionDays);
        if (!retention.SequenceEqual(_retentionChoices)) _retentionChoices = retention;
    }

    private void RefreshShortcuts()
    {
        var unavailable = _actions.UnavailableHotKeys();
        foreach (var field in Shortcuts)
        {
            field.IsUnavailable = unavailable.Contains(field.Slot);
            field.Refresh();
        }
    }

    private static IReadOnlyList<LimitChoice> HistoryLimitsFor(int current)
    {
        var values = AppSettings.HistoryLimitChoices.Append(current).Where(value => value > 0).Distinct().Order();
        return
        [
            .. values.Select(value => new LimitChoice(value, UiText.Format(Strings.StorageItemsLimit, value))),
            new LimitChoice(0, Strings.StorageUnlimited),
        ];
    }

    private static IReadOnlyList<LimitChoice> RetentionChoicesFor(int current)
    {
        var values = RetentionDayChoices.Append(current).Where(value => value > 0).Distinct().Order();
        return
        [
            new LimitChoice(0, Strings.StorageNever),
            .. values.Select(value => new LimitChoice(value, RetentionLabel(value))),
        ];
    }

    private static string RetentionLabel(int days) => days == 365 ? Strings.StorageOneYear : UiText.Days(days);
}
