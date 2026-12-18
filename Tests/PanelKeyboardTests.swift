import AppKit
import Testing

@Suite struct PanelKeyboardTests {
    private let singleColumn = PanelKeyboard.Context(columns: 1, searchIsEmpty: true)
    private let grid = PanelKeyboard.Context(columns: 2, searchIsEmpty: true)
    private let typing = PanelKeyboard.Context(columns: 1, searchIsEmpty: false)

    /// 功能键(方向键、回车、空格等):按键码决定含义。
    private func key(_ keyCode: UInt16, _ modifiers: NSEvent.ModifierFlags = [], in context: PanelKeyboard.Context) -> PanelCommand? {
        PanelKeyboard.command(keyCode: keyCode, characters: nil, modifiers: modifiers, context: context)
    }

    /// 字符快捷键:字符决定含义,按键码无关。
    private func shortcut(_ characters: String?, _ modifiers: NSEvent.ModifierFlags, in context: PanelKeyboard.Context) -> PanelCommand? {
        PanelKeyboard.command(keyCode: UInt16.max, characters: characters, modifiers: modifiers, context: context)
    }

    @Test func arrowsMoveByRowsAndShiftExtends() {
        #expect(key(KeyCode.downArrow, in: singleColumn) == .move(1, extending: false))
        #expect(key(KeyCode.upArrow, in: singleColumn) == .move(-1, extending: false))
        #expect(key(KeyCode.downArrow, [.shift], in: singleColumn) == .move(1, extending: true))
        #expect(key(KeyCode.upArrow, [.shift], in: grid) == .move(-2, extending: true))
    }

    @Test func leftAndRightOnlyMoveInGridStyle() {
        #expect(key(KeyCode.rightArrow, in: grid) == .move(1, extending: false))
        #expect(key(KeyCode.leftArrow, [.shift], in: grid) == .move(-1, extending: true))
        #expect(key(KeyCode.rightArrow, in: singleColumn) == nil, "单列时左右键留给搜索框移动光标")
    }

    @Test func returnPastesAndShiftReturnUsesTheOtherMode() {
        #expect(key(KeyCode.returnKey, in: typing) == .pasteSelected(alternate: false))
        #expect(key(KeyCode.returnKey, [.shift], in: typing) == .pasteSelected(alternate: true))
        #expect(key(KeyCode.keypadEnter, in: typing) == .pasteSelected(alternate: false))
    }

    @Test func spacePreviewsAndShiftSpacePreviewsWhileTyping() {
        #expect(key(KeyCode.space, in: singleColumn) == .togglePreview)
        #expect(key(KeyCode.space, in: typing) == nil, "搜索框有文字时普通空格属于搜索词")
        #expect(key(KeyCode.space, [.shift], in: typing) == .togglePreview)
        #expect(key(KeyCode.space, [.shift], in: singleColumn) == .togglePreview)
        #expect(key(KeyCode.space, [.command], in: singleColumn) == nil)
    }

    @Test func commandDeleteRemovesTheSelection() {
        #expect(key(KeyCode.delete, [.command], in: typing) == .deleteSelected)
        #expect(key(KeyCode.delete, in: typing) == nil, "单按删除键是删搜索框里的字")
        #expect(key(KeyCode.delete, [.command, .shift], in: typing) == nil)
    }

    @Test func controlTabCyclesLists() {
        #expect(key(KeyCode.tab, [.control], in: typing) == .cycleScope(1))
        #expect(key(KeyCode.tab, [.control, .shift], in: typing) == .cycleScope(-1))
        #expect(key(KeyCode.tab, in: typing) == nil)
    }

    @Test func optionTabCyclesTypes() {
        #expect(key(KeyCode.tab, [.option], in: typing) == .cycleKind(1))
        #expect(key(KeyCode.tab, [.option, .shift], in: typing) == .cycleKind(-1))
        #expect(key(KeyCode.tab, [.option, .control], in: typing) == nil)
        #expect(key(KeyCode.tab, [.option, .command], in: typing) == nil)
    }

    @Test func commandDigitsQuickPasteOneThroughNine() {
        for digit in 1...9 {
            #expect(shortcut(String(digit), [.command], in: typing) == .quickPaste(digit))
        }
        #expect(shortcut("0", [.command], in: typing) == nil)
        #expect(shortcut("1", [.command, .shift], in: typing) == nil)
    }

    @Test func commandLettersMapToPanelActions() {
        #expect(shortcut("f", [.command], in: typing) == .focusSearch)
        #expect(shortcut(",", [.command], in: typing) == .openSettings)
        #expect(shortcut("n", [.command], in: typing) == .newTextClip)
        #expect(shortcut("l", [.command], in: typing) == .cycleListStyle)
        #expect(shortcut("l", [.command, .shift], in: typing) == nil)
        #expect(shortcut("l", [], in: typing) == nil, "单按 L 是在搜索框里打字")
        #expect(shortcut("p", [.command], in: typing) == .togglePin)
        #expect(shortcut("p", [.command, .shift], in: typing) == nil)
        #expect(shortcut("p", [], in: typing) == nil, "单按 P 是在搜索框里打字")
    }

    @Test func selectAllCopyAndUndoBelongToTheListOnlyWhenSearchIsEmpty() {
        #expect(shortcut("a", [.command], in: singleColumn) == .selectAll)
        #expect(shortcut("c", [.command], in: singleColumn) == .copySelected)
        #expect(shortcut("z", [.command], in: singleColumn) == .undoDelete)
        #expect(shortcut("a", [.command], in: typing) == nil, "搜索框有字时 ⌘A 是全选文字")
        #expect(shortcut("c", [.command], in: typing) == nil, "搜索框有字时 ⌘C 是拷贝文字")
        #expect(shortcut("z", [.command], in: typing) == nil, "搜索框有字时 ⌘Z 是撤销输入")
        #expect(shortcut("z", [.command, .shift], in: singleColumn) == nil)
    }

    @Test func escapeAlwaysClosesOneLayer() {
        #expect(key(KeyCode.escape, in: typing) == .escape)
        #expect(key(KeyCode.escape, in: grid) == .escape)
    }

    @Test func capsLockAndFunctionFlagsDoNotBreakShortcuts() {
        #expect(shortcut("1", [.capsLock, .command], in: typing) == .quickPaste(1))
        #expect(key(KeyCode.space, [.capsLock], in: singleColumn) == .togglePreview)
        #expect(key(KeyCode.downArrow, [.function, .numericPad], in: singleColumn) == .move(1, extending: false))
    }

    @Test func unrelatedKeysFallThroughToTheSearchField() {
        #expect(shortcut("x", [], in: typing) == nil)
        #expect(shortcut("x", [.command], in: typing) == nil)
        #expect(shortcut(nil, [.command], in: typing) == nil)
    }
}

@MainActor
@Suite struct PanelCommandTests {
    @Test func commandsRouteToTheModelAndHost() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c"])
        var newClipRequests = 0
        model.actions.newTextClip = { newClipRequests += 1 }

        model.perform(.selectAll)
        #expect(model.selection.count == 3)
        model.perform(.pasteSelected(alternate: true))
        #expect(recorder.pasted == [PastedBatch(previews: ["a", "b", "c"], mode: .plainText)])
        model.perform(.copySelected)
        #expect(recorder.copied == [PastedBatch(previews: ["a", "b", "c"], mode: .original)])
        #expect(recorder.pasted.count == 1, "拷贝不能触发粘贴")

        model.perform(.newTextClip)
        #expect(newClipRequests == 1)

        model.perform(.deleteSelected)
        #expect(model.items.isEmpty && model.lastDeletedCount == 3)
        model.perform(.undoDelete)
        #expect(model.items.count == 3)
    }

    @Test func listStyleCommandSwitchesTheStyleTheArrowKeysFollow() throws {
        let (model, _) = try makePanelModel(["a", "b", "c"])
        #expect(model.columns == 1)

        model.perform(.cycleListStyle)
        model.perform(.cycleListStyle)

        #expect(model.settings.settings.listStyle == .grid)
        #expect(model.columns == 2, "网格样式下方向键按两列移动")
    }

    @Test func quickPasteAndMoveUseTheListOrder() throws {
        let (model, recorder) = try makePanelModel(["a", "b", "c"])
        model.perform(.move(1, extending: false))
        #expect(model.selectedItem?.preview == "b")

        model.perform(.quickPaste(3))
        #expect(recorder.pasted == [PastedBatch(previews: ["a"], mode: .original)])
    }
}
