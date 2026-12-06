import AppKit
import SwiftUI

/// 设置窗口里的标签页。
enum SettingsPane: CaseIterable {
    case general, shortcuts, exclusions, storage, about

    var title: String {
        switch self {
        case .general: String(localized: "General")
        case .shortcuts: String(localized: "Shortcuts")
        case .exclusions: String(localized: "Exclusions")
        case .storage: String(localized: "Storage")
        case .about: String(localized: "About")
        }
    }

    var symbolName: String {
        switch self {
        case .general: "gearshape"
        case .shortcuts: "keyboard"
        case .exclusions: "eye.slash"
        case .storage: "internaldrive"
        case .about: "info.circle"
        }
    }

    @MainActor @ViewBuilder
    func content(store: SettingsStore, actions: SettingsActions) -> some View {
        switch self {
        case .general: GeneralSettingsTab(store: store)
        case .shortcuts: ShortcutsSettingsTab(store: store, commandLineTool: actions.commandLineTool)
        case .exclusions: ExclusionSettingsTab(store: store)
        case .storage: StorageSettingsTab(store: store, actions: actions)
        case .about: AboutSettingsTab(store: store, updates: actions.updates)
        }
    }
}

/// 设置窗口的内容:工具栏式标签页。各页内容高低不一,窗口高度因此跟随当前页(切换、页内内容变化时都会调整);
/// 内容高于 `maxContentHeight`(屏幕放不下)的页自己滚动,而不是把窗口撑出屏幕。
@MainActor
final class SettingsTabsController: NSTabViewController {
    static let contentWidth: CGFloat = 520

    init(store: SettingsStore, actions: SettingsActions, maxContentHeight: CGFloat) {
        super.init(nibName: nil, bundle: nil)
        tabStyle = .toolbar
        for pane in SettingsPane.allCases {
            let page = NSHostingController(
                rootView: pane.content(store: store, actions: actions)
                    .frame(width: Self.contentWidth)
                    .frame(maxHeight: maxContentHeight)
            )
            // 页面把自己需要的尺寸告诉标签页控制器,窗口大小据此调整
            page.sizingOptions = [.preferredContentSize]
            // 工具栏式标签页的窗口标题取自当前页的标题
            page.title = pane.title
            let item = NSTabViewItem(viewController: page)
            item.label = pane.title
            item.image = NSImage(systemSymbolName: pane.symbolName, accessibilityDescription: nil)
            addTabViewItem(item)
        }
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) is not supported") }

    /// 当前页内容需要的尺寸,要等视图完成布局后才有值。
    var selectedPageSize: CGSize {
        guard tabViewItems.indices.contains(selectedTabViewItemIndex) else { return .zero }
        return tabViewItems[selectedTabViewItemIndex].viewController?.preferredContentSize ?? .zero
    }
}

@MainActor
enum SettingsWindow {
    /// 窗口上沿到可用区域上沿的距离。切换标签页时窗口上沿保持不动、只有下沿移动,
    /// 所以上沿固定在这里,最高的一页也能完整放进屏幕。
    private static let topMargin: CGFloat = 40
    /// 标题栏与工具栏占用的高度(实测约 88)加上窗口下沿的留白。
    private static let chromeAndBottomMargin: CGFloat = 112
    private static let minimumContentHeight: CGFloat = 320

    /// 一页内容在可用区域里最多能有多高。
    private static func maxContentHeight(inAreaOfHeight height: CGFloat) -> CGFloat {
        max(height - topMargin - chromeAndBottomMargin, minimumContentHeight)
    }

    /// `area` 是窗口可以使用的屏幕区域(不含菜单栏与 Dock)。窗口在其中水平居中。
    static func make(store: SettingsStore, actions: SettingsActions, in area: NSRect) -> NSWindow {
        let tabs = SettingsTabsController(
            store: store, actions: actions, maxContentHeight: maxContentHeight(inAreaOfHeight: area.height)
        )
        let window = NSWindow(contentViewController: tabs)
        window.styleMask = [.titled, .closable]
        // 显示之前就定好尺寸与位置,窗口出现时不会再跳动
        window.layoutIfNeeded()
        window.setContentSize(tabs.selectedPageSize)
        window.setFrameTopLeftPoint(NSPoint(x: area.midX - window.frame.width / 2, y: area.maxY - topMargin))
        return window
    }
}
