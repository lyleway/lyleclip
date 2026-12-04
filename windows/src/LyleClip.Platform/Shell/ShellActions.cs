using System.Diagnostics;
using System.ComponentModel;
using LyleClip.Core;

namespace LyleClip.Platform.Shell;

/// <summary>交给资源管理器与默认浏览器完成的动作。</summary>
public static class ShellActions
{
    /// <summary>
    /// 只打开常见的网络协议。剪贴板里的内容来路不明,别的协议(ms-msdt: 之类的系统处理程序)
    /// 被"打开链接"一点就会触发,风险远大于便利。
    /// </summary>
    private static readonly string[] SafeSchemes = ["http", "https", "ftp", "ftps", "mailto"];

    /// <summary>是不是可以放心交给系统打开的链接。</summary>
    public static bool IsSafeLink(string text) =>
        Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) && SafeSchemes.Contains(uri.Scheme, StringComparer.OrdinalIgnoreCase);

    /// <summary>返回是否已交给系统打开。</summary>
    public static bool OpenLink(string text) =>
        IsSafeLink(text) && Start(new ProcessStartInfo(new Uri(text.Trim()).AbsoluteUri) { UseShellExecute = true });

    /// <summary>在资源管理器里选中文件;文件已被移走时打开它所在的文件夹,文件夹也不在了就什么都不做。</summary>
    public static void Reveal(string path)
    {
        if (File.Exists(path) || Directory.Exists(path))
        {
            Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\""));
        }
        else if (Path.GetDirectoryName(path) is { } folder && Directory.Exists(folder))
        {
            Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\""));
        }
    }

    public static void OpenFolder(string folder)
    {
        Directory.CreateDirectory(folder);
        Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\""));
    }

    private static bool Start(ProcessStartInfo info)
    {
        try
        {
            using var process = Process.Start(info);
            return process is not null;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            Log.Error("Starting a program failed", error);
            return false;
        }
    }
}
