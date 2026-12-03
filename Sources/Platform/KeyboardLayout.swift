import Carbon.HIToolbox
import Foundation

/// 键盘布局的"按键 → 字符"表,用来反查哪个键在按下 ⌘ 时产生指定字符。
///
/// 快捷键认的是字符而不是键位:ANSI 键盘上 V 是键码 9,但 Dvorak、土耳其语等布局把 v 放在别处,
/// 照搬键码 9 会发出 ⌘K 之类别的快捷键。查询时把 ⌘ 带进去,因为 Dvorak-QWERTY ⌘、俄语等布局在 ⌘ 下会切回 QWERTY 键位,
/// 快捷键认的正是这张表。
struct KeyboardLayout {
    /// 内置 ANSI 键盘的键盘类型,取不到系统当前的键盘类型时用它。
    static let ansiKeyboardType: UInt32 = 40
    /// 虚拟键码的取值范围是 0..<128。
    private static let virtualKeyCodes: Range<CGKeyCode> = 0..<128

    private let layoutData: Data
    private let keyboardType: UInt32

    /// 输入法等没有键位表的输入源不是键盘布局,返回 nil。
    init?(_ source: TISInputSource, keyboardType: UInt32) {
        guard let pointer = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData) else { return nil }
        layoutData = Unmanaged<CFData>.fromOpaque(pointer).takeUnretainedValue() as Data
        self.keyboardType = keyboardType
    }

    /// 按下 ⌘ 时产生 `character` 的键码;布局里没有这个字符(如土库曼语)返回 nil。
    func keyCode(producingWithCommand character: Character) -> CGKeyCode? {
        guard character.utf16.count == 1, let target = character.utf16.first else { return nil }
        let commandState = UInt32((cmdKey >> 8) & 0xFF)
        return layoutData.withUnsafeBytes { raw -> CGKeyCode? in
            guard let layout = raw.baseAddress?.assumingMemoryBound(to: UCKeyboardLayout.self) else { return nil }
            return Self.virtualKeyCodes.first { code in
                var deadKeys: UInt32 = 0
                var length = 0
                var produced: UniChar = 0
                let status = UCKeyTranslate(
                    layout, code, UInt16(kUCKeyActionDown), commandState, keyboardType,
                    OptionBits(kUCKeyTranslateNoDeadKeysMask), &deadKeys, 1, &length, &produced
                )
                return status == noErr && length == 1 && produced == target
            }
        }
    }

    /// 依次在 `sources` 的键盘布局里查,第一个给出键码的胜出。
    static func keyCode(producingWithCommand character: Character, in sources: [TISInputSource], keyboardType: UInt32) -> CGKeyCode? {
        sources.lazy
            .compactMap { KeyboardLayout($0, keyboardType: keyboardType)?.keyCode(producingWithCommand: character) }
            .first
    }

    /// 此刻起作用的布局,按优先级排列:当前输入源的键盘布局,其次是系统选定的 ASCII 布局
    /// (当前是中文输入法或非拉丁布局时,系统解析 ⌘ 快捷键用的就是后者)。只能在主线程调用。
    static func activeSources() -> [TISInputSource] {
        [TISCopyCurrentKeyboardLayoutInputSource(), TISCopyCurrentASCIICapableKeyboardLayoutInputSource()]
            .compactMap { $0?.takeRetainedValue() }
    }
}
