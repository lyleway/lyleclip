namespace LyleClip.App.Hosting;

/// <summary>面板需要宿主完成的动作:粘贴、开窗口、编辑等。</summary>
internal sealed partial class AppHost
{
    private void WirePanelActions()
    {
        var actions = _model.Actions;
        actions.Paste = _paste.Paste;
        actions.Copy = _paste.Copy;
        actions.PerformItemAction = PerformItemAction;
        actions.Dismiss = _panel.Dismiss;
        actions.OpenSettings = ShowSettings;
        actions.EditText = EditText;
        actions.EditTitle = EditTitle;
        actions.NewTextClip = NewTextClip;
        actions.NewList = () => EditList(null);
        actions.NewSmartList = () => EditSmartList(null);
        actions.EditList = EditExistingList;
        actions.TogglePause = TogglePause;
        actions.OpenClipboardViewer = ShowClipboardViewer;
        actions.Quit = Quit;
        actions.ConfirmClearHistory = ConfirmClearHistory;
        actions.CaptureClipboard = () => _ = _monitor.CaptureNowAsync();
    }
}
