using System.Text;
using System.Text.Json;
using LyleClip.Core.Updates;

namespace LyleClip.Core.Tests;

public sealed class ReleaseFeedTests
{
    /// <summary>macOS 版发布的标签前缀;Windows 版的前缀由产品代码提供,这里再写一份是为了验证两个平台互不串台。</summary>
    private const string MacTagPrefix = "v";

    /// <summary>GitHub 的字段名是小写加下划线(tag_name、html_url),条目按这个规则写成 JSON。</summary>
    private static readonly JsonSerializerOptions GitHubNaming = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static string Page(string tag) => $"https://github.com/lyleway/lyleclip/releases/tag/{tag}";

    /// <summary>GitHub 发布列表里一个条目的形状:除了被解析的四个字段,还带着解析不关心的其余字段。</summary>
    private sealed record FeedEntry(int Id, string TagName, string Name, bool Draft, bool Prerelease, string HtmlUrl, FeedAsset[] Assets, string Body);

    private sealed record FeedAsset(string Name, int Size);

    private static FeedEntry Entry(string tag, bool draft = false, bool prerelease = false, string? url = null) =>
        new(1, tag, tag, draft, prerelease, url ?? Page(tag), [new FeedAsset("LyleClip.zip", 1)], "notes");

    private static byte[] Feed(params FeedEntry[] entries) => JsonSerializer.SerializeToUtf8Bytes(entries, GitHubNaming);

    private static ReleaseInfo? WindowsLatest(params FeedEntry[] entries) =>
        ReleaseFeed.Latest(Feed(entries), ReleaseFeed.WindowsTagPrefix, includesPrereleases: true);

    private static ReleaseInfo? MacLatest(params FeedEntry[] entries) =>
        ReleaseFeed.Latest(Feed(entries), MacTagPrefix, includesPrereleases: false);

    private static ReleaseInfo? Latest(string json, string prefix = ReleaseFeed.WindowsTagPrefix) =>
        ReleaseFeed.Latest(Encoding.UTF8.GetBytes(json), prefix, includesPrereleases: true);

    [Fact]
    public void TheHighestVersionWinsNotTheFirstOrTheNewestInTheList()
    {
        var latest = WindowsLatest(Entry("windows-v0.1.1"), Entry("windows-v0.2.0"), Entry("windows-v0.1.9"), Entry("windows-v0.10.0"), Entry("windows-v0.9.0"));
        Assert.Equal("0.10.0", latest?.Version.Text);
        Assert.Equal(new Uri(Page("windows-v0.10.0")), latest?.Url);
    }

    [Fact]
    public void EachPlatformOnlySeesItsOwnTags()
    {
        var entries = new[] { Entry("v1.1.1"), Entry("windows-v0.1.1", prerelease: true), Entry("v1.1"), Entry("windows-v0.1.0", prerelease: true) };
        Assert.Equal("1.1.1", MacLatest(entries)?.Version.Text);
        Assert.Equal("0.1.1", WindowsLatest(entries)?.Version.Text);
    }

    [Fact]
    public void ADraftIsNeverOffered()
    {
        Assert.Equal("0.1.0", WindowsLatest(Entry("windows-v0.9.0", draft: true), Entry("windows-v0.1.0"))?.Version.Text);
        Assert.Null(WindowsLatest(Entry("windows-v0.9.0", draft: true)));
    }

    [Fact]
    public void PrereleasesCountOnlyWhenTheCallerAsksForThem()
    {
        var entries = new[] { Entry("windows-v0.2.0", prerelease: true), Entry("windows-v0.1.0") };
        Assert.Equal("0.2.0", ReleaseFeed.Latest(Feed(entries), ReleaseFeed.WindowsTagPrefix, includesPrereleases: true)?.Version.Text);
        Assert.Equal("0.1.0", ReleaseFeed.Latest(Feed(entries), ReleaseFeed.WindowsTagPrefix, includesPrereleases: false)?.Version.Text);
    }

    [Fact]
    public void NoMatchingReleaseGivesNull()
    {
        Assert.Null(WindowsLatest());
        Assert.Null(WindowsLatest(Entry("v1.1.1")));
    }

    [Theory]
    [InlineData("windows-v")]
    [InlineData("windows-vbeta")]
    [InlineData("windows-v1.2-beta")]
    [InlineData("windows-v1..2")]
    [InlineData("windows-1.2")]
    [InlineData("Windows-v1.2")]
    [InlineData("xwindows-v1.2")]
    public void TagsThatAreNotPlainVersionsAreIgnored(string tag) =>
        Assert.Equal("0.1.0", WindowsLatest(Entry(tag), Entry("windows-v0.1.0"))?.Version.Text);

    [Theory]
    [InlineData("http://github.com/lyleway/lyleclip/releases/tag/windows-v9.0")]
    [InlineData("https://evil.example/lyleway/lyleclip/releases/tag/windows-v9.0")]
    [InlineData("https://github.com.evil.example/releases/tag/windows-v9.0")]
    [InlineData("https://github.com@evil.example/releases/tag/windows-v9.0")]
    [InlineData("file:///etc/hosts")]
    [InlineData("javascript:alert(1)")]
    [InlineData("calc.exe")]
    [InlineData("")]
    public void AReleaseWhoseLinkIsNotAGitHubHttpsPageIsIgnored(string link) =>
        Assert.Equal("0.1.0", WindowsLatest(Entry("windows-v9.0", url: link), Entry("windows-v0.1.0"))?.Version.Text);

    [Fact]
    public void ABrokenEntryOnlyLosesItself()
    {
        var latest = Latest("""
            [
              42,
              "text",
              null,
              [],
              {"tag_name": 7, "draft": false, "prerelease": false, "html_url": "https://github.com/a/b"},
              {"tag_name": "windows-v9.0", "draft": "no", "prerelease": false, "html_url": "https://github.com/a/b"},
              {"tag_name": "windows-v9.1", "draft": false, "html_url": "https://github.com/a/b"},
              {"tag_name": "windows-v9.2", "draft": false, "prerelease": false},
              {"tag_name": "windows-v9.3", "draft": false, "prerelease": false, "html_url": 5},
              {"tag_name": "windows-v0.1.1", "draft": false, "prerelease": true, "html_url": "https://github.com/lyleway/lyleclip/releases/tag/windows-v0.1.1"}
            ]
            """);
        Assert.Equal("0.1.1", latest?.Version.Text);
    }

    [Fact]
    public void TheFieldsOfARealGitHubResponseAreEnough()
    {
        // 真实响应里条目的其余字段(作者、资源列表、更新说明、各种链接)一概不读
        var latest = Latest("""
            [{"url":"https://api.github.com/repos/lyleway/lyleclip/releases/1","html_url":"https://github.com/lyleway/lyleclip/releases/tag/windows-v0.1.1","id":1,
              "author":{"login":"someone","id":2,"type":"User"},"tag_name":"windows-v0.1.1","target_commitish":"main","name":"LyleClip for Windows 0.1.1",
              "draft":false,"immutable":false,"prerelease":true,"created_at":"2026-12-01T00:00:00Z","published_at":"2026-12-01T00:00:00Z",
              "assets":[{"name":"LyleClip-0.1.1-x64.zip","size":123,"download_count":4}],"body":"## Fixed\n- ünïcode 中文 \ud83d\ude00"}]
            """);
        Assert.Equal("0.1.1", latest?.Version.Text);
        Assert.Equal(new Uri("https://github.com/lyleway/lyleclip/releases/tag/windows-v0.1.1"), latest?.Url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("{\"message\": \"API rate limit exceeded\"}")]
    [InlineData("[{\"tag_name\": ")]
    public void ABodyThatIsNotAListCannotBeRead(string body) => Assert.ThrowsAny<JsonException>(() => Latest(body));

    [Fact]
    public void AnEmptyListIsReadableAndSimplyHasNothing() => Assert.Null(Latest("[]"));
}
