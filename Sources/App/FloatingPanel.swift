import AppKit
import SwiftUI

/// 浮动面板窗口:不激活本应用(保持原应用的焦点与选区),但可以成为 key 窗口以接收搜索输入。
/// 窗口只在被唤出或用户点进搜索框时成为 key:固定在屏幕上的面板,点卡片、点按钮不会把键盘焦点从原应用手里抢走。
final class FloatingPanel: NSPanel {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { false }

    init(rootView: some View) {
        super.init(
            contentRect: .zero,
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        isFloatingPanel = true
        becomesKeyOnlyIfNeeded = true
        level = .statusBar
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        isOpaque = false
        backgroundColor = .clear
        hasShadow = true
        hidesOnDeactivate = false
        isReleasedWhenClosed = false
        animationBehavior = .none
        contentView = Self.makeContentView(rootView: rootView)
    }

    /// 毛玻璃背景 + 圆角裁剪,SwiftUI 内容放在其上并保持透明。
    private static func makeContentView(rootView: some View) -> NSView {
        let effect = NSVisualEffectView()
        effect.material = .popover
        effect.blendingMode = .behindWindow
        effect.state = .active
        effect.wantsLayer = true
        effect.layer?.cornerRadius = Theme.panelCornerRadius
        effect.layer?.cornerCurve = .continuous
        effect.layer?.masksToBounds = true

        let hosting = PanelHostingView(rootView: rootView)
        hosting.sizingOptions = []
        hosting.translatesAutoresizingMaskIntoConstraints = false
        effect.addSubview(hosting)
        NSLayoutConstraint.activate([
            hosting.leadingAnchor.constraint(equalTo: effect.leadingAnchor),
            hosting.trailingAnchor.constraint(equalTo: effect.trailingAnchor),
            hosting.topAnchor.constraint(equalTo: effect.topAnchor),
            hosting.bottomAnchor.constraint(equalTo: effect.bottomAnchor),
        ])
        return effect
    }
}

/// SwiftUI 内容的承载视图。AppKit 询问被点中的视图"要不要让面板成为 key 窗口":
/// 搜索框是 AppKit 的文本框,自己回答"要";卡片、按钮、标签都画在这个视图上,一律回答"不要",
/// 否则点一下按钮就把键盘焦点从用户正在打字的应用手里抢走了。
private final class PanelHostingView<Content: View>: NSHostingView<Content> {
    override var needsPanelToBecomeKey: Bool { false }
}
