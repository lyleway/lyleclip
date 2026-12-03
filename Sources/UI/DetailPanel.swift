import AppKit

/// 预览气泡所用的窗口:无边框、背景透明(阴影由 SwiftUI 绘制),
/// 不激活本应用,也永远不会成为 key 窗口——点击里面的按钮时,面板的键盘焦点保持原样,
/// 而面板一旦失去 key 状态就会自动收起。
final class DetailPanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }

    init() {
        super.init(contentRect: .zero, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        // 显隐完全跟随面板。NSPanel 的默认值取决于样式掩码(不带 .nonactivatingPanel 时失活即隐藏),
        // 显式声明,样式调整时行为不会悄悄改变
        hidesOnDeactivate = false
        level = .statusBar
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        isReleasedWhenClosed = false
        animationBehavior = .none
    }
}

/// 某个位置所在屏幕的可用区域,预览气泡靠它把卡片放在屏幕之内。
/// 测试里换成固定的区域,几何结果就与运行测试的机器无关。
typealias VisibleFrameProvider = @MainActor (NSRect) -> NSRect?

extension NSScreen {
    /// 包含(或与之相交的)那块屏幕的可用区域;找不到时退回主屏。
    static func visibleFrame(near frame: NSRect) -> NSRect? {
        (screens.first { $0.frame.intersects(frame) } ?? main)?.visibleFrame
    }
}
