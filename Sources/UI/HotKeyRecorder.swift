import AppKit
import SwiftUI

extension HotKeySpec {
    /// 如 "⇧⌘V"。
    var displayString: String {
        var text = ""
        if modifiers & Self.control != 0 { text += "⌃" }
        if modifiers & Self.option != 0 { text += "⌥" }
        if modifiers & Self.shift != 0 { text += "⇧" }
        if modifiers & Self.command != 0 { text += "⌘" }
        return text + (Self.keyNames[keyCode] ?? "Key \(keyCode)")
    }

    /// 物理键位到显示名(ANSI 键盘)。
    private static let keyNames: [UInt32: String] = [
        0: "A", 1: "S", 2: "D", 3: "F", 4: "H", 5: "G", 6: "Z", 7: "X", 8: "C", 9: "V", 11: "B", 12: "Q", 13: "W",
        14: "E", 15: "R", 16: "Y", 17: "T", 18: "1", 19: "2", 20: "3", 21: "4", 22: "6", 23: "5", 24: "=", 25: "9",
        26: "7", 27: "-", 28: "8", 29: "0", 30: "]", 31: "O", 32: "U", 33: "[", 34: "I", 35: "P", 37: "L", 38: "J",
        39: "'", 40: "K", 41: ";", 42: "\\", 43: ",", 44: "/", 45: "N", 46: "M", 47: ".", 49: "Space", 50: "`",
        36: "↩", 48: "⇥", 51: "⌫", 123: "←", 124: "→", 125: "↓", 126: "↑",
        122: "F1", 120: "F2", 99: "F3", 118: "F4", 96: "F5", 97: "F6", 98: "F7", 100: "F8", 101: "F9", 109: "F10",
        103: "F11", 111: "F12",
    ]

    init(keyCode: UInt16, flags: NSEvent.ModifierFlags) {
        var mask: UInt32 = 0
        if flags.contains(.command) { mask |= Self.command }
        if flags.contains(.shift) { mask |= Self.shift }
        if flags.contains(.option) { mask |= Self.option }
        if flags.contains(.control) { mask |= Self.control }
        self.init(keyCode: UInt32(keyCode), modifiers: mask)
    }
}

/// 点击后录制一个组合键。必须包含 ⌘ / ⌃ / ⌥ 之一,否则会抢占普通打字。
struct HotKeyRecorder: NSViewRepresentable {
    @Binding var spec: HotKeySpec?
    /// 可选的快捷键允许录制时按 ⌫ 清除;必需的快捷键始终有值。
    let isClearable: Bool
    /// 组合键已被应用内别的功能占用时返回 true:两个功能共用一个组合键,后注册的会静默失效。
    let isTaken: (HotKeySpec) -> Bool

    /// 必需的快捷键。
    init(spec: Binding<HotKeySpec>, isTaken: @escaping (HotKeySpec) -> Bool) {
        _spec = Binding(get: { spec.wrappedValue }, set: { if let value = $0 { spec.wrappedValue = value } })
        isClearable = false
        self.isTaken = isTaken
    }

    /// 可选的快捷键,未设置时显示"未设置"。
    init(optionalSpec: Binding<HotKeySpec?>, isTaken: @escaping (HotKeySpec) -> Bool) {
        _spec = optionalSpec
        isClearable = true
        self.isTaken = isTaken
    }

    func makeNSView(context: Context) -> RecorderButton {
        let button = RecorderButton(spec: spec)
        configure(button)
        return button
    }

    func updateNSView(_ button: RecorderButton, context: Context) {
        button.spec = spec
        configure(button)
    }

    private func configure(_ button: RecorderButton) {
        button.onChange = { spec = $0 }
        button.isClearable = isClearable
        button.isTaken = isTaken
    }

    final class RecorderButton: NSButton {
        var onChange: ((HotKeySpec?) -> Void)?
        var isClearable = false
        var isTaken: (HotKeySpec) -> Bool = { _ in false }
        var spec: HotKeySpec? { didSet { refreshTitle() } }
        private var isRecording = false { didSet { refreshTitle() } }

        override var acceptsFirstResponder: Bool { true }

        init(spec: HotKeySpec?) {
            self.spec = spec
            super.init(frame: .zero)
            bezelStyle = .rounded
            target = self
            action = #selector(beginRecording)
            refreshTitle()
        }

        @available(*, unavailable)
        required init?(coder: NSCoder) { fatalError("init(coder:) is not supported") }

        override var intrinsicContentSize: NSSize { NSSize(width: 150, height: super.intrinsicContentSize.height) }

        @objc private func beginRecording() {
            isRecording = true
            window?.makeFirstResponder(self)
        }

        override func resignFirstResponder() -> Bool {
            isRecording = false
            return super.resignFirstResponder()
        }

        // ⌘ 组合键会先走 performKeyEquivalent,录制期间必须在这里截获
        override func performKeyEquivalent(with event: NSEvent) -> Bool {
            guard isRecording else { return super.performKeyEquivalent(with: event) }
            capture(event)
            return true
        }

        override func keyDown(with event: NSEvent) {
            guard isRecording else { return super.keyDown(with: event) }
            capture(event)
        }

        private func capture(_ event: NSEvent) {
            if event.keyCode == KeyCode.escape {
                isRecording = false
                return
            }
            let candidate = HotKeySpec(keyCode: event.keyCode, flags: event.modifierFlags)
            if isClearable, event.keyCode == KeyCode.delete, candidate.modifiers == 0 {
                finishRecording(with: nil)
                return
            }
            let required = HotKeySpec.command | HotKeySpec.control | HotKeySpec.option
            // 重新录入当前值不算冲突
            guard candidate.modifiers & required != 0, candidate == spec || !isTaken(candidate) else {
                NSSound.beep()
                return
            }
            finishRecording(with: candidate)
        }

        private func finishRecording(with newSpec: HotKeySpec?) {
            spec = newSpec
            isRecording = false
            onChange?(newSpec)
        }

        private func refreshTitle() {
            title = isRecording ? String(localized: "Type shortcut…") : spec?.displayString ?? String(localized: "Not Set")
        }
    }
}
