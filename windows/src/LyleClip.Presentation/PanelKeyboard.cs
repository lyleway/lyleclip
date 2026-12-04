namespace LyleClip.Presentation;

/// <summary>面板认识的按键。界面层把系统的按键翻译成它,映射规则因此不依赖任何界面框架。</summary>
public enum PanelKey
{
    Other,
    Escape,
    Up,
    Down,
    Left,
    Right,
    Enter,
    Space,
    Delete,
    Tab,
    Comma,
    A,
    C,
    F,
    L,
    N,
    P,
    Z,
    D1,
    D2,
    D3,
    D4,
    D5,
    D6,
    D7,
    D8,
    D9,
}

/// <summary>只有这三个是快捷键修饰键:大写锁定、数字锁定等状态混进来,会让组合键与空格在锁定时全部失效。</summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Shift = 1,
    Control = 2,
    Alt = 4,
}

/// <param name="Columns">列表当前一行几张卡片:网格样式下左右键才用得上。</param>
/// <param name="SearchIsEmpty">搜索框里没有文字时,空格、Delete 与 Ctrl+A/C/Z 才归列表所有。</param>
public readonly record struct PanelKeyContext(int Columns, bool SearchIsEmpty);

public static class PanelKeyboard
{
    /// <summary>返回 null 表示这个按键不归面板处理,应交给搜索框或系统。</summary>
    public static PanelCommand? Command(PanelKey key, KeyModifiers modifiers, PanelKeyContext context)
    {
        var shift = modifiers.HasFlag(KeyModifiers.Shift);
        return key switch
        {
            PanelKey.Escape => PanelCommand.Escape,
            PanelKey.Down => PanelCommand.Move(context.Columns, shift),
            PanelKey.Up => PanelCommand.Move(-context.Columns, shift),
            PanelKey.Right when context.Columns > 1 => PanelCommand.Move(1, shift),
            PanelKey.Left when context.Columns > 1 => PanelCommand.Move(-1, shift),
            PanelKey.Enter => PanelCommand.PasteSelected(alternate: shift),
            PanelKey.Space when context.SearchIsEmpty && modifiers == KeyModifiers.None => PanelCommand.TogglePreview,
            PanelKey.Delete => Delete(modifiers, context),
            PanelKey.Tab when modifiers == KeyModifiers.Control => PanelCommand.CycleScope(1),
            PanelKey.Tab when modifiers == (KeyModifiers.Control | KeyModifiers.Shift) => PanelCommand.CycleScope(-1),
            _ => ControlShortcut(key, modifiers, context),
        };
    }

    /// <summary>Ctrl+Delete 随时删除所选条目;单按 Delete 只在搜索框为空时,否则它是在删搜索框里的字。</summary>
    private static PanelCommand? Delete(KeyModifiers modifiers, PanelKeyContext context) => modifiers switch
    {
        KeyModifiers.Control => PanelCommand.DeleteSelected,
        KeyModifiers.None when context.SearchIsEmpty => PanelCommand.DeleteSelected,
        _ => null,
    };

    /// <summary>Ctrl+A、Ctrl+C、Ctrl+Z 在搜索框里有文字时留给文本编辑(全选 / 拷贝文字、撤销输入),没有文字时才作用于条目。</summary>
    private static PanelCommand? ControlShortcut(PanelKey key, KeyModifiers modifiers, PanelKeyContext context)
    {
        if (modifiers != KeyModifiers.Control) return null;
        if (key is >= PanelKey.D1 and <= PanelKey.D9) return PanelCommand.QuickPaste(key - PanelKey.D1 + 1);
        return key switch
        {
            PanelKey.F => PanelCommand.FocusSearch,
            PanelKey.Comma => PanelCommand.OpenSettings,
            PanelKey.N => PanelCommand.NewTextClip,
            PanelKey.L => PanelCommand.CycleListStyle,
            PanelKey.P => PanelCommand.TogglePin,
            PanelKey.A when context.SearchIsEmpty => PanelCommand.SelectAll,
            PanelKey.C when context.SearchIsEmpty => PanelCommand.CopySelected,
            PanelKey.Z when context.SearchIsEmpty => PanelCommand.UndoDelete,
            _ => null,
        };
    }
}
