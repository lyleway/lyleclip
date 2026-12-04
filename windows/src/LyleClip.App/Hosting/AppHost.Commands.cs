using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Platform.Input;
using LyleClip.Presentation;

namespace LyleClip.App.Hosting;

/// <summary>命令(命令行、再次启动、自动化工具下发)与全局快捷键的执行。</summary>
internal sealed partial class AppHost
{
    /// <summary>
    /// 向系统注册没有成功的快捷键(被 Windows 或别的程序占用)。设置窗口据此提示用户换一个。
    /// </summary>
    private readonly HashSet<HotKeySlot> _unavailableHotKeys = [];

    private void Execute(string command)
    {
        if (AppCommands.Parse(command) is { } parsed) Execute(parsed);
        else Log.Error($"Unknown command '{command}'");
    }

    private void Execute(AppCommand command)
    {
        switch (command)
        {
            case AppCommand.Show: _panel.Show(atCursor: false); break;
            case AppCommand.ShowCursor: _panel.Show(atCursor: true); break;
            case AppCommand.Toggle: _panel.Toggle(atCursor: false); break;
            case AppCommand.Settings: ShowSettings(); break;
            case AppCommand.Viewer: ShowClipboardViewer(); break;
            case AppCommand.Pause: SetPaused(true); break;
            case AppCommand.Resume: SetPaused(false); break;
        }
    }

    private void RegisterHotKeys()
    {
        foreach (var slot in HotKeySlots.All) RegisterHotKey(slot);
    }

    /// <summary>
    /// 启动时没能注册的快捷键要当场告诉用户,否则按下去毫无反应,没人知道是被别的程序占用了。
    /// 在设置里改键遇到同样的问题,由设置窗口提示。
    /// </summary>
    private void NotifyUnavailableHotKeys()
    {
        var settings = _launch.Settings.Current;
        var notices = HotKeySlots.All
            .Where(_unavailableHotKeys.Contains)
            .Select(settings.Get)
            .OfType<HotKeySpec>()
            .Select(spec => UiText.Format(Strings.ShortcutInUse, HotKeyDisplay.Format(spec)))
            .ToList();
        if (notices.Count > 0) _toast.Display(string.Join(Environment.NewLine, notices));
    }

    /// <summary>未设置的快捷键要注销,否则用户清除快捷键后旧组合键仍然生效。</summary>
    private void RegisterHotKey(HotKeySlot slot)
    {
        var id = (int)slot;
        _unavailableHotKeys.Remove(slot);
        if (_launch.Settings.Current.Get(slot) is not { } spec)
        {
            _hotKeys.Unregister(id);
            return;
        }
        if (_hotKeys.Register(id, spec, () => Perform(slot)) != HotKeyRegistration.Registered) _unavailableHotKeys.Add(slot);
    }

    private void Perform(HotKeySlot slot)
    {
        switch (slot)
        {
            case HotKeySlot.Panel: _panel.Toggle(atCursor: false); break;
            case HotKeySlot.Cursor: _panel.Toggle(atCursor: true); break;
            case HotKeySlot.PasteLatestPlainText: _ = PasteLatestAsPlainTextAsync(); break;
            case HotKeySlot.Pause: TogglePause(); break;
        }
    }

    /// <summary>不唤出面板,把最新一条以纯文本粘贴到当前应用。</summary>
    private async Task PasteLatestAsPlainTextAsync()
    {
        _foreground.Capture();
        // 刚复制的内容可能还没等到剪贴板的变化通知
        await _monitor.CaptureNowAsync();
        try
        {
            var latest = _store.Items(new ItemQuery { Limit = 1 });
            if (latest.Count > 0) _paste.Paste(latest, PasteMode.PlainText);
        }
        catch (SqlException error)
        {
            Log.Error("Reading the latest clip failed", error);
        }
    }
}
