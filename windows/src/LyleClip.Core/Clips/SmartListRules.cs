namespace LyleClip.Core.Clips;

public enum DatePeriod
{
    Today,
    Yesterday,
    Last7Days,
    Last30Days,
}

/// <summary>"全部满足"还是"满足任意一条"。</summary>
public enum SmartMatch
{
    All,
    Any,
}

/// <summary>智能列表的单个条件,对应编辑器里的一行。</summary>
public abstract record SmartCondition
{
    // 私有构造:条件的种类是封闭的,SQL 编译与 JSON 读写都按这几种穷举
    private SmartCondition()
    {
    }

    public sealed record CreationDate(DatePeriod Period) : SmartCondition;

    /// <param name="AppId">来源应用的标识,Windows 上是小写的可执行文件名。</param>
    public sealed record SourceApp(string AppId) : SmartCondition;

    public sealed record ContentType(ClipKind Kind) : SmartCondition;

    public sealed record TextContains(string Text) : SmartCondition;

    public sealed record FileExtension(string Extension) : SmartCondition;
}

/// <summary>智能列表规则。没有有效条件时不过滤任何条目。</summary>
public sealed record SmartListRules
{
    public SmartMatch Match { get; init; } = SmartMatch.All;

    public IReadOnlyList<SmartCondition> Conditions { get; init; } = [];

    public bool Equals(SmartListRules? other) =>
        other is not null && Match == other.Match && ListEquality.SequenceEqual(Conditions, other.Conditions);

    public override int GetHashCode() => HashCode.Combine(Match, ListEquality.Hash(Conditions));
}
