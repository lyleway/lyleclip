using System.Security;
using LyleClip.Core;
using Microsoft.Win32;

namespace LyleClip.Platform.Shell;

/// <summary>开机自启:写当前用户的"启动"注册表项,不需要管理员权限,也不改系统范围的任何设置。</summary>
/// <param name="valueName">启动项的名称。</param>
/// <param name="command">登录时执行的命令行。</param>
public sealed class LoginItem(string valueName, string command)
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>"任务管理器 → 启动应用"里用户的开关记录在这里。</summary>
    private const string ApprovalKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>登录时启动当前这个程序。</summary>
    public static LoginItem ForThisApp() => new("LyleClip", $"\"{Environment.ProcessPath}\"");

    /// <summary>登录时会启动的正是当前这个程序:启动项指向别处(程序被移动过),或被用户在任务管理器里禁用,都算未启用。</summary>
    public bool IsEnabled => IsRegisteredForThisProgram && !IsDisabledByUser;

    /// <summary>失败(注册表被策略锁定等)返回 false,界面据此还原开关。</summary>
    public bool TrySetEnabled(bool enabled)
    {
        try
        {
            if (enabled) Enable();
            else Disable();
            return true;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            Log.Error("Changing the launch-at-login setting failed", error);
            return false;
        }
    }

    private bool IsRegisteredForThisProgram
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(key?.GetValue(valueName) as string, command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>该值首字节为奇数表示禁用,偶数表示启用。</summary>
    private bool IsDisabledByUser
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(ApprovalKey);
            return key?.GetValue(valueName) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;
        }
    }

    private void Enable()
    {
        using (var run = Registry.CurrentUser.CreateSubKey(RunKey)) run.SetValue(valueName, command);
        // 用户曾在任务管理器里禁用过:去掉那条记录,否则写了启动项也不会生效
        using var approval = Registry.CurrentUser.OpenSubKey(ApprovalKey, writable: true);
        approval?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    private void Disable()
    {
        using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        run?.DeleteValue(valueName, throwOnMissingValue: false);
    }
}
