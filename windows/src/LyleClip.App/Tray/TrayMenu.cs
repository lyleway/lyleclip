using System.Windows.Controls;
using LyleClip.App.Controls;
using LyleClip.Presentation;

namespace LyleClip.App.Tray;

/// <summary>托盘右键菜单的内容:有新版本时第一项带用户去看它,其余各项与有没有新版本无关。</summary>
internal static class TrayMenu
{
    /// <param name="isPaused">暂停记录时,"暂停记录"这一项换成"继续记录"。</param>
    /// <param name="availableVersion">有新版本时是它的版本号,否则为 null。</param>
    public static ContextMenu Build(TrayActions actions, bool isPaused, string? availableVersion)
    {
        var menu = new ContextMenu();
        if (UiText.UpdateMenuTitle(availableVersion) is { } updateTitle)
        {
            menu.Items.Add(MenuItems.Create(updateTitle, actions.OpenUpdate));
            menu.Items.Add(new Separator());
        }
        menu.Items.Add(MenuItems.Create(Strings.TrayShowPanel, actions.ShowPanel));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(isPaused ? Strings.MenuResumeRecording : Strings.MenuPauseRecording, actions.TogglePause));
        menu.Items.Add(MenuItems.Create(Strings.MenuClipboardViewer, actions.OpenViewer));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.TraySettings, actions.OpenSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItems.Create(Strings.MenuQuit, actions.Quit));
        return menu;
    }
}
