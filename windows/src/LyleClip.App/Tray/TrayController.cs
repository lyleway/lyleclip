using System.Windows.Controls;
using LyleClip.App.Controls;
using LyleClip.Platform;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Tray;

/// <summary>托盘菜单里各项的去向。</summary>
internal sealed record TrayActions(
    Action TogglePanel, Action ShowPanel, Action TogglePause, Action OpenViewer, Action OpenSettings, Action OpenUpdate, Action Quit);

/// <summary>
/// 通知区域里的图标:左键直接开关面板,右键展开菜单。暂停记录时换成灰色图标,图标是否显示由设置决定。
/// </summary>
internal sealed class TrayController : IDisposable
{
    /// <summary>暂停时的灰色图标随程序一起发布成文件,与程序自带的图标一样按系统要求的尺寸加载。</summary>
    private const string PausedIconFile = "TrayPaused.ico";

    private readonly TrayIcon _icon;
    private readonly TrayActions _actions;
    private readonly Func<bool> _isPaused;
    private readonly Func<bool> _isVisible;
    private readonly Func<string?> _availableVersion;
    private readonly NativeIcon? _normalIcon;
    private readonly NativeIcon? _pausedIcon;
    private readonly TrayMenuHost _host = new();

    /// <param name="availableVersion">有新版本时是它的版本号:图标的提示文字与菜单第一项都由它而来。</param>
    public TrayController(MessageWindow window, TrayActions actions, Func<bool> isPaused, Func<bool> isVisible, Func<string?> availableVersion)
    {
        _actions = actions;
        _isPaused = isPaused;
        _isVisible = isVisible;
        _availableVersion = availableVersion;
        var size = NativeIcon.SmallSize;
        _normalIcon = Environment.ProcessPath is { } program ? NativeIcon.Load(program, size) : null;
        _pausedIcon = NativeIcon.Load(Path.Combine(AppContext.BaseDirectory, PausedIconFile), size);
        _icon = new TrayIcon(window);
        _icon.Selected += actions.TogglePanel;
        _icon.ContextRequested += ShowMenu;
        Refresh();
    }

    /// <summary>暂停状态、新版本或"显示托盘图标"设置变化后调用:图标样式、提示文字与是否显示一并更新。</summary>
    public void Refresh()
    {
        if (!_isVisible())
        {
            _icon.Hide();
            return;
        }
        var paused = _isPaused();
        _icon.Show((paused ? _pausedIcon : _normalIcon)?.Handle ?? 0, UiText.TrayTooltip(paused, _availableVersion()));
    }

    public void Dispose()
    {
        _icon.Dispose();
        _normalIcon?.Dispose();
        _pausedIcon?.Dispose();
        _host.Close();
    }

    /// <summary>每次展开时重新建菜单,暂停状态的措辞与新版本的提示总是最新的。</summary>
    private void ShowMenu(int x, int y)
    {
        var menu = new ContextMenu();
        if (UiText.UpdateMenuTitle(_availableVersion()) is { } updateTitle)
        {
            menu.Items.Add(MenuItems.Create(updateTitle, _actions.OpenUpdate));
            menu.Items.Add(new Separator());
        }
        menu.Items.Add(MenuItems.Create(Strings.TrayShowPanel, _actions.ShowPanel));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(_isPaused() ? Strings.MenuResumeRecording : Strings.MenuPauseRecording, _actions.TogglePause));
        menu.Items.Add(MenuItems.Create(Strings.MenuClipboardViewer, _actions.OpenViewer));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.TraySettings, _actions.OpenSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.MenuQuit, _actions.Quit));
        _host.Open(menu, x, y);
    }
}
