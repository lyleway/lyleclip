using LyleClip.App.Dialogs;
using LyleClip.App.Settings;
using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Settings;
using LyleClip.Core.Storage;
using LyleClip.Presentation;

namespace LyleClip.App.Hosting;

/// <summary>设置、查看器、欢迎页与各类编辑窗口的装配。</summary>
internal sealed partial class AppHost
{
    private const string SettingsWindowId = "settings";
    private const string ViewerWindowId = "viewer";

    private readonly WindowCoordinator _windows = new();

    private void ShowSettings()
    {
        _panel.Dismiss();
        _windows.Present(SettingsWindowId, () => new SettingsWindow(new SettingsViewModel(_launch.Settings, BuildSettingsActions()), _appIcons));
    }

    private void ShowClipboardViewer()
    {
        _panel.Dismiss();
        _windows.Present(ViewerWindowId, () => new ClipboardViewerWindow());
    }

    /// <summary>
    /// 全新安装后的第一次启动弹出欢迎窗口;已经有历史的用户(包括从旧版本升级上来的)不会被打扰。
    /// 必须在开始监听剪贴板之前调用:否则新用户启动瞬间复制的内容会让历史变成非空,欢迎窗口就被跳过了。
    /// </summary>
    private void ShowWelcomeIfNewInstall()
    {
        var marker = _launch.Paths.WelcomeMarker;
        if (File.Exists(marker)) return;
        try
        {
            File.WriteAllBytes(marker, []);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // 记不住"已经欢迎过",每次启动都会弹出;宁可不弹
            Log.Error("Writing the welcome marker failed", error);
            return;
        }
        if (_store.ClipCount() > 0) return;
        WindowCoordinator.Show(new WelcomeWindow(HotKeyDisplay.Format(_launch.Settings.Current.HotKey)));
    }

    /// <summary>清空历史无法撤销:先让面板退场,再弹出确认框。取消键是默认键,误按回车不会清空。</summary>
    private void ConfirmClearHistory(Action proceed)
    {
        _panel.Dismiss();
        if (MessageDialog.Confirm(null, Strings.ClearHistoryTitle, Strings.ClearHistoryMessage, Strings.ClearHistoryConfirm)) proceed();
    }

    private void EditText(ClipItem item)
    {
        _panel.Dismiss();
        if (ContentOf(item) is not { } text) return;
        var editor = new TextEditorWindow(
            Strings.EditorEditText,
            TextEditorModel.ForExistingText(text),
            edited => Guard("Editing the text", () => _store.SetText(edited, item.Id)));
        WindowCoordinator.Show(editor);
    }

    private void NewTextClip()
    {
        _panel.Dismiss();
        WindowCoordinator.Show(new TextEditorWindow(Strings.EditorNewTextClip, TextEditorModel.ForNewClip(), text => _model.AddTextClip(text)));
    }

    private void EditTitle(ClipItem item)
    {
        _panel.Dismiss();
        WindowCoordinator.Show(new TitleEditorWindow(item.Title, title => Guard("Setting the title", () => _store.SetTitle(title, item.Id))));
    }

    private void EditExistingList(ClipList list)
    {
        if (list.IsSmart) EditSmartList(list);
        else EditList(list);
    }

    /// <summary>list 为 null 表示新建。</summary>
    private void EditList(ClipList? list)
    {
        _panel.Dismiss();
        var model = new ListEditorModel(list?.Name ?? "", list?.Color ?? ListColor.Blue);
        var title = list is null ? Strings.EditorNewList : Strings.EditorEditList;
        WindowCoordinator.Show(new ListEditorWindow(title, model, () => Guard("Saving the list", () => SaveList(list, model))));
    }

    private void EditSmartList(ClipList? list)
    {
        _panel.Dismiss();
        var model = new SmartListEditorModel(list, KnownApps());
        var title = list is null ? Strings.EditorNewSmartList : Strings.EditorEditSmartList;
        WindowCoordinator.Show(new ListEditorWindow(title, model, () => Guard("Saving the smart list", () => SaveList(list, model))));
    }

    private void SaveList(ClipList? existing, ListEditorModel model)
    {
        var rules = (model as SmartListEditorModel)?.Rules;
        if (existing is null) _store.CreateList(model.TrimmedName, model.Color, rules);
        else _store.Update(existing with { Name = model.TrimmedName, Color = model.Color, Rules = rules });
    }

    /// <summary>历史里出现过的来源应用;读不出来时按没有处理,不影响编辑器打开。</summary>
    private IReadOnlyList<AppIdentity> KnownApps()
    {
        try
        {
            return _store.SourceApps();
        }
        catch (SqlException error)
        {
            Log.Error("Reading the source apps failed", error);
            return [];
        }
    }

    private string? ContentOf(ClipItem item)
    {
        try
        {
            return _store.FullContent(item.Id);
        }
        catch (SqlException error)
        {
            Log.Error("Reading the clip failed", error);
            return null;
        }
    }

    /// <summary>界面操作触发的存储写入失败时只记录:用户操作的窗口已经关闭,没有地方展示,下次打开会看到真实状态。</summary>
    private static void Guard(string action, Action write)
    {
        try
        {
            write();
        }
        catch (SqlException error)
        {
            Log.Error($"{action} failed", error);
        }
    }
}
