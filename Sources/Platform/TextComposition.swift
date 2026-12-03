import AppKit

extension NSResponder {
    /// 输入法正在组字(拼音候选等)。此时空格、回车、方向键、Esc 属于输入法,
    /// 面板若把它们当快捷键吞掉,中文、日文输入就无法选词或上屏。
    var isComposingText: Bool {
        (self as? NSTextInputClient)?.hasMarkedText() ?? false
    }
}
