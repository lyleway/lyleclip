using System.Globalization;
using LyleClip.Core.Clips;

namespace LyleClip.Presentation;

/// <summary>卡片上显示的文字:从条目的数据换算成用户看到的样子。</summary>
public static class CardText
{
    /// <summary>卡片右上角的时间:当天显示时分,更早显示年/月/日。数字格式固定,不随界面语言变化。</summary>
    public static string Date(DateTimeOffset date, DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        zone ??= TimeZoneInfo.Local;
        var local = TimeZoneInfo.ConvertTime(date, zone);
        return local.Date == TimeZoneInfo.ConvertTime(now, zone).Date
            ? local.ToString("HH:mm", CultureInfo.InvariantCulture)
            : local.ToString("yyyy/M/d", CultureInfo.InvariantCulture);
    }

    /// <summary>文件条目的内容是换行分隔的路径。卡片上只放第一个文件名,其余折成 "+N"。</summary>
    public static string FileSummary(string paths)
    {
        var names = FilePaths(paths).Select(PathText.FileName).ToList();
        if (names.Count == 0) return "";
        return names.Count > 1 ? $"{names[0]} +{names.Count - 1}" : names[0];
    }

    public static IReadOnlyList<string> FilePaths(string paths) => [.. paths.Split('\n', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>颜色卡片上显示的色值:只去掉两端空白,保留用户复制时的写法。</summary>
    public static string ColorValue(string preview) => preview.Trim();

    /// <summary>"RGB 12, 34, 56"。颜色带透明度时这里只给出 RGB 三个分量;这是技术标记,不随界面语言翻译。</summary>
    public static string RgbDescription(RgbaColor color) =>
        string.Create(CultureInfo.InvariantCulture, $"RGB {Channel(color.Red)}, {Channel(color.Green)}, {Channel(color.Blue)}");

    private static int Channel(double value) => (int)Math.Round(value * 255, MidpointRounding.AwayFromZero);
}
