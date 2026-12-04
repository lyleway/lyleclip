using System.Diagnostics;

namespace LyleClip.Core;

/// <summary>
/// 错误日志的出口。Core 不关心日志落在哪里:应用启动时把 <see cref="Sink"/> 换成写文件,测试与默认情况下只写调试输出。
/// </summary>
public static class Log
{
    public static Action<string> Sink { get; set; } = message => Debug.WriteLine(message);

    public static void Error(string message) => Sink(message);

    public static void Error(string message, Exception error) => Sink($"{message}: {error.GetType().Name}: {error.Message}");
}
