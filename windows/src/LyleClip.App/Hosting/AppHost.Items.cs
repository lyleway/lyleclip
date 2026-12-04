using System.Text;
using LyleClip.App.Dialogs;
using LyleClip.Core;
using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using LyleClip.Platform.Shell;
using LyleClip.Presentation;

namespace LyleClip.App.Hosting;

/// <summary>卡片右键菜单里按内容类型出现的动作:打开链接、在资源管理器中显示、另存为文件。</summary>
internal sealed partial class AppHost
{
    /// <summary>Windows 文件名不允许的字符;取自系统,而不是写死一份。</summary>
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    private const int MaxFileNameLength = 100;

    private void PerformItemAction(ClipItemAction action, ClipItem item)
    {
        _panel.Dismiss();
        switch (action)
        {
            case ClipItemAction.OpenLink:
                if (ContentOf(item) is { } link) ShellActions.OpenLink(link);
                break;
            case ClipItemAction.ShowInFileExplorer:
                // 文件条目的内容是换行分隔的路径;资源管理器一次只能定位一个,取第一个
                if (ContentOf(item)?.Split('\n')[0] is { Length: > 0 } path) ShellActions.Reveal(path);
                break;
            case ClipItemAction.SaveToFile:
                SaveToFile(item);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private void SaveToFile(ClipItem item)
    {
        if (SavableFileOf(item) is not { } file) return;
        if (FileDialogs.PickSavePath(null, file.Name, file.FilterName, file.Extension) is not { } path) return;
        try
        {
            AtomicFile.WriteAllBytes(path, file.Data);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Saving the file failed", error);
            MessageDialog.Notify(null, Strings.SaveFileFailed);
        }
    }

    /// <summary>图片原样存出(保留原有格式);文本以 UTF-8 存成 .txt,有标题时用标题作文件名。</summary>
    private SavableFile? SavableFileOf(ClipItem item)
    {
        try
        {
            if (_store.ImagePath(item) is { } image)
            {
                var extension = Path.GetExtension(image).TrimStart('.');
                return new SavableFile(File.ReadAllBytes(image), $"{Strings.SaveImageFileName}.{extension}", Strings.FilterImageFiles, extension);
            }
            if (_store.FullContent(item.Id) is not { } text) return null;
            var name = string.IsNullOrWhiteSpace(item.Title) ? Strings.SaveTextFileName : FileNameOf(item.Title);
            return new SavableFile(Encoding.UTF8.GetBytes(text), $"{name}.txt", Strings.FilterTextFiles, "txt");
        }
        catch (Exception error) when (error is SqlException or IOException or UnauthorizedAccessException)
        {
            Log.Error("Reading the clip to save failed", error);
            return null;
        }
    }

    /// <summary>标题里可能有文件名不允许的字符(冒号、斜杠),换成下划线,否则保存对话框会拒绝这个名字。</summary>
    private static string FileNameOf(string title)
    {
        var name = string.Concat(title.Trim().Select(character => InvalidFileNameChars.Contains(character) ? '_' : character));
        return name.Length > MaxFileNameLength ? name[..MaxFileNameLength] : name;
    }

    private sealed record SavableFile(byte[] Data, string Name, string FilterName, string Extension);
}
