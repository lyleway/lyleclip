using LyleClip.Core.Clips;

namespace LyleClip.Core.Tests;

public sealed class SmartListRulesJsonTests
{
    private static SmartListRules Rules(SmartMatch match, params SmartCondition[] conditions) =>
        new() { Match = match, Conditions = conditions };

    [Fact]
    public void EveryConditionKindRoundTrips()
    {
        var rules = Rules(
            SmartMatch.Any,
            new SmartCondition.CreationDate(DatePeriod.Today),
            new SmartCondition.CreationDate(DatePeriod.Yesterday),
            new SmartCondition.CreationDate(DatePeriod.Last7Days),
            new SmartCondition.CreationDate(DatePeriod.Last30Days),
            new SmartCondition.SourceApp("chrome.exe"),
            new SmartCondition.ContentType(ClipKind.Image),
            new SmartCondition.TextContains("a \"quoted\" / slash \\ back\nnew\tline 中文 😀"),
            new SmartCondition.FileExtension("pdf"));

        Assert.Equal(rules, SmartListRulesJson.Decode(SmartListRulesJson.Encode(rules)));
    }

    [Fact]
    public void EncodingIsStableAndSortedLikeTheMacOsFormat()
    {
        var rules = Rules(SmartMatch.All, new SmartCondition.ContentType(ClipKind.Link), new SmartCondition.TextContains("x"));

        Assert.Equal(
            """{"conditions":[{"contentType":{"_0":"link"}},{"textContains":{"_0":"x"}}],"match":"all"}""",
            SmartListRulesJson.Encode(rules));
    }

    [Fact]
    public void EmptyRulesEncodeToAnEmptyConditionList() =>
        Assert.Equal("""{"conditions":[],"match":"all"}""", SmartListRulesJson.Encode(new SmartListRules()));

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"match":"all"}""")]
    [InlineData("""{"conditions":[]}""")]
    [InlineData("""{"conditions":[],"match":"most"}""")]
    [InlineData("""{"conditions":[],"match":1}""")]
    [InlineData("""{"conditions":{},"match":"all"}""")]
    [InlineData("""{"conditions":[1],"match":"all"}""")]
    [InlineData("""{"conditions":[{}],"match":"all"}""")]
    [InlineData("""{"conditions":[{"unknownKind":{"_0":"x"}}],"match":"all"}""")]
    [InlineData("""{"conditions":[{"contentType":{"_0":"video"}}],"match":"all"}""")]
    [InlineData("""{"conditions":[{"creationDate":{"_0":"lastYear"}}],"match":"all"}""")]
    [InlineData("""{"conditions":[{"textContains":{"_0":1}}],"match":"all"}""")]
    [InlineData("""{"conditions":[{"textContains":"x"}],"match":"all"}""")]
    [InlineData("""{"conditions":[{"textContains":{"_0":"x"},"fileExtension":{"_0":"y"}}],"match":"all"}""")]
    public void MalformedRulesAreRejectedAsAWhole(string json) => Assert.Null(SmartListRulesJson.Decode(json));

    [Fact]
    public void UnknownExtraKeysAtTheTopLevelAreIgnored()
    {
        var decoded = SmartListRulesJson.Decode("""{"conditions":[],"match":"any","futureField":true}""");

        Assert.Equal(new SmartListRules { Match = SmartMatch.Any }, decoded);
    }

    [Fact]
    public void RulesWithTheSameConditionsAreEqualAndShareAHashCode()
    {
        var first = Rules(SmartMatch.All, new SmartCondition.TextContains("a"), new SmartCondition.ContentType(ClipKind.Code));
        var second = Rules(SmartMatch.All, new SmartCondition.TextContains("a"), new SmartCondition.ContentType(ClipKind.Code));
        var reordered = Rules(SmartMatch.All, new SmartCondition.ContentType(ClipKind.Code), new SmartCondition.TextContains("a"));

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, reordered);
        Assert.NotEqual(first, Rules(SmartMatch.Any, first.Conditions.ToArray()));
    }
}
