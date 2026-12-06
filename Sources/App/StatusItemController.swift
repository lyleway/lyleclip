import AppKit

/// 菜单栏图标:左键直接开关面板,右键(或按住 ⌃ 点击)展开菜单。
@MainActor
final class StatusItemController: NSObject, NSMenuDelegate {
    struct Actions {
        var togglePanel: () -> Void = {}
        var showPanel: () -> Void = {}
        var togglePause: () -> Void = {}
        var openViewer: () -> Void = {}
        var openSettings: () -> Void = {}
        var openUpdate: () -> Void = {}
        var quit: () -> Void = {}
    }

    /// 菜单项通过闭包响应,省去每个动作一个 @objc 方法。
    private final class ActionItem: NSMenuItem {
        private let handler: () -> Void

        init(title: String, keyEquivalent: String = "", handler: @escaping () -> Void) {
            self.handler = handler
            super.init(title: title, action: #selector(run), keyEquivalent: keyEquivalent)
            target = self
        }

        @available(*, unavailable)
        required init(coder: NSCoder) { fatalError("init(coder:) is not supported") }

        @objc private func run() { handler() }
    }

    private let statusItem: NSStatusItem
    private let menu = NSMenu()
    private let actions: Actions
    private let isPaused: () -> Bool
    private let isIconVisible: () -> Bool
    /// 有新版本时是它的版本号:图标上的小圆点、提示文字与菜单第一项都由它而来。
    private let availableVersion: () -> String?
    /// 系统(菜单栏设置、控制中心)可以单独隐藏某个应用的图标并记住这个选择,新建的图标会带着它。
    /// 首次 `refresh()` 会改写这个状态,所以要在创建时就读下来。
    let restoredAsHidden: Bool

    init(
        actions: Actions,
        isPaused: @escaping () -> Bool,
        isIconVisible: @escaping () -> Bool,
        availableVersion: @escaping () -> String?
    ) {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        statusItem = item
        restoredAsHidden = !item.isVisible
        self.actions = actions
        self.isPaused = isPaused
        self.isIconVisible = isIconVisible
        self.availableVersion = availableVersion
        super.init()
        menu.delegate = self
        if let button = item.button {
            button.target = self
            button.action = #selector(handleClick)
            // 左右键都在松开时响应:这时按下的过程已经结束,右键展开的菜单不会嵌套在它里面
            button.sendAction(on: [.leftMouseUp, .rightMouseUp])
        }
        updateAppearance()
    }

    /// 暂停状态、新版本或"显示菜单栏图标"设置变化后调用:图标样式、提示文字与是否显示都在这里一并更新。
    func refresh() {
        updateAppearance()
        statusItem.isVisible = isIconVisible()
    }

    private var presentation: StatusItemPresentation {
        StatusItemPresentation(isPaused: isPaused(), availableVersion: availableVersion())
    }

    private func updateAppearance() {
        let presentation = presentation
        statusItem.button?.image = StatusItemImage.make(symbolName: presentation.symbolName, showsBadge: presentation.showsUpdateBadge)
        statusItem.button?.toolTip = presentation.tooltip
    }

    @objc private func handleClick() {
        // 没有鼠标事件的触发(如辅助功能的"按下")按左键处理,保证面板总能打开
        let click = NSApp.currentEvent.map { StatusItemClick(eventType: $0.type, modifiers: $0.modifierFlags) } ?? .togglePanel
        switch click {
        case .togglePanel: actions.togglePanel()
        case .showMenu: showMenu()
        }
    }

    /// 菜单只在展开的这一刻挂到图标上:一直挂着的话,系统会让左键也变成弹菜单。
    private func showMenu() {
        statusItem.menu = menu
        statusItem.button?.performClick(nil)
        statusItem.menu = nil
    }

    // 每次展开前重建,暂停状态、新版本与本地化文案始终是最新的
    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        if let title = presentation.updateMenuTitle {
            menu.addItem(ActionItem(title: title, handler: actions.openUpdate))
            menu.addItem(.separator())
        }
        menu.addItem(ActionItem(title: String(localized: "Show Panel"), handler: actions.showPanel))
        menu.addItem(.separator())
        let pauseTitle = isPaused() ? String(localized: "Resume Recording") : String(localized: "Pause Recording")
        menu.addItem(ActionItem(title: pauseTitle, handler: actions.togglePause))
        menu.addItem(ActionItem(title: String(localized: "Pasteboard Viewer"), handler: actions.openViewer))
        menu.addItem(.separator())
        menu.addItem(ActionItem(title: String(localized: "Settings…"), keyEquivalent: ",", handler: actions.openSettings))
        menu.addItem(.separator())
        menu.addItem(ActionItem(title: String(localized: "Quit LyleClip"), keyEquivalent: "q", handler: actions.quit))
    }
}
