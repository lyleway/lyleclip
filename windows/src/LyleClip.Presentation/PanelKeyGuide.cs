namespace LyleClip.Presentation;

/// <summary>设置里"面板中的快捷键"一节的一行:按键与它的作用。</summary>
public sealed record KeyHelp(string Keys, string Help);

/// <summary>面板里可以用的按键与鼠标操作的说明表。顺序与面板的实际行为一致,改动面板的键位时同步更新。</summary>
public static class PanelKeyGuide
{
    /// <param name="plainTextByDefault">默认就以纯文本粘贴时,Shift+Enter 反过来保留原格式。</param>
    public static IReadOnlyList<KeyHelp> Rows(bool plainTextByDefault) =>
    [
        new(Strings.KeysClick, Strings.HelpSelectItem),
        new(Strings.KeysDoubleClick, Strings.HelpPasteItem),
        new(Strings.KeysModifierClick, Strings.HelpSelectSeveral),
        new(Strings.KeysUpDown, Strings.HelpSelectItem),
        new(Strings.KeysShiftUpDown, Strings.HelpSelectSeveral),
        new(Strings.KeysSelectAll, Strings.HelpSelectAll),
        new(Strings.KeysCycleLists, Strings.HelpCycleLists),
        new(Strings.KeysEnter, Strings.HelpPasteSelected),
        new(Strings.KeysShiftEnter, plainTextByDefault ? Strings.HelpPasteOriginal : Strings.HelpPasteAlternate),
        new(Strings.KeysQuickPaste, Strings.HelpQuickPaste),
        new(Strings.KeysSpace, Strings.HelpPreview),
        new(Strings.KeysCopy, Strings.HelpCopySelected),
        new(Strings.KeysFind, Strings.HelpFind),
        new(Strings.KeysSettings, Strings.HelpSettings),
        new(Strings.KeysPin, Strings.HelpPin),
        new(Strings.KeysListStyle, Strings.HelpListStyle),
        new(Strings.KeysNewText, Strings.HelpNewText),
        new(Strings.KeysDelete, Strings.HelpDelete),
        new(Strings.KeysUndo, Strings.HelpUndo),
        new(Strings.KeysEscape, Strings.HelpEscape),
    ];
}
