import Foundation
import Testing

@MainActor
@Suite(.serialized) struct HotKeyCenterTests {
    /// ⌃⌥⇧⌘F18:几乎不会被任何应用占用的组合。
    private let unusualSpec = HotKeySpec(
        keyCode: 79,
        modifiers: HotKeySpec.control | HotKeySpec.option | HotKeySpec.shift | HotKeySpec.command
    )

    @Test func registersAndReleasesAShortcut() {
        let first = HotKeyCenter()
        #expect(first.register(id: 1, spec: unusualSpec) {})

        // 同一组合不能被注册两次:证明 Carbon 注册确实生效,而不是空操作
        let second = HotKeyCenter()
        #expect(!second.register(id: 1, spec: unusualSpec) {})

        first.unregister(id: 1)
        #expect(second.register(id: 1, spec: unusualSpec) {})
    }

    @Test func reRegisteringTheSameIDReplacesTheShortcut() {
        let center = HotKeyCenter()
        #expect(center.register(id: 7, spec: unusualSpec) {})
        #expect(center.register(id: 7, spec: unusualSpec) {}, "同一 id 重复注册应先注销旧的")
    }

    @Test func shortcutIsReleasedWhenTheCenterIsDeallocated() {
        var center: HotKeyCenter? = HotKeyCenter()
        #expect(center?.register(id: 3, spec: unusualSpec) {} == true)
        center = nil

        let replacement = HotKeyCenter()
        #expect(replacement.register(id: 3, spec: unusualSpec) {})
    }
}
