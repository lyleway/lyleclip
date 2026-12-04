using LyleClip.Core.Clips;
using LyleClip.Core.Storage;

namespace LyleClip.Core.Tests;

/// <summary>搜索性能基准:数据量按"重度用户一年的历史"设定,实测数据输出到测试日志供记录。</summary>
public sealed class SearchBenchmarkTests : IDisposable
{
    private const int RowCount = 50_000;

    private static readonly string[] Words =
        ["swift", "clipboard", "panel", "项目", "会议", "invoice", "report", "design", "token", "buffer", "render", "测试"];

    private readonly TestWorkspace _space = new();

    public void Dispose() => _space.Dispose();

    /// <summary>确定性伪随机,保证每次运行数据一致。</summary>
    private sealed class LinearCongruential(ulong seed)
    {
        private ulong _state = seed;

        public int Next(int bound)
        {
            _state = unchecked(_state * 6_364_136_223_846_793_005UL + 1_442_695_040_888_963_407UL);
            return (int)((_state >> 33) % (ulong)bound);
        }
    }

    private ClipStore PopulatedStore()
    {
        var store = _space.Store();
        var generator = new LinearCongruential(42);
        store.Batch(() =>
        {
            for (var row = 0; row < RowCount; row++)
            {
                var length = 20 + generator.Next(60);
                var body = string.Join(' ', Enumerable.Range(0, length).Select(_ => Words[generator.Next(Words.Length)]));
                store.Save(Make.Draft($"{body} #{row}", ClipKind.Text, date: Samples.At(row)));
            }
        });
        return store;
    }

    [Fact]
    public void SearchAndListingStayFastOnLargeHistory()
    {
        var store = PopulatedStore();
        Assert.Equal(RowCount, store.Count(new ItemQuery()));

        var listing = CpuTime.Of(() => store.Items(new ItemQuery())) * 1_000;
        var rareTerm = CpuTime.Of(() => store.Items(new ItemQuery { Search = "#49999" })) * 1_000;
        var commonTerm = CpuTime.Of(() => store.Items(new ItemQuery { Search = "swift" })) * 1_000;
        var twoTerms = CpuTime.Of(() => store.Items(new ItemQuery { Search = "swift 会议" })) * 1_000;
        TestContext.Current.SendDiagnosticMessage(FormattableString.Invariant(
            $"BENCH rows={RowCount} listing300={listing:F1}ms rare={rareTerm:F1}ms common={commonTerm:F1}ms twoTerms={twoTerms:F1}ms"));

        // 按 CPU 时间计量,机器负载造成的等待不算在内;阈值再留足余量,只拦截数量级级别的退化
        Assert.True(listing < 100, $"listing {listing} ms");
        Assert.True(rareTerm < 500, $"rare term {rareTerm} ms");
        Assert.True(commonTerm < 500, $"common term {commonTerm} ms");
        Assert.True(twoTerms < 500, $"two terms {twoTerms} ms");
        Assert.Single(store.Items(new ItemQuery { Search = "#49999" }));
    }
}
