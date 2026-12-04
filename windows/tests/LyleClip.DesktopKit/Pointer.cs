using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.Input.KeyboardAndMouse;

namespace LyleClip.DesktopKit;

/// <summary>真实的鼠标输入:光标移到屏幕上的某一点再点击,和用户手里的鼠标一样。</summary>
public static class Pointer
{
    public static void MoveTo(int x, int y) => PInvoke.SetCursorPos(x, y);

    /// <summary>
    /// 等到上一次点击不会再与下一次点击连成双击为止。系统按点击间隔与位置判定双击,
    /// 两个本该各自独立的单击紧挨着发出,目标窗口会把第二下当成双击。
    /// </summary>
    public static Task WaitOutDoubleClickAsync() => Task.Delay((int)PInvoke.GetDoubleClickTime() + 100);

    /// <summary>在屏幕坐标 (x, y) 点击一次。</summary>
    public static void Click(int x, int y, bool right = false)
    {
        MoveTo(x, y);
        var (down, up) = right
            ? (MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTDOWN, MOUSE_EVENT_FLAGS.MOUSEEVENTF_RIGHTUP)
            : (MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTDOWN, MOUSE_EVENT_FLAGS.MOUSEEVENTF_LEFTUP);
        PInvoke.SendInput([Button(down), Button(up)], Marshal.SizeOf<INPUT>());
    }

    /// <summary>
    /// 双击:两次点击之间隔一小会儿,和手指连点两下的节奏一样,间隔远小于系统的双击时限,
    /// 目标窗口收到的点击次数依次是 1、2。
    /// </summary>
    public static async Task DoubleClickAsync(int x, int y)
    {
        Click(x, y);
        await Task.Delay(80);
        Click(x, y);
    }

    private static INPUT Button(MOUSE_EVENT_FLAGS flags) => new()
    {
        type = INPUT_TYPE.INPUT_MOUSE,
        Anonymous = new INPUT._Anonymous_e__Union { mi = new MOUSEINPUT { dwFlags = flags } },
    };
}
