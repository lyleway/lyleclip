using LyleClip.Core.Settings;

namespace LyleClip.Presentation;

/// <summary>快捷键在设置里的显示:修饰键在前,如 <c>Win+Alt+V</c>。</summary>
public static class HotKeyDisplay
{
    public static string Format(HotKeySpec spec)
    {
        List<string> parts = [];
        if (spec.Modifiers.HasFlag(HotKeyModifiers.Win)) parts.Add("Win");
        if (spec.Modifiers.HasFlag(HotKeyModifiers.Control)) parts.Add("Ctrl");
        if (spec.Modifiers.HasFlag(HotKeyModifiers.Alt)) parts.Add("Alt");
        if (spec.Modifiers.HasFlag(HotKeyModifiers.Shift)) parts.Add("Shift");
        parts.Add(KeyName(spec.VirtualKey));
        return string.Join('+', parts);
    }

    /// <summary>Win32 虚拟键码到显示名(美式键盘)。</summary>
    private static string KeyName(uint virtualKey) => virtualKey switch
    {
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)virtualKey).ToString(),
        >= 0x70 and <= 0x87 => $"F{virtualKey - 0x6F}",
        >= 0x60 and <= 0x69 => $"Num {virtualKey - 0x60}",
        0x08 => "Backspace",
        0x09 => "Tab",
        0x0D => "Enter",
        0x1B => "Esc",
        0x20 => "Space",
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        0x2D => "Insert",
        0x2E => "Delete",
        0x6A => "Num *",
        0x6B => "Num +",
        0x6D => "Num -",
        0x6E => "Num .",
        0x6F => "Num /",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"Key {virtualKey}",
    };
}
