using System.Globalization;
using System.Text.Json;
using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

/// <summary>
/// 与 macOS 版的互通:同一份向量文件(interop/)由 macOS 版的真实实现生成,
/// 这里证明 Windows 版对每个输入给出完全相同的结果,两端的数据库与备份才能互相读写。
/// </summary>
public sealed class InteropVectorTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record ContentVectors(
        IReadOnlyList<ClassificationVector> Classification,
        IReadOnlyList<LinkVector> Link,
        IReadOnlyList<HashVector> Hash,
        IReadOnlyList<ColorVector> Color);

    private sealed record ClassificationVector(string Text, string Kind);

    private sealed record LinkVector(string Text, bool IsLink);

    private sealed record HashVector(string Kind, string Content, string Hash);

    private sealed record ColorVector(string Text, double[]? Rgba);

    private sealed record RulesVector(string Name, string Json);

    private static T Load<T>(string file) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Interop", file)), JsonOptions)!;

    // 逐条列出全部偏差,而不是只报第一条:一次就能看清是哪一类输入出了问题
    private static void AssertNoDeviations(List<string> deviations) =>
        Assert.True(deviations.Count == 0, Environment.NewLine + string.Join(Environment.NewLine, deviations));

    private static string Show(string text) => JsonSerializer.Serialize(text.Length > 80 ? text[..80] + "…" : text);

    [Fact]
    public void ClassificationMatchesTheMacOsImplementation()
    {
        var vectors = Load<ContentVectors>("content-vectors.json").Classification;
        Assert.True(vectors.Count > 100);
        var deviations = vectors
            .Select(vector => (vector, actual: ContentClassifier.Classify(vector.Text).RawValue()))
            .Where(result => result.actual != result.vector.Kind)
            .Select(result => $"{Show(result.vector.Text)}: macOS={result.vector.Kind}, Windows={result.actual}")
            .ToList();
        AssertNoDeviations(deviations);
    }

    [Fact]
    public void LinkDetectionMatchesTheMacOsImplementation()
    {
        var vectors = Load<ContentVectors>("content-vectors.json").Link;
        Assert.True(vectors.Count > 500);
        var deviations = vectors
            .Select(vector => (vector, actual: ContentClassifier.IsLink(vector.Text)))
            .Where(result => result.actual != result.vector.IsLink)
            .Select(result => $"{Show(result.vector.Text)}: macOS={result.vector.IsLink}, Windows={result.actual}")
            .ToList();
        AssertNoDeviations(deviations);
    }

    [Fact]
    public void IdentityHashesMatchTheMacOsImplementation()
    {
        var vectors = Load<ContentVectors>("content-vectors.json").Hash;
        Assert.True(vectors.Count > 100);
        var deviations = vectors
            .Select(vector => (vector, actual: ClipBuilder.Hash(ClipKindNames.Parse(vector.Kind)!.Value, vector.Content)))
            .Where(result => result.actual != result.vector.Hash)
            .Select(result => $"{result.vector.Kind} {Show(result.vector.Content)}: macOS={result.vector.Hash}, Windows={result.actual}")
            .ToList();
        AssertNoDeviations(deviations);
    }

    [Fact]
    public void ColorParsingMatchesTheMacOsImplementation()
    {
        var vectors = Load<ContentVectors>("content-vectors.json").Color;
        Assert.True(vectors.Count > 30);
        var deviations = vectors
            .Select(vector => (vector, actual: ColorParser.Parse(vector.Text)))
            .Where(result => !SameColor(result.vector.Rgba, result.actual))
            .Select(result => $"{Show(result.vector.Text)}: macOS=[{string.Join(',', (result.vector.Rgba ?? []).Select(v => v.ToString("R", CultureInfo.InvariantCulture)))}], Windows={result.actual}")
            .ToList();
        AssertNoDeviations(deviations);
    }

    /// <summary>规则 JSON 的转义细节(斜杠、控制字符、非 ASCII)必须与 Swift 的编码器逐字节一致,备份里的智能列表才能互通。</summary>
    [Fact]
    public void SmartListRulesJsonMatchesTheMacOsEncoderByteForByte()
    {
        var vectors = Load<IReadOnlyList<RulesVector>>("smart-list-rules.json");
        Assert.True(vectors.Count >= 7);
        foreach (var vector in vectors)
        {
            var decoded = SmartListRulesJson.Decode(vector.Json);
            Assert.NotNull(decoded);
            Assert.Equal(vector.Json, SmartListRulesJson.Encode(decoded));
        }
    }

    private static bool SameColor(double[]? expected, RgbaColor? actual)
    {
        if (expected is null || actual is null) return expected is null && actual is null;
        var color = actual.Value;
        return expected.SequenceEqual([color.Red, color.Green, color.Blue, color.Alpha]);
    }
}
