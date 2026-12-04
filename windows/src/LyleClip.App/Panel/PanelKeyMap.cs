using System.Windows.Input;
using LyleClip.Presentation;

namespace LyleClip.App.Panel;

/// <summary>把 WPF 的按键翻译成面板认识的按键,映射规则本身在 <see cref="PanelKeyboard"/> 里。</summary>
internal static class PanelKeyMap
{
    public static PanelKey From(Key key) => key switch
    {
        Key.Escape => PanelKey.Escape,
        Key.Up => PanelKey.Up,
        Key.Down => PanelKey.Down,
        Key.Left => PanelKey.Left,
        Key.Right => PanelKey.Right,
        Key.Return => PanelKey.Enter,
        Key.Space => PanelKey.Space,
        Key.Delete => PanelKey.Delete,
        Key.Tab => PanelKey.Tab,
        Key.OemComma => PanelKey.Comma,
        Key.A => PanelKey.A,
        Key.C => PanelKey.C,
        Key.F => PanelKey.F,
        Key.L => PanelKey.L,
        Key.N => PanelKey.N,
        Key.P => PanelKey.P,
        Key.Z => PanelKey.Z,
        >= Key.D1 and <= Key.D9 => PanelKey.D1 + (key - Key.D1),
        >= Key.NumPad1 and <= Key.NumPad9 => PanelKey.D1 + (key - Key.NumPad1),
        _ => PanelKey.Other,
    };

    /// <summary>只取 Shift、Ctrl、Alt:Windows 键与锁定键不参与快捷键判断。</summary>
    public static KeyModifiers From(ModifierKeys modifiers)
    {
        var result = KeyModifiers.None;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= KeyModifiers.Shift;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= KeyModifiers.Control;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= KeyModifiers.Alt;
        return result;
    }
}
