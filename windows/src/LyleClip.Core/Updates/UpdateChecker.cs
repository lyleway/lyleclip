using System.Net;
using System.Text.Json;

namespace LyleClip.Core.Updates;

/// <summary>读不到发布列表:没联网、超时、被限流、返回的不是列表。调用方一律安静地处理。</summary>
public sealed class UpdateCheckException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// 向 GitHub 问最新的发布:应用里唯一的联网代码,由 NetworkAccessTests 守着这一点。
/// 请求只带应用名与版本号,不带 Cookie、账号、设备或剪贴板的任何信息。
/// </summary>
public sealed class UpdateChecker : IDisposable
{
    /// <summary>一页 20 条足够覆盖最近的发布:两个平台的发布混在一起,但不会有一个平台连发 20 个版本而把另一个的挤出这一页。</summary>
    public static readonly Uri Endpoint = new("https://api.github.com/repos/lyleway/lyleclip/releases?per_page=20");

    /// <summary>20 条发布连同更新说明也不过几十 KB;上限是防着网络中途塞来没有尽头的内容。</summary>
    private const long MaxResponseBytes = 5 * 1024 * 1024;

    private readonly Lazy<HttpClient> _client;

    /// <param name="appVersion">写进 User-Agent 的版本号:GitHub 要求每个请求都带标识。</param>
    /// <param name="handler">测试用来替换传输层;正式使用不传,走系统代理设置,并且不收发 Cookie。</param>
    public UpdateChecker(string appVersion, HttpMessageHandler? handler = null) =>
        // 到第一次检查才创建:启动时用不上它,而创建 HttpClient 与它的传输层要加载一大批类型,不该花在启动的路径上
        _client = new Lazy<HttpClient>(() => CreateClient(appVersion, handler));

    /// <summary>最新的 Windows 版发布;发布列表里没有时为 null。读不到列表抛出 <see cref="UpdateCheckException"/>。</summary>
    public async Task<ReleaseInfo?> LatestReleaseAsync(CancellationToken cancellation)
    {
        try
        {
            using var response = await _client.Value.GetAsync(Endpoint, cancellation);
            if (response.StatusCode != HttpStatusCode.OK) throw new UpdateCheckException($"GitHub answered {(int)response.StatusCode}.");
            // 按字节读:响应声明了不认识的字符集时,按文本读取会抛出 InvalidOperationException;JSON 本身就是 UTF-8
            var body = await response.Content.ReadAsByteArrayAsync(cancellation);
            return ReleaseFeed.Latest(body, ReleaseFeed.WindowsTagPrefix, includesPrereleases: true);
        }
        // 超时抛出的取消异常自带的令牌是已取消的,不能靠它判断;只有调用方自己的令牌取消了才是真的被取消
        catch (Exception error) when (error is HttpRequestException or JsonException || (error is OperationCanceledException && !cancellation.IsCancellationRequested))
        {
            throw new UpdateCheckException($"Reading the release list failed ({error.GetType().Name}: {error.Message}).", error);
        }
    }

    public void Dispose()
    {
        if (_client.IsValueCreated) _client.Value.Dispose();
    }

    private static HttpClient CreateClient(string appVersion, HttpMessageHandler? handler)
    {
        var client = handler is null ? new HttpClient(new SocketsHttpHandler { UseCookies = false }) : new HttpClient(handler, disposeHandler: false);
        client.Timeout = TimeSpan.FromSeconds(20);
        client.MaxResponseContentBufferSize = MaxResponseBytes;
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"LyleClip/{appVersion}");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return client;
    }
}
