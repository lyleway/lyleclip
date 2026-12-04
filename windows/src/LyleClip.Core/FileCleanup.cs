namespace LyleClip.Core;

/// <summary>
/// 善后用的删除:失败只记日志。善后总发生在别的操作收尾或出错的路径上,
/// 它自己的失败(目录已不存在、文件被占用)不能盖掉原本的错误,也不该让一次成功的操作变成失败。
/// </summary>
internal static class FileCleanup
{
    public static void TryDeleteFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Removing {Path.GetFileName(path)} failed", error);
        }
    }

    public static void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error($"Removing directory {Path.GetFileName(path)} failed", error);
        }
    }
}
