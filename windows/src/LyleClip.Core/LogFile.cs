using System.Globalization;

namespace LyleClip.Core;

/// <summary>
/// 把 <see cref="Log"/> 的输出写进文件。日志只用来排查问题,不能无限增长:超过上限就把当前文件换成 .old 重新开始,
/// 磁盘上最多留两份。写日志本身失败时静默放弃,不能因为记不下错误而让应用出错。
/// </summary>
public static class LogFile
{
    public const long DefaultMaxBytes = 512 * 1024;

    private static readonly Lock Gate = new();

    public static void Attach(string path, long maxBytes = DefaultMaxBytes) => Log.Sink = message => Append(path, message, maxBytes);

    private static void Append(string path, string message, long maxBytes)
    {
        var line = $"{DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {message}{Environment.NewLine}";
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length >= maxBytes) File.Move(path, path + ".old", overwrite: true);
                File.AppendAllText(path, line);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // 日志写不进去时没有更合适的去处
            }
        }
    }
}
