using LyleClip.Core.Clips;
using LyleClip.Core.Storage;

namespace LyleClip.TestKit;

public static class Samples
{
    public static DateTimeOffset Base { get; } = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);

    public static DateTimeOffset At(double seconds) => Base.AddSeconds(seconds);

    public static long[] Ids(IEnumerable<ClipItem> items) => [.. items.Select(item => item.Id)];

    public static string Describe(IReadOnlyDictionary<long, IReadOnlySet<long>> memberships) =>
        string.Join(";", memberships.OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:[{string.Join(",", pair.Value.Order())}]"));

    public static IReadOnlyList<long> Search(ClipStore store, string text) => Ids(store.Items(new ItemQuery { Search = text }));

    public static IReadOnlyList<ClipItem> All(ClipStore store) => store.Items(new ItemQuery());

    public static IReadOnlyList<ClipItem> InList(ClipStore store, ClipList list) => store.Items(new ItemQuery { Scope = ListScope.Of(list) });
}
