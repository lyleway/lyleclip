using System.Globalization;

namespace LyleClip.TestKit;

/// <summary>
/// 把实测数据追加到文件,CI 把它作为产物保存下来:性能与内存结论只能来自真实运行,不能凭推断。
/// 路径由环境变量 <c>LYLECLIP_MEASUREMENTS</c> 指定,默认放在临时目录。
/// </summary>
public static class Measurements
{
    public static string Path => Environment.GetEnvironmentVariable("LYLECLIP_MEASUREMENTS")
        ?? System.IO.Path.Combine(System.IO.Path.GetTempPath(), "lyleclip-measurements.txt");

    public static void Record(string name, string value) => File.AppendAllText(Path, $"{name}={value}{Environment.NewLine}");

    public static void Record(string name, double value, string format = "F0") => Record(name, value.ToString(format, CultureInfo.InvariantCulture));
}
