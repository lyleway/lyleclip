import AppKit

/// 面板内的键盘命令。从按键到命令的映射是纯函数,键盘行为可以脱离窗口测试。
enum PanelCommand: Equatable {
    case escape
    case move(Int, extending: Bool)
    case pasteSelected(alternate: Bool)
    case copySelected
    case togglePreview
    case togglePin
    case deleteSelected
    case undoDelete
    case selectAll
    case newTextClip
    case cycleScope(Int)
    case cycleKind(Int)
    case quickPaste(Int)
    case focusSearch
    case openSettings
    case cycleListStyle
}

enum PanelKeyboard {
    struct Context {
        var columns: Int
        var searchIsEmpty: Bool
    }

    /// 只有这四个是快捷键修饰键。Caps Lock、fn、数字键盘标志混进来,会让 ⌘ 组合与空格在大写锁定时全部失效。
    static let shortcutModifiers: NSEvent.ModifierFlags = [.shift, .control, .option, .command]

    /// 返回 nil 表示这个按键不归面板处理,应交给搜索框或系统。
    static func command(
        keyCode: UInt16, characters: String?, modifiers: NSEvent.ModifierFlags, context: Context
    ) -> PanelCommand? {
        let flags = modifiers.intersection(shortcutModifiers)
        let extending = flags.contains(.shift)
        switch keyCode {
        case KeyCode.escape: return .escape
        case KeyCode.downArrow: return .move(context.columns, extending: extending)
        case KeyCode.upArrow: return .move(-context.columns, extending: extending)
        case KeyCode.rightArrow where context.columns > 1: return .move(1, extending: extending)
        case KeyCode.leftArrow where context.columns > 1: return .move(-1, extending: extending)
        case KeyCode.returnKey, KeyCode.keypadEnter: return .pasteSelected(alternate: flags.contains(.shift))
        case KeyCode.space where context.searchIsEmpty && flags.isEmpty: return .togglePreview
        // 搜索框有文字时空格属于搜索词,⇧空格 仍可预览
        case KeyCode.space where flags == .shift: return .togglePreview
        case KeyCode.delete where flags == .command: return .deleteSelected
        case KeyCode.tab where flags == .control: return .cycleScope(1)
        case KeyCode.tab where flags == [.control, .shift]: return .cycleScope(-1)
        case KeyCode.tab where flags == .option: return .cycleKind(1)
        case KeyCode.tab where flags == [.option, .shift]: return .cycleKind(-1)
        default: return commandShortcut(characters: characters, flags: flags, context: context)
        }
    }

    /// ⌘A、⌘C、⌘Z 在搜索框里有文字时留给文本编辑(全选 / 拷贝文字、撤销输入),没有文字时才作用于条目。
    private static func commandShortcut(characters: String?, flags: NSEvent.ModifierFlags, context: Context) -> PanelCommand? {
        guard flags == .command, let characters else { return nil }
        if let digit = Int(characters), (1...9).contains(digit) { return .quickPaste(digit) }
        switch characters {
        case "f": return .focusSearch
        case ",": return .openSettings
        case "n": return .newTextClip
        case "l": return .cycleListStyle
        case "p": return .togglePin
        case "a" where context.searchIsEmpty: return .selectAll
        case "c" where context.searchIsEmpty: return .copySelected
        case "z" where context.searchIsEmpty: return .undoDelete
        default: return nil
        }
    }
}

extension PanelViewModel {
    func perform(_ command: PanelCommand) {
        switch command {
        case .escape: handleEscape()
        case .move(let offset, let extending): moveSelection(by: offset, extending: extending)
        case .pasteSelected(let alternate): pasteSelected(mode: alternate ? alternatePasteMode : nil)
        case .copySelected: copySelected()
        case .togglePreview: togglePreview()
        case .togglePin: togglePin()
        case .deleteSelected: deleteSelected()
        case .undoDelete: undoDelete()
        case .selectAll: selectAll()
        case .newTextClip: actions.newTextClip()
        case .cycleScope(let offset): cycleScope(by: offset)
        case .cycleKind(let offset): cycleKind(by: offset)
        case .quickPaste(let position): quickPaste(position: position)
        case .focusSearch: requestSearchFocus()
        case .openSettings: actions.openSettings()
        case .cycleListStyle: cycleListStyle()
        }
    }
}
