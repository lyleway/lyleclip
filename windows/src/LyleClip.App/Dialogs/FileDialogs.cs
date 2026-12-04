using System.Windows;
using LyleClip.Presentation;
using Microsoft.Win32;

namespace LyleClip.App.Dialogs;

/// <summary>系统的打开 / 保存文件对话框。用户取消时返回 null。</summary>
internal static class FileDialogs
{
    public static string? PickSavePath(Window? owner, string fileName, string filterName, string extension)
    {
        var dialog = new SaveFileDialog
        {
            FileName = fileName,
            Filter = Filter(filterName, extension),
            DefaultExt = extension,
            AddExtension = true,
            OverwritePrompt = true,
        };
        return Show(dialog, owner) ? dialog.FileName : null;
    }

    public static string? PickOpenPath(Window? owner, string title, string filterName, string extension)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = Filter(filterName, extension), CheckFileExists = true };
        return Show(dialog, owner) ? dialog.FileName : null;
    }

    public static string? PickApplication(Window? owner) =>
        PickOpenPath(owner, Strings.ExclusionChooseApp, Strings.FilterApplications, "exe");

    private static string Filter(string name, string extension) => $"{name} (*.{extension})|*.{extension}";

    private static bool Show(FileDialog dialog, Window? owner) => (owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) == true;
}
