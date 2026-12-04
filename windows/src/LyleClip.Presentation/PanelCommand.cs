namespace LyleClip.Presentation;

public enum PanelCommandKind
{
    Escape,
    Move,
    PasteSelected,
    CopySelected,
    TogglePreview,
    TogglePin,
    DeleteSelected,
    UndoDelete,
    SelectAll,
    NewTextClip,
    CycleScope,
    QuickPaste,
    FocusSearch,
    OpenSettings,
    CycleListStyle,
}

/// <summary>
/// 面板内的键盘命令。从按键到命令的映射是纯函数(<see cref="PanelKeyboard"/>),键盘行为可以脱离窗口测试。
/// </summary>
/// <param name="Amount">移动的行数 / 列表切换的方向 / 快速粘贴的序号(从 1 开始),其余命令用不到。</param>
/// <param name="Flag">移动时表示扩选,粘贴时表示换用另一种粘贴方式。</param>
public readonly record struct PanelCommand(PanelCommandKind Kind, int Amount = 0, bool Flag = false)
{
    public static PanelCommand Escape { get; } = new(PanelCommandKind.Escape);

    public static PanelCommand CopySelected { get; } = new(PanelCommandKind.CopySelected);

    public static PanelCommand TogglePreview { get; } = new(PanelCommandKind.TogglePreview);

    public static PanelCommand TogglePin { get; } = new(PanelCommandKind.TogglePin);

    public static PanelCommand DeleteSelected { get; } = new(PanelCommandKind.DeleteSelected);

    public static PanelCommand UndoDelete { get; } = new(PanelCommandKind.UndoDelete);

    public static PanelCommand SelectAll { get; } = new(PanelCommandKind.SelectAll);

    public static PanelCommand NewTextClip { get; } = new(PanelCommandKind.NewTextClip);

    public static PanelCommand FocusSearch { get; } = new(PanelCommandKind.FocusSearch);

    public static PanelCommand OpenSettings { get; } = new(PanelCommandKind.OpenSettings);

    public static PanelCommand CycleListStyle { get; } = new(PanelCommandKind.CycleListStyle);

    public static PanelCommand Move(int offset, bool extending) => new(PanelCommandKind.Move, offset, extending);

    public static PanelCommand PasteSelected(bool alternate) => new(PanelCommandKind.PasteSelected, Flag: alternate);

    public static PanelCommand CycleScope(int offset) => new(PanelCommandKind.CycleScope, offset);

    public static PanelCommand QuickPaste(int position) => new(PanelCommandKind.QuickPaste, position);
}
