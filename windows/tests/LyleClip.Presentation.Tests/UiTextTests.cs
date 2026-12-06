using LyleClip.Core.Clips;
using LyleClip.Core.Settings;

namespace LyleClip.Presentation.Tests;

public sealed class UiTextTests
{
    [Fact]
    public void EnglishUsesTheSingularOnlyForOne()
    {
        using var _ = UiCulture.Use("en-US");

        Assert.Equal("1 item", UiText.Items(1));
        Assert.Equal("0 items", UiText.Items(0));
        Assert.Equal("12 items", UiText.Items(12));
        Assert.Equal("1 item deleted", UiText.Deleted(1));
        Assert.Equal("3 items deleted", UiText.Deleted(3));
        Assert.Equal("Imported 1 item", UiText.Imported(1));
        Assert.Equal("Imported 2 items", UiText.Imported(2));
        Assert.Equal("Exported 1 item", UiText.Exported(1));
        Assert.Equal("Exported 5 items", UiText.Exported(5));
        Assert.Equal("1 day", UiText.Days(1));
        Assert.Equal("30 days", UiText.Days(30));
        Assert.Equal("4 selected", UiText.Selected(4));
    }

    [Fact]
    public void ChineseHasNoPluralForms()
    {
        using var _ = UiCulture.Use("zh-Hans");

        Assert.Equal("1 项", UiText.Items(1));
        Assert.Equal("5 项", UiText.Items(5));
        Assert.Equal("已删除 3 项", UiText.Deleted(3));
        Assert.Equal("已选 4 项", UiText.Selected(4));
        Assert.Equal("30 天", UiText.Days(30));
    }

    [Fact]
    public void LargeNumbersFollowTheCurrentCulture()
    {
        using var _ = UiCulture.Use("en-US");
        Assert.Equal("1,000 items", UiText.Format(Strings.StorageItemsLimit, 1000));
    }

    [Fact]
    public void EveryEnumValueHasText()
    {
        AssertAllNamed<ClipKind>(UiText.KindName);
        AssertAllNamed<DatePeriod>(UiText.PeriodName);
        AssertAllNamed<ConditionField>(UiText.FieldName);
        AssertAllNamed<SmartMatch>(UiText.MatchName);
        AssertAllNamed<ListColor>(UiText.ColorName);
        AssertAllNamed<ListStyle>(UiText.ListStyleName);
        AssertAllNamed<HotKeySlot>(UiText.HotKeySlotName);
        AssertAllNamed<ClipItemAction>(UiText.ItemActionName);
        foreach (var state in Enum.GetValues<EmptyListState>()) Assert.False(string.IsNullOrWhiteSpace(UiText.EmptyMessage(state).Title), $"{state}");
    }

    [Fact]
    public void ValuesOutsideTheEnumAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UiText.KindName((ClipKind)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => UiText.PeriodName((DatePeriod)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => UiText.HotKeySlotName((HotKeySlot)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => UiText.EmptyMessage((EmptyListState)99));
    }

    [Fact]
    public void OnlyListStatesExplainWhatToDoNext()
    {
        Assert.Null(UiText.EmptyMessage(EmptyListState.NothingCopied).Hint);
        Assert.Null(UiText.EmptyMessage(EmptyListState.NoResults).Hint);
        Assert.NotNull(UiText.EmptyMessage(EmptyListState.EmptyList).Hint);
        Assert.NotNull(UiText.EmptyMessage(EmptyListState.NoMatches).Hint);
    }

    private static void AssertAllNamed<TEnum>(Func<TEnum, string> name)
        where TEnum : struct, Enum
    {
        foreach (var value in Enum.GetValues<TEnum>()) Assert.False(string.IsNullOrWhiteSpace(name(value)), $"{typeof(TEnum).Name}.{value}");
    }

    [Theory]
    [InlineData(0L, "0 bytes")]
    [InlineData(999L, "999 bytes")]
    [InlineData(1_000L, "1 KB")]
    [InlineData(1_536L, "1.5 KB")]
    [InlineData(2_500_000L, "2.5 MB")]
    [InlineData(3_000_000_000L, "3 GB")]
    public void ByteSizesStepUpEveryThousand(long bytes, string expected)
    {
        using var _ = UiCulture.Use("en-US");

        Assert.Equal(expected, UiText.ByteSize(bytes));
    }

    [Fact]
    public void ByteSizesUseTheChineseUnit()
    {
        using var _ = UiCulture.Use("zh-Hans");

        Assert.Equal("12 字节", UiText.ByteSize(12));
    }

    [Fact]
    public void TheTrayTooltipGainsALineOnlyWhenANewVersionIsAvailable()
    {
        using var _ = UiCulture.Use("en-US");

        Assert.Equal("Open LyleClip (right-click for more options)", UiText.TrayTooltip(paused: false, availableVersion: null));
        Assert.Equal("LyleClip: recording is paused", UiText.TrayTooltip(paused: true, availableVersion: null));
        Assert.Equal("Open LyleClip (right-click for more options)\nVersion 0.2.0 is available", UiText.TrayTooltip(paused: false, availableVersion: "0.2.0"));
        Assert.Equal("LyleClip: recording is paused\nVersion 0.2.0 is available", UiText.TrayTooltip(paused: true, availableVersion: "0.2.0"));
    }

    [Fact]
    public void TheTrayTooltipNoticeIsTranslated()
    {
        using var _ = UiCulture.Use("zh-Hans");

        Assert.Equal("打开 LyleClip（右键查看更多选项）\n发现新版本 0.2.0", UiText.TrayTooltip(paused: false, availableVersion: "0.2.0"));
    }

    [Theory]
    [InlineData("en-US", false)]
    [InlineData("en-US", true)]
    [InlineData("zh-Hans", false)]
    [InlineData("zh-Hans", true)]
    public void TheTrayTooltipFitsWhatWindowsShowsEvenForALongVersion(string language, bool paused)
    {
        using var _ = UiCulture.Use(language);

        // 托盘提示最多 127 个字符,超出的部分被截掉:新版本那一行排在最后,最先丢的就是它
        Assert.InRange(UiText.TrayTooltip(paused, "123.456.789.1234").Length, 1, 127);
    }

    [Fact]
    public void TheTrayMenuHasAnUpdateItemOnlyWhenANewVersionIsAvailable()
    {
        using (UiCulture.Use("en-US"))
        {
            Assert.Null(UiText.UpdateMenuTitle(null));
            Assert.Equal("Version 0.2.0 Is Available…", UiText.UpdateMenuTitle("0.2.0"));
        }
        using (UiCulture.Use("zh-Hans"))
        {
            Assert.Equal("发现新版本 0.2.0…", UiText.UpdateMenuTitle("0.2.0"));
        }
    }
}
