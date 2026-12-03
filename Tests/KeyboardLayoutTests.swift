import Carbon.HIToolbox
import Testing

/// 粘贴要发出的是"按下 ⌘ 时产生 v 的那个键"。系统自带的布局不必启用也能查询,测试因此不用改动用户的输入法设置。
@MainActor
@Suite struct KeyboardLayoutTests {
    private func source(_ name: String) throws -> TISInputSource {
        let filter = [kTISPropertyInputSourceID as String: "com.apple.keylayout.\(name)"] as CFDictionary
        let sources = try #require(TISCreateInputSourceList(filter, true)?.takeRetainedValue() as? [TISInputSource])
        return try #require(sources.first, "系统里没有 \(name) 布局")
    }

    /// 依次在这些布局里查 ⌘V 的键码。
    private func vKeyCode(in names: [String]) throws -> CGKeyCode? {
        KeyboardLayout.keyCode(producingWithCommand: "v", in: try names.map(source), keyboardType: KeyboardLayout.ansiKeyboardType)
    }

    @Test(arguments: ["US", "ABC", "Colemak", "French", "German", "Russian", "DVORAK-QWERTYCMD"])
    func vStaysOnTheAnsiKeyWhereTheLayoutOrItsCommandTableKeepsIt(layout: String) throws {
        #expect(try vKeyCode(in: [layout]) == 9)
    }

    @Test func vFollowsTheLayoutsThatMoveIt() throws {
        let expected: [(layout: String, keyCode: CGKeyCode)] = [("Dvorak", 47), ("Dvorak-Right", 43), ("Turkish", 8)]
        for (layout, keyCode) in expected {
            #expect(try vKeyCode(in: [layout]) == keyCode, "\(layout)")
        }
    }

    @Test func theFirstLayoutThatHasVDecides() throws {
        #expect(try vKeyCode(in: ["Turkmen"]) == nil, "土库曼语布局里没有 v")
        #expect(try vKeyCode(in: ["Turkmen", "Dvorak"]) == 47, "当前布局没有 v 时,改用后面的布局")
        #expect(try vKeyCode(in: ["Dvorak", "US"]) == 47, "排在前面的布局优先")
        #expect(try vKeyCode(in: []) == nil)
    }

    @Test func aCharacterThatIsNotOneUTF16UnitIsNotFound() throws {
        let layout = try #require(KeyboardLayout(source("US"), keyboardType: KeyboardLayout.ansiKeyboardType))
        #expect(layout.keyCode(producingWithCommand: "😀") == nil)
    }

    @Test func theActiveSourcesIncludeAUsableKeyboardLayout() {
        let sources = KeyboardLayout.activeSources()
        #expect(sources.contains { KeyboardLayout($0, keyboardType: KeyboardLayout.ansiKeyboardType) != nil })
    }
}
