namespace LyleClip.App.Tests;

/// <summary>界面的外观:明暗主题与界面语言。每个窗口都要在这几种外观下排版正常,截图文件名带上它,一眼就能分辨。</summary>
public static class Appearance
{
    public const string English = "en-US";
    public const string Chinese = "zh-Hans";

    /// <summary>明、暗主题各一遍;中文界面的文字长度、字体都与英文不同,另加一遍(主题不影响文字排版,只看明亮的)。</summary>
    public static IReadOnlyList<(bool Dark, string Language)> Combinations { get; } =
    [
        (false, English),
        (true, English),
        (false, Chinese),
    ];

    /// <summary>给 <c>[MemberData]</c> 用:测试方法带 <c>(bool dark, string language)</c> 两个参数。</summary>
    public static TheoryData<bool, string> All
    {
        get
        {
            var data = new TheoryData<bool, string>();
            foreach (var (dark, language) in Combinations) data.Add(dark, language);
            return data;
        }
    }

    public static string Name(bool dark, string language) =>
        language == English ? Theme(dark) : $"{Theme(dark)}-{language}";

    private static string Theme(bool dark) => dark ? "dark" : "light";
}
