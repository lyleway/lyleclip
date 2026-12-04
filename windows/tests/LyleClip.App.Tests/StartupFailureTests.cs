namespace LyleClip.App.Tests;

/// <summary>启动出错时程序必须告知用户并退出,不能留下一个没有界面、占着单实例名的进程。</summary>
public class StartupFailureTests
{
    public static TheoryData<Exception> Failures => new()
    {
        new IOException("The disk is full"),
        new UnauthorizedAccessException("The data folder is read-only"),
        new DllNotFoundException("A native library is missing"),
        new InvalidOperationException("A window could not be created"),
    };

    [Theory]
    [MemberData(nameof(Failures))]
    public void AnyErrorWhileStartingIsReportedAndEndsTheStartup(Exception failure)
    {
        var reported = 0;

        var host = Program.StartHost(() => throw failure, () => reported++);

        Assert.Null(host);
        Assert.Equal(1, reported);
    }
}
