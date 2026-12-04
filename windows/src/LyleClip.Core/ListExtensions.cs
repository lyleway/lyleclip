namespace LyleClip.Core;

internal static class ListExtensions
{
    /// <summary>查询结果里的第一项;值类型没有 null,用可空类型表示"没有"。</summary>
    public static T? FirstOrNull<T>(this IReadOnlyList<T> list)
        where T : struct => list.Count > 0 ? list[0] : null;
}
