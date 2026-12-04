using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>
/// 面板需要宿主(应用层)完成的动作:粘贴、开窗口等。用委托聚合而不是接口,测试里可以只替换需要的几个。
/// 默认实现都是"什么也不做",只有清空历史例外:没人确认就不清。
/// </summary>
public sealed class PanelActions
{
    /// <summary>条目按粘贴顺序给出:多条时最早复制的在前。</summary>
    public Action<IReadOnlyList<ClipItem>, PasteMode> Paste { get; set; } = static (_, _) => { };

    /// <summary>只放进剪贴板、不发送粘贴;条目顺序与 <see cref="Paste"/> 相同。返回内容是否真的写进了剪贴板。</summary>
    public Func<IReadOnlyList<ClipItem>, PasteMode, bool> Copy { get; set; } = static (_, _) => true;

    /// <summary>按内容类型出现的单条动作:打开链接、在资源管理器中显示、另存为文件。</summary>
    public Action<ClipItemAction, ClipItem> PerformItemAction { get; set; } = static (_, _) => { };

    /// <summary>用户离开面板(Esc):普通面板收起;固定的面板留在屏幕上,只把键盘焦点还给原应用。</summary>
    public Action Dismiss { get; set; } = static () => { };

    public Action OpenSettings { get; set; } = static () => { };

    public Action<ClipItem> EditText { get; set; } = static _ => { };

    public Action<ClipItem> EditTitle { get; set; } = static _ => { };

    public Action NewTextClip { get; set; } = static () => { };

    public Action NewList { get; set; } = static () => { };

    public Action NewSmartList { get; set; } = static () => { };

    public Action<ClipList> EditList { get; set; } = static _ => { };

    public Action TogglePause { get; set; } = static () => { };

    public Action OpenClipboardViewer { get; set; } = static () => { };

    public Action Quit { get; set; } = static () => { };

    /// <summary>清空历史无法撤销,由宿主向用户确认;只有用户确认后才会调用参数里的回调。默认不执行,宁可不清也不误清。</summary>
    public Action<Action> ConfirmClearHistory { get; set; } = static _ => { };

    /// <summary>唤出面板前立即采集一次剪贴板,否则刚复制的内容要等下一次变化通知才入库。</summary>
    public Action CaptureClipboard { get; set; } = static () => { };
}
