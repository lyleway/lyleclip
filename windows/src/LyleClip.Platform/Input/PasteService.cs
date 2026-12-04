using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Platform.Clipboard;

namespace LyleClip.Platform.Input;

/// <summary>
/// 选中条目后的完整粘贴流程:写剪贴板 → 把前台交还原应用 → 面板让出键盘焦点 → 发送 Ctrl+V。
/// 只拷贝时写完剪贴板就让出焦点。只在界面线程使用。
/// </summary>
/// <param name="dismissPanel">让面板离开键盘焦点(普通面板收起,固定的面板留在屏幕上)。</param>
public sealed class PasteService(ClipStore store, SettingsStore settings, MessageWindow window, ForegroundTracker foreground, Action dismissPanel)
{
    /// <summary>用户仍按着热键里的修饰键时,等多久再发送粘贴。</summary>
    private static readonly TimeSpan ModifierReleaseTimeout = TimeSpan.FromSeconds(1);

    private readonly ClipboardWriter _writer = new(window);

    /// <summary>
    /// 目标窗口权限更高,本程序无法替用户按下粘贴键:内容已经在剪贴板里,界面据此提示用户自己按 Ctrl+V。
    /// </summary>
    public event Action? ManualPasteNeeded;

    /// <summary>
    /// 原应用还在,但系统没有让它回到前台,粘贴键没有发出:内容仍在剪贴板里,界面据此提示用户自己按 Ctrl+V。
    /// 原应用已经关闭时不触发:无处可贴,不是出了故障。
    /// </summary>
    public event Action? PasteFailed;

    /// <summary>条目按粘贴顺序给出(多条时最早复制的在前)。</summary>
    public void Paste(IReadOnlyList<ClipItem> items, PasteMode mode)
    {
        if (PutOnClipboard(items, mode)) _ = DeliverAsync();
    }

    /// <summary>只放进剪贴板,不向原应用发送粘贴。返回内容是否真的写进了剪贴板。</summary>
    public bool Copy(IReadOnlyList<ClipItem> items, PasteMode mode)
    {
        if (!PutOnClipboard(items, mode)) return false;
        dismissPanel();
        return true;
    }

    /// <summary>写入失败时什么都不改变,返回 false。</summary>
    private bool PutOnClipboard(IReadOnlyList<ClipItem> items, PasteMode mode)
    {
        try
        {
            if (!_writer.Write(ClipboardPayloads.Build(store, items, mode))) return false;
        }
        catch (Exception error) when (error is ContentUnavailableException or SqlException)
        {
            Log.Error("Preparing the clipboard content failed", error);
            return false;
        }
        MoveToTop(items);
        return true;
    }

    /// <summary>提到最前只是整理历史,失败不能连累已经写好的内容。</summary>
    private void MoveToTop(IReadOnlyList<ClipItem> items)
    {
        if (!settings.Current.MoveToTopAfterPasting) return;
        try
        {
            store.Touch([.. items.Select(item => item.Id)]);
        }
        catch (SqlException error)
        {
            Log.Error("Moving pasted items to the top failed", error);
        }
    }

    private async Task DeliverAsync()
    {
        if (!settings.Current.AutoPaste)
        {
            dismissPanel();
            return;
        }
        if (foreground.IsTargetIsolatedFromInput)
        {
            dismissPanel();
            ManualPasteNeeded?.Invoke();
            return;
        }
        // 面板此刻还是前台窗口,系统允许前台窗口把前台交给别人;先收起面板,这项权限就可能已经失去
        var restored = await foreground.RestoreAsync();
        dismissPanel();
        if (!restored)
        {
            Log.Error("Bringing the original application back to the front failed, so the paste key was not sent");
            if (foreground.Target != 0) PasteFailed?.Invoke();
            return;
        }
        await KeystrokeInjector.PasteAsync(ModifierReleaseTimeout);
    }
}
