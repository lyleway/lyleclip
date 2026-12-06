using LyleClip.Core;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;

namespace LyleClip.Presentation;

/// <summary>
/// 设置窗口需要宿主(应用层)完成的动作:涉及注册表、资源管理器、文件对话框与全局快捷键。
/// 用委托聚合,测试里只替换需要的几个;默认实现都不做任何事。
/// </summary>
public sealed class SettingsActions
{
    public Func<bool> IsLaunchAtLoginEnabled { get; set; } = static () => false;

    /// <summary>返回是否成功。失败(注册表被策略锁定等)时界面把开关还原。</summary>
    public Func<bool, bool> TrySetLaunchAtLogin { get; set; } = static _ => false;

    /// <summary>清空历史无法撤销,确认由界面完成;调用这里就是已经确认。</summary>
    public Action ClearHistory { get; set; } = static () => { };

    public Action RevealDataFolder { get; set; } = static () => { };

    /// <summary>宿主返回 null 表示用户在文件对话框里取消了。</summary>
    public Func<IProgress<ArchiveProgress>, Task<TransferOutcome?>> ExportBackup { get; set; } = static _ => Task.FromResult<TransferOutcome?>(null);

    public Func<IProgress<ArchiveProgress>, Task<TransferOutcome?>> ImportBackup { get; set; } = static _ => Task.FromResult<TransferOutcome?>(null);

    /// <summary>当前开着窗口的应用,供"添加应用"快速选择。</summary>
    public Func<IReadOnlyList<AppIdentity>> RunningApps { get; set; } = static () => [];

    /// <summary>弹出文件对话框选一个程序;用户取消时返回 null。</summary>
    public Func<AppIdentity?> ChooseApplication { get; set; } = static () => null;

    /// <summary>历史里出现过的来源应用,给忽略列表里没在运行的应用显示名称。</summary>
    public Func<IReadOnlyList<AppIdentity>> KnownApps { get; set; } = static () => [];

    /// <summary>
    /// 录制快捷键期间暂停全部全局快捷键,直到释放返回的对象。否则按下已注册的组合键时,系统把按键当作快捷键交给应用本身,
    /// 录制框根本收不到它:既录不进去,"与别的快捷键重复"的提示也永远出不来。
    /// </summary>
    public Func<IDisposable> SuspendHotKeys { get; set; } = static () => NoSuspension.Instance;

    /// <summary>向系统注册没有成功的快捷键:被 Windows 或别的程序占用了。</summary>
    public Func<IReadOnlySet<HotKeySlot>> UnavailableHotKeys { get; set; } = static () => new HashSet<HotKeySlot>();

    /// <summary>新版本的检查与提示,与托盘共用一个;宿主不提供时"关于"页不出现这一块。</summary>
    public UpdateViewModel? Updates { get; set; }

    private sealed class NoSuspension : IDisposable
    {
        public static NoSuspension Instance { get; } = new();

        public void Dispose()
        {
        }
    }
}
