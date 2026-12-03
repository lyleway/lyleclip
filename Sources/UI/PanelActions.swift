import Foundation

/// 面板需要宿主(App 层)完成的动作:粘贴、开窗口等。用闭包聚合而不是协议,测试与预览里可以只替换需要的几个。
struct PanelActions {
    /// 条目按粘贴顺序给出:多条时最早复制的在前。
    var paste: ([ClipItem], PasteMode) -> Void = { _, _ in }
    /// 只放进剪贴板、不发送粘贴;条目顺序与 `paste` 相同。返回内容是否真的写进了剪贴板。
    var copy: ([ClipItem], PasteMode) -> Bool = { _, _ in true }
    /// 按内容类型出现的单条动作:打开链接、在访达中显示、另存为文件。
    var performItemAction: (ClipItemAction, ClipItem) -> Void = { _, _ in }
    /// 用户离开面板(Esc):普通面板收起;固定的面板留在屏幕上,只把键盘焦点还给原应用。
    var dismiss: () -> Void = {}
    var openSettings: () -> Void = {}
    var editText: (ClipItem) -> Void = { _ in }
    var editTitle: (ClipItem) -> Void = { _ in }
    var newTextClip: () -> Void = {}
    var newList: () -> Void = {}
    var newSmartList: () -> Void = {}
    var editList: (ClipList) -> Void = { _ in }
    var togglePause: () -> Void = {}
    var openPasteboardViewer: () -> Void = {}
    var quit: () -> Void = {}
    /// 清空历史无法撤销,由宿主向用户确认;只有用户确认后才会调用 `proceed`。默认不执行,宁可不清也不误清。
    var confirmClearHistory: (_ proceed: @escaping () -> Void) -> Void = { _ in }
    /// 唤出面板前立即采集一次剪贴板,否则刚复制的内容要等下一次轮询才入库。
    var captureClipboard: () -> Void = {}
    var isAccessibilityGranted: () -> Bool = { true }
    var requestAccessibility: () -> Void = {}
}
