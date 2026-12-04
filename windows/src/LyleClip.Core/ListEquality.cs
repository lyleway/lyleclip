namespace LyleClip.Core;

/// <summary>记录类型里的列表按元素比较:默认的记录相等只比较列表引用,同样内容的两份会被当成不同。</summary>
internal static class ListEquality
{
    public static bool SequenceEqual<T>(IReadOnlyList<T> left, IReadOnlyList<T> right) => left.SequenceEqual(right);

    public static int Hash<T>(IReadOnlyList<T> items)
    {
        var hash = new HashCode();
        foreach (var item in items) hash.Add(item);
        return hash.ToHashCode();
    }
}
