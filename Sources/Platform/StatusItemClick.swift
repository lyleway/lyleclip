import AppKit

/// 菜单栏图标上的一次点击想做什么。
/// 左键直接开关面板;右键或按住 ⌃ 点击(macOS 通行的次要点击)才展开菜单,
/// 这样暂停记录、设置、退出等面板之外的入口仍然一步可达。从事件到意图的映射是纯函数,可以脱离菜单栏测试。
enum StatusItemClick: Equatable {
    case togglePanel
    case showMenu

    init(eventType: NSEvent.EventType, modifiers: NSEvent.ModifierFlags) {
        let isSecondaryButton = eventType == .rightMouseDown || eventType == .rightMouseUp
        self = isSecondaryButton || modifiers.contains(.control) ? .showMenu : .togglePanel
    }
}
