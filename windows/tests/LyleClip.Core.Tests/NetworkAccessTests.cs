using System.Text.RegularExpressions;

namespace LyleClip.Core.Tests;

/// <summary>
/// README 的隐私承诺是"唯一的网络请求,是每天一次向 GitHub 问有没有新版本":联网代码只准出现在检查器这一个文件里。
/// 以后任何功能想联网,先要在这里被拦下来,再决定要不要改承诺。
/// </summary>
public sealed partial class NetworkAccessTests
{
    private const string UpdateCheckerFile = "LyleClip.Core/Updates/UpdateChecker.cs";

    /// <summary>能把数据送出本机的接口:HTTP、套接字、邮件、内嵌网页,以及绕开 .NET 直接调用的系统联网接口。</summary>
    [GeneratedRegex(@"System\.Net\.(Http|Sockets|WebSockets|Mail|Security|Quic)|\b(HttpClient|HttpWebRequest|WebRequest|WebClient|TcpClient|TcpListener|UdpClient|Socket|SslStream|SmtpClient)\b|WebBrowser|WebView|WinHttp|WinINet|Internet(Open|Connect)|WSAStartup|ws2_32|getaddrinfo", RegexOptions.IgnoreCase)]
    private static partial Regex NetworkSurface();

    private static readonly string[] SourcePatterns = ["*.cs", "*.xaml", "NativeMethods.txt"];

    /// <summary>应用的全部源代码与原生接口清单,路径相对于 src 目录。测试在解决方案目录之外运行时找不到它们,直接失败而不是静默通过。</summary>
    private static List<(string Path, string Text)> Sources()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "LyleClip.slnx"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var source = Path.Combine(directory.FullName, "src");
        return
        [
            .. SourcePatterns
                .SelectMany(pattern => Directory.EnumerateFiles(source, pattern, SearchOption.AllDirectories))
                .Where(path => !IsBuildOutput(Path.GetRelativePath(source, path)))
                .Select(path => (Path.GetRelativePath(source, path).Replace('\\', '/'), File.ReadAllText(path))),
        ];
    }

    private static bool IsBuildOutput(string relativePath) =>
        relativePath.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin");

    [Fact]
    public void OnlyTheUpdateCheckerTouchesTheNetwork()
    {
        var offenders = Sources()
            .Where(source => source.Path != UpdateCheckerFile && NetworkSurface().IsMatch(source.Text))
            .Select(source => $"{source.Path}: {NetworkSurface().Match(source.Text).Value}")
            .ToList();

        Assert.True(offenders.Count == 0, $"Networking code outside {UpdateCheckerFile}:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Fact]
    public void TheGuardSeesTheWholeSourceTreeAndRecognisesTheCheckerItGuards()
    {
        var sources = Sources();

        // 守卫形同虚设的两种情形:没扫到文件,或识别规则过时、连检查器自己都认不出来
        Assert.True(sources.Count > 50, $"Only {sources.Count} source files were scanned");
        var checker = Assert.Single(sources, source => source.Path == UpdateCheckerFile);
        Assert.Matches(NetworkSurface(), checker.Text);
    }

    [Fact]
    public void TheCheckerIsTheOnlyPlaceThatNamesTheServer() =>
        Assert.Equal([UpdateCheckerFile], Sources().Where(source => source.Text.Contains("api.github.com", StringComparison.Ordinal)).Select(source => source.Path));
}
