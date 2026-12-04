using System.Collections.Concurrent;
using System.Diagnostics;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;

namespace LyleClip.Platform;

/// <summary>应用在界面上的身份:忽略规则按小写的可执行文件名匹配,界面显示文件说明里的友好名称。</summary>
public sealed record AppIdentity(string Id, string Name);

/// <summary>由窗口查它所属的应用与权限级别。</summary>
internal static class WindowOwner
{
    private const int MaxPath = 1024;

    /// <summary>读文件版本信息要访问磁盘,同一个程序只查一次。</summary>
    private static readonly ConcurrentDictionary<string, AppIdentity> Identities = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Lazy<bool> SelfIsElevated = new(() => IsElevated(PInvoke.GetCurrentProcessId()));

    public static uint ProcessId(HWND window)
    {
        uint processId = 0;
        unsafe
        {
            _ = PInvoke.GetWindowThreadProcessId(window, &processId);
        }
        return processId;
    }

    /// <summary>窗口所属应用;窗口已销毁或进程不可查询时为 null。</summary>
    public static AppIdentity? Identity(HWND window)
    {
        if (window.IsNull) return null;
        var path = ExecutablePath(ProcessId(window));
        return path is null ? null : Identities.GetOrAdd(path, known => new AppIdentity(Path.GetFileName(known).ToLowerInvariant(), FriendlyName(known)));
    }

    /// <summary>
    /// 目标窗口的进程权限比本程序高时,系统会悄悄丢弃本程序合成的按键(界面特权隔离),
    /// 向它模拟粘贴没有意义。无法查询的进程只可能比本程序权限更高,同样按"被隔离"处理。
    /// </summary>
    public static bool IsIsolatedFromInput(HWND window) => !SelfIsElevated.Value && IsElevated(ProcessId(window));

    private static string? ExecutablePath(uint processId)
    {
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process.IsInvalid) return null;
        Span<char> buffer = stackalloc char[MaxPath];
        var length = (uint)buffer.Length;
        return PInvoke.QueryFullProcessImageName(process, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, buffer, ref length)
            ? new string(buffer[..(int)length])
            : null;
    }

    private static string FriendlyName(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            foreach (var candidate in new[] { info.FileDescription, info.ProductName })
            {
                if (!string.IsNullOrWhiteSpace(candidate)) return candidate.Trim();
            }
        }
        catch (IOException)
        {
            // 程序文件在复制之后被删除:退回到文件名
        }
        return Path.GetFileNameWithoutExtension(path);
    }

    private static bool IsElevated(uint processId)
    {
        using var process = PInvoke.OpenProcess_SafeHandle(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (process.IsInvalid || !PInvoke.OpenProcessToken(process, TOKEN_ACCESS_MASK.TOKEN_QUERY, out var token)) return true;
        using (token)
        {
            TOKEN_ELEVATION elevation = default;
            unsafe
            {
                var queried = PInvoke.GetTokenInformation(token, TOKEN_INFORMATION_CLASS.TokenElevation, &elevation, (uint)sizeof(TOKEN_ELEVATION), out _);
                return !queried || elevation.TokenIsElevated != 0;
            }
        }
    }
}
