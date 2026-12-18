using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LyleClip.Presentation.Tests;

public sealed partial class LocalizationTests
{
    private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-Hans");

    [GeneratedRegex(@"\{(\d+)(?::[^}]*)?\}")]
    private static partial Regex Placeholder();

    private static Dictionary<string, string> Entries(CultureInfo culture)
    {
        // tryParents 为 false:只取这一种语言自己的资源,缺键不会被默认语言悄悄补上而掩盖漏译
        var set = Strings.ResourceManager.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new InvalidOperationException($"No resources for {culture.Name}");
        return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
    }

    private static string[] Slots(string text) => [.. Placeholder().Matches(text).Select(match => match.Groups[1].Value).Order()];

    [Fact]
    public void ChineseTranslatesEveryKeyAndNothingElse()
    {
        var english = Entries(CultureInfo.InvariantCulture);
        var chinese = Entries(Chinese);

        Assert.Empty(english.Keys.Except(chinese.Keys));
        Assert.Empty(chinese.Keys.Except(english.Keys));
    }

    /// <summary>
    /// 两种语言里本来就一样的文字:快捷键与单位的写法、语言自己的名字、示例占位。
    /// 其余的条目中文与英文相同,就是把英文原文抄了进来,没有翻译。
    /// </summary>
    private static readonly HashSet<string> SameInBothLanguages =
    [
        nameof(Strings.AppName),
        nameof(Strings.EditorExtensionPlaceholder),
        nameof(Strings.ExclusionFormatPlaceholder),
        nameof(Strings.ExclusionPatternPlaceholder),
        nameof(Strings.GeneralLanguageEnglish),
        nameof(Strings.GeneralLanguageChinese),
        nameof(Strings.KeysSelectAll),
        nameof(Strings.KeysCycleLists),
        nameof(Strings.KeysEnter),
        nameof(Strings.KeysShiftEnter),
        nameof(Strings.KeysQuickPaste),
        nameof(Strings.KeysCopy),
        nameof(Strings.KeysFind),
        nameof(Strings.KeysSettings),
        nameof(Strings.KeysPin),
        nameof(Strings.KeysListStyle),
        nameof(Strings.KeysNewText),
        nameof(Strings.KeysDelete),
        nameof(Strings.KeysUndo),
        nameof(Strings.KeysEscape),
        nameof(Strings.AboutX),
        nameof(Strings.SizeKilobytes),
        nameof(Strings.SizeMegabytes),
        nameof(Strings.SizeGigabytes),
    ];

    [Fact]
    public void ChineseTextIsTranslatedNotCopiedFromEnglish()
    {
        var chinese = Entries(Chinese);

        var copied = Entries(CultureInfo.InvariantCulture)
            .Where(entry => chinese[entry.Key] == entry.Value && !SameInBothLanguages.Contains(entry.Key))
            .Select(entry => $"{entry.Key}: {entry.Value}");

        Assert.Empty(copied);
    }

    [Fact]
    public void NoTextIsBlank()
    {
        foreach (var culture in new[] { CultureInfo.InvariantCulture, Chinese })
        {
            Assert.All(Entries(culture), entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value), $"{culture.Name}/{entry.Key}"));
        }
    }

    [Fact]
    public void BothLanguagesFillTheSamePlaceholders()
    {
        var english = Entries(CultureInfo.InvariantCulture);
        var chinese = Entries(Chinese);

        foreach (var (key, text) in english)
        {
            Assert.True(Slots(text).SequenceEqual(Slots(chinese[key])), $"{key}: “{text}” ≠ “{chinese[key]}”");
        }
    }

    [Fact]
    public void EveryPatternCanBeFormatted()
    {
        // 带占位符的文字交给 string.Format:括号不配对、格式写错会在运行时抛 FormatException,在这里提前暴露
        foreach (var culture in new[] { CultureInfo.InvariantCulture, Chinese })
        {
            foreach (var (key, text) in Entries(culture).Where(entry => Placeholder().IsMatch(entry.Value)))
            {
                var formatted = string.Format(CultureInfo.InvariantCulture, text, 1, 2, 3, 4);
                Assert.False(string.IsNullOrWhiteSpace(formatted), $"{culture.Name}/{key}");
            }
        }
    }

    [Fact]
    public void TheUiLanguageDecidesWhichTextIsShown()
    {
        var chinese = Entries(Chinese);
        using (UiCulture.Use("en-US")) Assert.Equal("Text", Strings.KindText);
        using (UiCulture.Use("zh-Hans")) Assert.Equal(chinese[nameof(Strings.KindText)], Strings.KindText);
    }

    [Theory]
    [InlineData("zh-CN")]
    [InlineData("zh-SG")]
    public void MainlandAndSingaporeChineseUseTheSimplifiedChineseText(string culture)
    {
        using var _ = UiCulture.Use(culture);
        Assert.Equal(Entries(Chinese)[nameof(Strings.KindText)], Strings.KindText);
    }

    [Theory]
    [InlineData("fr-FR")]
    [InlineData("zh-TW")]
    public void OtherLanguagesFallBackToEnglish(string culture)
    {
        using var _ = UiCulture.Use(culture);
        Assert.Equal("Text", Strings.KindText);
    }
}
