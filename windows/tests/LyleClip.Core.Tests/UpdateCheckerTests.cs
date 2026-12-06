using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using LyleClip.Core.Updates;

namespace LyleClip.Core.Tests;

/// <summary>检查器收发的一切由替身传输层接管,测试不碰真实网络。</summary>
public sealed class UpdateCheckerTests
{
    private const string Feed = """
        [{"tag_name":"v1.1.1","draft":false,"prerelease":false,"html_url":"https://github.com/lyleway/lyleclip/releases/tag/v1.1.1"},
         {"tag_name":"windows-v0.1.1","draft":false,"prerelease":true,"html_url":"https://github.com/lyleway/lyleclip/releases/tag/windows-v0.1.1"}]
        """;

    /// <summary>发出请求那一刻的样子;请求对象在发送完成后即被释放,所以当场记录下需要核对的内容。</summary>
    private sealed record SentRequest(HttpMethod Method, Uri? Uri, IReadOnlyList<string> Headers, bool HasContent);

    private sealed class StubHandler(Func<CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        public List<SentRequest> Requests { get; } = [];

        public static StubHandler Answering(HttpStatusCode status, string body = "") =>
            new(_ => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") }));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            var headers = request.Headers.Select(header => $"{header.Key}: {string.Join(", ", header.Value)}").Order(StringComparer.Ordinal).ToList();
            Requests.Add(new SentRequest(request.Method, request.RequestUri, headers, request.Content is not null));
            return respond(cancellation);
        }
    }

    private static async Task<UpdateCheckException> FailureOf(StubHandler handler)
    {
        using var checker = new UpdateChecker("0.1.1", handler);
        return await Assert.ThrowsAsync<UpdateCheckException>(() => checker.LatestReleaseAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ReturnsTheNewestWindowsReleaseOfTheList()
    {
        using var checker = new UpdateChecker("0.1.1", StubHandler.Answering(HttpStatusCode.OK, Feed));

        var release = await checker.LatestReleaseAsync(TestContext.Current.CancellationToken);

        Assert.Equal("0.1.1", release?.Version.Text);
        Assert.Equal(new Uri("https://github.com/lyleway/lyleclip/releases/tag/windows-v0.1.1"), release?.Url);
    }

    [Fact]
    public async Task AListWithoutAWindowsReleaseGivesNull()
    {
        using var checker = new UpdateChecker("0.1.1", StubHandler.Answering(HttpStatusCode.OK, "[]"));
        Assert.Null(await checker.LatestReleaseAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SendsOnePlainGetThatIdentifiesOnlyTheAppAndItsVersion()
    {
        var handler = StubHandler.Answering(HttpStatusCode.OK, "[]");
        using var checker = new UpdateChecker("0.1.1", handler);

        await checker.LatestReleaseAsync(TestContext.Current.CancellationToken);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(UpdateChecker.Endpoint, request.Uri);
        Assert.False(request.HasContent);
        // 请求头恰好是这两个:不带 Cookie、账号、系统语言,也没有别的标识
        Assert.Equal(["Accept: application/vnd.github+json", "User-Agent: LyleClip/0.1.1"], request.Headers);
    }

    [Fact]
    public async Task TheVersionInTheUserAgentFollowsTheRunningApp()
    {
        var handler = StubHandler.Answering(HttpStatusCode.OK, "[]");
        using var checker = new UpdateChecker("12.34.5", handler);

        await checker.LatestReleaseAsync(TestContext.Current.CancellationToken);

        Assert.Contains("User-Agent: LyleClip/12.34.5", Assert.Single(handler.Requests).Headers);
    }

    [Fact]
    public void TheEndpointIsTheProjectsReleaseListOverHttps()
    {
        Assert.Equal("https", UpdateChecker.Endpoint.Scheme);
        Assert.Equal("api.github.com", UpdateChecker.Endpoint.Host);
        Assert.StartsWith("/repos/lyleway/lyleclip/releases", UpdateChecker.Endpoint.AbsolutePath, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData((HttpStatusCode)429)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotModified)]
    [InlineData(HttpStatusCode.NoContent)]
    public async Task AnyAnswerOtherThanOkIsAFailure(HttpStatusCode status)
    {
        var failure = await FailureOf(StubHandler.Answering(status, Feed));

        Assert.Contains(((int)status).ToString(CultureInfo.InvariantCulture), failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"message\": \"API rate limit exceeded\"}")]
    [InlineData("<html>captive portal</html>")]
    public async Task ABodyThatIsNotAReleaseListIsAFailure(string body)
    {
        var failure = await FailureOf(StubHandler.Answering(HttpStatusCode.OK, body));

        Assert.IsAssignableFrom<JsonException>(failure.InnerException);
    }

    [Fact]
    public async Task AnUnreachableServerIsAFailure()
    {
        var failure = await FailureOf(new StubHandler(_ => throw new HttpRequestException("No such host is known.")));

        Assert.IsType<HttpRequestException>(failure.InnerException);
    }

    [Fact]
    public async Task ATimeoutIsAFailureNotACancellation()
    {
        // 超时抛出的取消异常,发生在调用方的令牌没有被取消的时候
        var failure = await FailureOf(new StubHandler(_ => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout.")));

        Assert.IsAssignableFrom<OperationCanceledException>(failure.InnerException);
    }

    [Fact]
    public async Task CancellingTheCallerTokenIsACancellationNotAFailure()
    {
        using var started = new SemaphoreSlim(0);
        var hanging = new StubHandler(async cancellation =>
        {
            started.Release();
            await Task.Delay(Timeout.Infinite, cancellation);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var checker = new UpdateChecker("0.1.1", hanging);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var pending = checker.LatestReleaseAsync(cancel.Token);
        Assert.True(await started.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        await cancel.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task AnUnknownCharsetInTheResponseDoesNotBreakReading()
    {
        // 按文本读取会因为不认识的字符集抛出 InvalidOperationException;检查器按字节读
        var odd = new StubHandler(_ =>
        {
            var content = new ByteArrayContent(Encoding.UTF8.GetBytes(Feed));
            content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/json; charset=bogus-charset");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
        });
        using var checker = new UpdateChecker("0.1.1", odd);

        Assert.Equal("0.1.1", (await checker.LatestReleaseAsync(TestContext.Current.CancellationToken))?.Version.Text);
    }

    [Fact]
    public async Task AResponseBeyondTheSizeLimitIsAFailureEvenWhenItIsValid()
    {
        // 内容本身合法:要是没有大小上限,这里会读出一个 9.9.9 的发布
        var padding = new string('x', 6 * 1024 * 1024);
        var body = $$"""[{"tag_name":"windows-v9.9.9","draft":false,"prerelease":true,"html_url":"https://github.com/lyleway/lyleclip/releases/tag/windows-v9.9.9","body":"{{padding}}"}]""";

        var failure = await FailureOf(StubHandler.Answering(HttpStatusCode.OK, body));

        Assert.IsType<HttpRequestException>(failure.InnerException);
    }
}
