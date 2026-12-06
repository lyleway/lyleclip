using System.Globalization;

namespace LyleClip.Core.Updates;

/// <summary>上次成功检查更新的时间,记在数据目录里的一个小文件中:下次启动据此决定要不要再问一次。</summary>
public sealed class LastCheckFile(string path)
{
    /// <summary>文件不存在或内容读不懂时为 null,按没检查过处理。</summary>
    public DateTimeOffset? Read()
    {
        try
        {
            return DateTimeOffset.TryParse(File.ReadAllText(path), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>写不进去不影响本次运行,只是下次启动会再检查一次。</summary>
    public void Write(DateTimeOffset time)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            AtomicFile.WriteAllText(path, time.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Log.Error("Saving the time of the last update check failed", error);
        }
    }
}
