namespace LyleClip.Core.Settings;

/// <summary>修饰键,数值与 Win32 的 MOD_* 一致,可以直接交给 RegisterHotKey。</summary>
[Flags]
public enum HotKeyModifiers : uint
{
    None = 0,
    Alt = 0x1,
    Control = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>全局快捷键:Win32 虚拟键码加修饰键。</summary>
public readonly record struct HotKeySpec(uint VirtualKey, HotKeyModifiers Modifiers)
{
    private const uint VkV = 0x56;

    /// <summary>默认唤出面板的快捷键:Win+Alt+V。Win+V 已被系统的剪贴板历史占用。</summary>
    public static HotKeySpec DefaultPanel { get; } = new(VkV, HotKeyModifiers.Win | HotKeyModifiers.Alt);

    /// <summary>Ctrl+Win+Alt+V:在鼠标位置唤出面板。</summary>
    public static HotKeySpec DefaultCursor { get; } = new(VkV, HotKeyModifiers.Control | HotKeyModifiers.Win | HotKeyModifiers.Alt);
}
