using LyleClip.Core.Clips;

namespace LyleClip.Core.Storage;

/// <summary>作用于 <c>clips</c> 表的 WHERE 片段及其参数。</summary>
internal readonly struct SqlPredicate(string clause, SqlValue[] parameters)
{
    public string Clause { get; } = clause;

    public SqlValue[] Parameters { get; } = parameters;
}

/// <summary>把智能列表规则编译成 SQL,让过滤在 SQLite 内完成,而不是把全表读进内存。</summary>
internal static class SmartListPredicate
{
    /// <summary>没有有效条件时返回 null,表示不过滤。</summary>
    public static SqlPredicate? Compile(SmartListRules rules, DateTimeOffset now, TimeZoneInfo zone)
    {
        var parts = rules.Conditions.Select(condition => Compile(condition, now, zone)).OfType<SqlPredicate>().ToArray();
        if (parts.Length == 0) return null;

        var joiner = rules.Match == SmartMatch.All ? " AND " : " OR ";
        var clause = "(" + string.Join(joiner, parts.Select(part => $"({part.Clause})")) + ")";
        return new SqlPredicate(clause, parts.SelectMany(part => part.Parameters).ToArray());
    }

    private static SqlPredicate? Compile(SmartCondition condition, DateTimeOffset now, TimeZoneInfo zone) => condition switch
    {
        SmartCondition.CreationDate date => DatePredicate(date.Period, now, zone),
        SmartCondition.SourceApp source => new SqlPredicate("source_bundle_id = ?", [SqlValue.Text(source.AppId)]),
        SmartCondition.ContentType content => new SqlPredicate("kind = ?", [SqlValue.Text(content.Kind.RawValue())]),
        SmartCondition.TextContains text => TextPredicate(text.Text),
        SmartCondition.FileExtension extension => FileExtensionPredicate(extension.Extension),
        _ => throw new ArgumentOutOfRangeException(nameof(condition)),
    };

    private static SqlPredicate? TextPredicate(string text)
    {
        var needle = text.ToLowerInvariant();
        return needle.Length == 0 ? null : new SqlPredicate("instr(search_text, ?) > 0", [SqlValue.Text(needle)]);
    }

    private static SqlPredicate DatePredicate(DatePeriod period, DateTimeOffset now, TimeZoneInfo zone)
    {
        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        var startOfToday = StartOfDay(today, zone);
        return period switch
        {
            DatePeriod.Today => new SqlPredicate("date >= ?", [SqlValue.From(startOfToday)]),
            DatePeriod.Yesterday => new SqlPredicate(
                "date >= ? AND date < ?", [SqlValue.From(StartOfDay(today.AddDays(-1), zone)), SqlValue.From(startOfToday)]),
            DatePeriod.Last7Days => new SqlPredicate("date >= ?", [SqlValue.From(now.AddDays(-7))]),
            DatePeriod.Last30Days => new SqlPredicate("date >= ?", [SqlValue.From(now.AddDays(-30))]),
            _ => throw new ArgumentOutOfRangeException(nameof(period)),
        };
    }

    /// <summary>
    /// 某天在 <paramref name="zone"/> 的起点。个别时区在 0 点切换夏令时:0 点不存在就取这一天第一个存在的时刻,
    /// 0 点出现两次就取第一次,避免直接换算时抛异常或偏差一小时。
    /// </summary>
    private static DateTimeOffset StartOfDay(DateTime date, TimeZoneInfo zone)
    {
        var start = date.Date;
        while (zone.IsInvalidTime(start)) start = start.AddMinutes(30);
        var offset = zone.IsAmbiguousTime(start) ? zone.GetAmbiguousTimeOffsets(start).Max() : zone.GetUtcOffset(start);
        return new DateTimeOffset(start, offset);
    }

    /// <summary>
    /// 文件条目的 content 是换行分隔的路径列表,扩展名要匹配其中任意一行的结尾。
    /// SQLite 的 LIKE 对 ASCII 默认不区分大小写,正好满足扩展名匹配。
    /// </summary>
    private static SqlPredicate? FileExtensionPredicate(string extension)
    {
        var normalized = extension.Trim('.', ' ');
        if (normalized.Length == 0) return null;
        var escaped = normalized.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        return new SqlPredicate(
            "kind = 'file' AND (content LIKE ? ESCAPE '\\' OR content LIKE ? ESCAPE '\\')",
            [SqlValue.Text($"%.{escaped}"), SqlValue.Text($"%.{escaped}\n%")]);
    }
}
