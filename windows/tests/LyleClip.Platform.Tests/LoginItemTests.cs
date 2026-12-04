using LyleClip.Platform.Shell;
using Microsoft.Win32;

namespace LyleClip.Platform.Tests;

/// <summary>读写的是当前用户真实的注册表,所以每个测试用独一无二的名称,并且无论成败都清理掉。</summary>
public sealed class LoginItemTests : IDisposable
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovalKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string Command = "\"C:\\Program Files\\LyleClip Test\\app.exe\"";

    private readonly string _name = $"LyleClipTest-{Guid.NewGuid():N}";

    public void Dispose()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        run?.DeleteValue(_name, throwOnMissingValue: false);
        using var approval = Registry.CurrentUser.OpenSubKey(ApprovalKey, writable: true);
        approval?.DeleteValue(_name, throwOnMissingValue: false);
    }

    private string? RunValue()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        return run?.GetValue(_name) as string;
    }

    private void SetApproval(byte first)
    {
        using var approval = Registry.CurrentUser.CreateSubKey(ApprovalKey);
        approval.SetValue(_name, new byte[] { first, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);
    }

    [Fact]
    public void EnablingRegistersTheCommandAndDisablingRemovesIt()
    {
        var item = new LoginItem(_name, Command);
        Assert.False(item.IsEnabled);

        Assert.True(item.TrySetEnabled(true));
        Assert.True(item.IsEnabled);
        Assert.Equal(Command, RunValue());

        Assert.True(item.TrySetEnabled(false));
        Assert.False(item.IsEnabled);
        Assert.Null(RunValue());
    }

    [Fact]
    public void DisablingWhenNothingIsRegisteredIsNotAnError()
    {
        Assert.True(new LoginItem(_name, Command).TrySetEnabled(false));
    }

    [Fact]
    public void AnEntryPointingElsewhereMeansTheProgramWillNotStart()
    {
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey)) run.SetValue(_name, "\"D:\\old location\\app.exe\"");

        Assert.False(new LoginItem(_name, Command).IsEnabled);
    }

    [Fact]
    public void DisabledInTaskManagerCountsAsOffUntilEnabledAgain()
    {
        var item = new LoginItem(_name, Command);
        Assert.True(item.TrySetEnabled(true));
        SetApproval(3);
        Assert.False(item.IsEnabled);

        Assert.True(item.TrySetEnabled(true));

        Assert.True(item.IsEnabled);
    }

    [Fact]
    public void ApprovedInTaskManagerStaysOn()
    {
        var item = new LoginItem(_name, Command);
        Assert.True(item.TrySetEnabled(true));
        SetApproval(2);

        Assert.True(item.IsEnabled);
    }

    [Fact]
    public void TheCommandIsComparedIgnoringCase()
    {
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey)) run.SetValue(_name, Command.ToUpperInvariant());

        Assert.True(new LoginItem(_name, Command).IsEnabled);
    }
}
