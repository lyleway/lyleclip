using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using LyleClip.Presentation;

namespace LyleClip.App.Tests;

/// <summary>
/// 中文界面里不该出现英文原文。文字在窗口创建或模型刷新时按线程当时的语言取用,语言没有生效,界面就悄悄回到英文:
/// 资源文件里的翻译再全,也只有看屏幕上实际显示的文字才发现得了。
/// </summary>
internal static partial class LanguageLeaks
{
    [GeneratedRegex(@"\{\d+(?::[^}]*)?\}")]
    private static partial Regex Placeholder();

    /// <summary>每条"中文与英文不同"的文字对应的英文原文,带占位符的按它的格式匹配。</summary>
    private static readonly Regex[] EnglishTexts = EnglishOnlyTexts();

    /// <summary>当前是中文界面时,检查此刻显示着的所有窗口;<paramref name="state"/> 说明这是界面的哪一种状态。</summary>
    public static void AssertNone(string state = "at the end of the test")
    {
        if (CultureInfo.CurrentUICulture.Name != Appearance.Chinese) return;
        var leaked = Application.Current.Windows.OfType<Window>()
            .Where(window => window.IsVisible)
            .SelectMany(window => window.Texts().Where(IsEnglishText).Select(text => $"{window.GetType().Name}: “{text}”"))
            .ToList();
        Assert.True(leaked.Count == 0, $"{leaked.Count} text(s) are shown in English in the Chinese interface ({state}):{Environment.NewLine}{string.Join(Environment.NewLine, leaked)}");
    }

    private static bool IsEnglishText(string text) => EnglishTexts.Any(pattern => pattern.IsMatch(text));

    private static Regex[] EnglishOnlyTexts()
    {
        var english = Entries(CultureInfo.InvariantCulture);
        var chinese = Entries(CultureInfo.GetCultureInfo(Appearance.Chinese));
        return
        [
            .. english.Where(entry => chinese[entry.Key] != entry.Value).Select(entry => AsPattern(entry.Value)),
        ];
    }

    /// <summary>只取这一种语言自己的资源,缺键不会被默认语言补上而掩盖问题。</summary>
    private static Dictionary<string, string> Entries(CultureInfo culture) =>
        (Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false) ?? throw new InvalidOperationException($"No resources for {culture.Name}"))
            .Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);

    private static Regex AsPattern(string text) =>
        new($"^{string.Join(".+", Placeholder().Split(text).Select(Regex.Escape))}$", RegexOptions.CultureInvariant);
}
