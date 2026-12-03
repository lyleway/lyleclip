import AppKit
import Testing

@Suite struct StatusItemClickTests {
    @Test func aPlainClickOpensThePanelDirectly() {
        #expect(StatusItemClick(eventType: .leftMouseUp, modifiers: []) == .togglePanel)
        #expect(StatusItemClick(eventType: .leftMouseDown, modifiers: []) == .togglePanel)
    }

    @Test func aRightClickOpensTheMenu() {
        #expect(StatusItemClick(eventType: .rightMouseUp, modifiers: []) == .showMenu)
        #expect(StatusItemClick(eventType: .rightMouseDown, modifiers: []) == .showMenu)
    }

    @Test func aControlClickIsARightClick() {
        #expect(StatusItemClick(eventType: .leftMouseUp, modifiers: [.control]) == .showMenu)
        #expect(StatusItemClick(eventType: .leftMouseUp, modifiers: [.control, .shift]) == .showMenu)
    }

    /// 只有 ⌃ 会改变点击的含义;Caps Lock 之类的状态键不能让面板打不开。
    @Test func onlyControlChangesTheMeaningOfALeftClick() {
        for modifiers: NSEvent.ModifierFlags in [.shift, .option, .command, .capsLock, [.command, .option]] {
            #expect(StatusItemClick(eventType: .leftMouseUp, modifiers: modifiers) == .togglePanel)
        }
    }
}
