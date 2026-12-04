namespace LyleClip.Presentation;

/// <summary>面板键盘命令分发到模型与宿主。</summary>
public sealed partial class PanelViewModel
{
    public void Perform(PanelCommand command)
    {
        switch (command.Kind)
        {
            case PanelCommandKind.Escape: HandleEscape(); break;
            case PanelCommandKind.Move: MoveSelection(command.Amount, command.Flag); break;
            case PanelCommandKind.PasteSelected: PasteSelected(command.Flag ? AlternatePasteMode : null); break;
            case PanelCommandKind.CopySelected: CopySelected(); break;
            case PanelCommandKind.TogglePreview: TogglePreview(); break;
            case PanelCommandKind.TogglePin: TogglePin(); break;
            case PanelCommandKind.DeleteSelected: DeleteSelected(); break;
            case PanelCommandKind.UndoDelete: UndoDelete(); break;
            case PanelCommandKind.SelectAll: SelectAll(); break;
            case PanelCommandKind.NewTextClip: Actions.NewTextClip(); break;
            case PanelCommandKind.CycleScope: CycleScope(command.Amount); break;
            case PanelCommandKind.QuickPaste: QuickPaste(command.Amount); break;
            case PanelCommandKind.FocusSearch: RequestSearchFocus(); break;
            case PanelCommandKind.OpenSettings: Actions.OpenSettings(); break;
            case PanelCommandKind.CycleListStyle: CycleListStyle(); break;
            default: throw new ArgumentOutOfRangeException(nameof(command));
        }
    }
}
