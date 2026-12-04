using LyleClip.Core.Clips;
using LyleClip.Core.Storage;
using static LyleClip.Core.Tests.Samples;

namespace LyleClip.Core.Tests;

public sealed class SmartListTests : IDisposable
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.Local;

    // 固定在当天中午,保证"今天 / 昨天"的边界在任何时区下都确定
    private static readonly DateTimeOffset Now = AtLocal(LocalDay(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000)), 12);

    private readonly TestWorkspace _space = new();
    private readonly ClipStore _store;
    private readonly Dictionary<string, long> _item = [];

    public SmartListTests()
    {
        _store = _space.Store();
        Add("todayMail", "Dear team", null, "com.apple.mail", DaysAgo(0, 9));
        Add("yesterdaySafari", "https://example.com", null, "com.apple.Safari", DaysAgo(1, 23));
        Add("weekCode", "def f():\n    return 1", null, "com.apple.dt.Xcode", DaysAgo(5, 10));
        Add("oldMail", "Quarterly report", null, "com.apple.mail", DaysAgo(40, 10));
        Add("files", "/tmp/Report.PDF\n/tmp/notes.txt", ClipKind.File, "com.apple.finder", DaysAgo(2, 8));
    }

    public void Dispose() => _space.Dispose();

    private static DateTime LocalDay(DateTimeOffset instant) => TimeZoneInfo.ConvertTime(instant, Zone).Date;

    private static DateTimeOffset AtLocal(DateTime day, int hour)
    {
        var local = day.AddHours(hour);
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }

    private static DateTimeOffset DaysAgo(int days, int hour) => AtLocal(LocalDay(Now).AddDays(-days), hour);

    private void Add(string name, string content, ClipKind? kind, string source, DateTimeOffset date) =>
        _item[name] = _store.Save(Make.Draft(content, kind, source, date));

    /// <summary>夹具里这几条的 id,升序。</summary>
    private long[] Expected(params string[] names) => [.. names.Select(name => _item[name]).Order()];

    private long[] Matching(SmartListRules rules)
    {
        var list = new ClipList(0, "smart", ListColor.Blue, rules);
        return [.. Ids(_store.Items(new ItemQuery { Scope = ListScope.Of(list) }, Now)).Order()];
    }

    private long[] Period(DatePeriod period) => Matching(new SmartListRules { Conditions = [new SmartCondition.CreationDate(period)] });

    [Fact]
    public void CreationDatePeriodsCoverTodayYesterdayAndTheLastDays()
    {
        Assert.Equal(Expected("todayMail"), Period(DatePeriod.Today));
        Assert.Equal(Expected("yesterdaySafari"), Period(DatePeriod.Yesterday));
        Assert.Equal(Expected("todayMail", "yesterdaySafari", "weekCode", "files"), Period(DatePeriod.Last7Days));
        // 40 天前的"oldMail"是夹具里唯一落在 30 天窗口之外的条目
        Assert.Equal(_item.Keys.Where(name => name != "oldMail").Select(name => _item[name]).Order(), Period(DatePeriod.Last30Days));
    }

    [Fact]
    public void AllVersusAnySemantics()
    {
        SmartCondition[] conditions = [new SmartCondition.CreationDate(DatePeriod.Today), new SmartCondition.SourceApp("com.apple.mail")];
        Assert.Equal(Expected("todayMail"), Matching(new SmartListRules { Match = SmartMatch.All, Conditions = conditions }));
        Assert.Equal(Expected("todayMail", "oldMail"), Matching(new SmartListRules { Match = SmartMatch.Any, Conditions = conditions }));
    }

    [Fact]
    public void ContentTypeAndTextConditions()
    {
        Assert.Equal(Expected("weekCode"), Matching(new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Code)] }));
        Assert.Equal(Expected("yesterdaySafari"), Matching(new SmartListRules { Conditions = [new SmartCondition.ContentType(ClipKind.Link)] }));
        Assert.Equal(Expected("oldMail", "files"), Matching(new SmartListRules { Conditions = [new SmartCondition.TextContains("REPORT")] }));
    }

    [Fact]
    public void FileExtensionMatchesAnyPathCaseInsensitively()
    {
        Assert.Equal(Expected("files"), Matching(new SmartListRules { Conditions = [new SmartCondition.FileExtension("pdf")] }));
        Assert.Equal(Expected("files"), Matching(new SmartListRules { Conditions = [new SmartCondition.FileExtension(".TXT")] }));
        Assert.Empty(Matching(new SmartListRules { Conditions = [new SmartCondition.FileExtension("png")] }));
    }

    [Fact]
    public void EmptyOrBlankConditionsDoNotFilter()
    {
        var everything = _item.Values.Order().ToArray();
        Assert.Equal(everything, Matching(new SmartListRules()));
        Assert.Equal(everything, Matching(new SmartListRules { Conditions = [new SmartCondition.TextContains(""), new SmartCondition.FileExtension(" ")] }));
    }

    [Fact]
    public void ASmartListCombinesWithSearchAndPersistsItsRules()
    {
        var rules = new SmartListRules { Match = SmartMatch.All, Conditions = [new SmartCondition.SourceApp("com.apple.mail")] };
        var created = _store.CreateList("Mail", ListColor.Cyan, rules);
        Assert.Equal([created], _store.Lists());
        Assert.True(created.IsSmart);

        var withSearch = new ItemQuery { Search = "quarterly", Scope = ListScope.Of(created) };
        Assert.Equal(Expected("oldMail"), Ids(_store.Items(withSearch, Now)));
        Assert.Equal(2, _store.Count(new ItemQuery { Scope = ListScope.Of(created) }, Now));
    }

    [Fact]
    public void SqlSpecialCharactersAreTreatedLiterally()
    {
        var space = _space.Store("literal");
        var id = space.Save(Make.Draft("/tmp/a_b%c.txt", ClipKind.File));
        space.Save(Make.Draft("/tmp/aXbYc.txt", ClipKind.File));

        ClipList Smart(string extension) =>
            new(0, "s", ListColor.Blue, new SmartListRules { Conditions = [new SmartCondition.FileExtension(extension)] });

        Assert.Equal(2, space.Items(new ItemQuery { Scope = ListScope.Of(Smart("txt")) }).Count);
        Assert.Empty(space.Items(new ItemQuery { Scope = ListScope.Of(Smart("t_t")) }));
        Assert.NotNull(space.Item(id));
    }

    // 个别时区在 0 点切换夏令时(古巴):0 点不存在,或 0 点出现两次。"今天"的起点必须是当天真正的第一个时刻

    private static SqlPredicate Compile(DatePeriod period, DateTimeOffset now, TimeZoneInfo zone) =>
        SmartListPredicate.Compile(new SmartListRules { Conditions = [new SmartCondition.CreationDate(period)] }, now, zone)!.Value;

    private static DateTimeOffset Parameter(SqlPredicate predicate, int index) => SqlDates.FromEpochSeconds(predicate.Parameters[index].RealValue);

    [Fact]
    public void TodayStartsAtTheFirstExistingInstantWhenMidnightIsSkipped()
    {
        var havana = TimeZoneInfo.FindSystemTimeZoneById("America/Havana");
        // 2025-03-09 古巴 0 点直接跳到 1 点(UTC-5 → UTC-4),当天的第一个时刻是 05:00Z
        var now = new DateTimeOffset(2025, 3, 9, 15, 0, 0, TimeSpan.FromHours(-4));

        Assert.Equal(new DateTimeOffset(2025, 3, 9, 5, 0, 0, TimeSpan.Zero), Parameter(Compile(DatePeriod.Today, now, havana), 0));
    }

    [Fact]
    public void TodayStartsAtTheFirstOccurrenceWhenMidnightHappensTwice()
    {
        var havana = TimeZoneInfo.FindSystemTimeZoneById("America/Havana");
        // 2025-11-02 古巴 1 点回拨到 0 点,0:00-1:00 出现两次;当天从第一个 0 点(UTC-4,04:00Z)开始
        var now = new DateTimeOffset(2025, 11, 2, 15, 0, 0, TimeSpan.FromHours(-5));

        Assert.Equal(new DateTimeOffset(2025, 11, 2, 4, 0, 0, TimeSpan.Zero), Parameter(Compile(DatePeriod.Today, now, havana), 0));
    }

    [Fact]
    public void YesterdayIsAShorterDayWhenItContainsTheSpringForward()
    {
        var havana = TimeZoneInfo.FindSystemTimeZoneById("America/Havana");
        var now = new DateTimeOffset(2025, 3, 10, 12, 0, 0, TimeSpan.FromHours(-4));

        var yesterday = Compile(DatePeriod.Yesterday, now, havana);

        Assert.Equal(new DateTimeOffset(2025, 3, 9, 5, 0, 0, TimeSpan.Zero), Parameter(yesterday, 0));
        Assert.Equal(new DateTimeOffset(2025, 3, 10, 4, 0, 0, TimeSpan.Zero), Parameter(yesterday, 1));
    }

    [Fact]
    public void TodayStartsAtLocalMidnightInOrdinaryZones()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");
        var now = new DateTimeOffset(2025, 6, 1, 3, 0, 0, TimeSpan.FromHours(9));

        // 东京 6 月 1 日 00:00 = 5 月 31 日 15:00Z
        Assert.Equal(new DateTimeOffset(2025, 5, 31, 15, 0, 0, TimeSpan.Zero), Parameter(Compile(DatePeriod.Today, now, tokyo), 0));
    }
}
