using System.Diagnostics;

namespace LyleClip.TestKit;

public static class CpuTime
{
    /// <summary>
    /// <paramref name="work"/> 消耗的 CPU 秒数。性能用例用它而不是墙钟:机器负载造成的等待不会算进来,
    /// 只拦截代码自身的退化。测试集串行运行,进程 CPU 时间就是被测代码的。
    /// </summary>
    public static double Of(Action work)
    {
        var process = Process.GetCurrentProcess();
        var start = process.TotalProcessorTime;
        work();
        process.Refresh();
        return (process.TotalProcessorTime - start).TotalSeconds;
    }
}
