namespace LyleClip.App.Hosting;

/// <summary>面板需要宿主完成的动作:粘贴、开窗口等。</summary>
internal sealed partial class AppHost
{
    private void WirePanelActions()
    {
        var actions = _model.Actions;
        actions.Paste = _paste.Paste;
        actions.Copy = _paste.Copy;
        actions.Dismiss = _panel.Dismiss;
        actions.TogglePause = TogglePause;
        actions.Quit = Quit;
        actions.CaptureClipboard = () => _ = _monitor.CaptureNowAsync();
        actions.OpenSettings = ShowSettings;
        actions.OpenClipboardViewer = ShowClipboardViewer;
    }

    private void ShowSettings() => _panel.Dismiss();

    private void ShowClipboardViewer() => _panel.Dismiss();
}
