using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace LyleClip.DesktopKit;

/// <summary>向系统注入键盘与鼠标输入。系统拒绝时(桌面被锁定、输入被屏蔽)与没按没点一样,测试要立刻知道,而不是干等超时。</summary>
internal static class SyntheticInput
{
    public static void Send(params INPUT[] inputs)
    {
        if (PInvoke.SendInput(inputs, Marshal.SizeOf<INPUT>()) != inputs.Length)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows did not accept the keyboard or mouse input");
        }
    }
}
