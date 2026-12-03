import ApplicationServices

/// 通过合成键盘事件向当前前台应用发送 ⌘V。需要辅助功能权限(见 `AccessibilityPermission`)。
/// 查询键盘布局的系统接口只允许在主线程调用。
enum KeystrokeInjector {
    /// ANSI 键盘上 V 的键码,查不到当前布局时的兜底。
    private static let ansiKeyCodeV: CGKeyCode = 9

    static func pasteShortcut() {
        let source = CGEventSource(stateID: .combinedSessionState)
        let keyCode = KeyboardLayout.keyCode(
            producingWithCommand: "v", in: KeyboardLayout.activeSources(),
            keyboardType: source?.keyboardType ?? KeyboardLayout.ansiKeyboardType
        ) ?? ansiKeyCodeV
        for keyDown in [true, false] {
            let event = CGEvent(keyboardEventSource: source, virtualKey: keyCode, keyDown: keyDown)
            event?.flags = .maskCommand
            event?.post(tap: .cghidEventTap)
        }
    }
}
