import AppKit
import Testing

/// 真实的设置窗口(不显示)。切换标签页后尺寸、标题是同步更新的,与显示时一致。
@MainActor
struct SettingsWindowFixture {
    /// 高到任何一页都不会被限高。
    static let tallArea = NSRect(x: 0, y: 0, width: 1600, height: 2400)
    /// 小笔记本的可用区域(不含菜单栏与 Dock):较高的几页放不下,需要页内滚动。
    static let laptopArea = NSRect(x: 0, y: 0, width: 1280, height: 720)

    let store = SettingsStore(defaults: makeIsolatedDefaults())
    let actions: SettingsActions
    let window: NSWindow
    let tabs: SettingsTabsController

    init(area: NSRect, actions: SettingsActions = SettingsActions()) throws {
        _ = NSApplication.shared
        self.actions = actions
        window = SettingsWindow.make(store: store, actions: actions, in: area)
        tabs = try #require(window.contentViewController as? SettingsTabsController)
    }

    func select(_ pane: SettingsPane) {
        guard let index = SettingsPane.allCases.firstIndex(of: pane) else { return }
        tabs.selectedTabViewItemIndex = index
        window.layoutIfNeeded()
    }

    /// 窗口内容区(不含标题栏与工具栏)的高度。
    var contentHeight: CGFloat { window.contentView?.frame.height ?? 0 }

    /// 当前页的滚动视图(表单页由它承载);关于页没有。
    private var scrollView: NSScrollView? {
        guard tabs.tabViewItems.indices.contains(tabs.selectedTabViewItemIndex) else { return nil }
        return tabs.tabViewItems[tabs.selectedTabViewItemIndex].viewController?.view.firstDescendant(ofType: NSScrollView.self)
    }

    /// 当前页在滚动区域里看不到的内容高度:大于 0 说明有内容被截掉,要滚动才看得到。
    var hiddenContentHeight: CGFloat {
        guard let scrollView else { return 0 }
        return (scrollView.documentView?.frame.height ?? 0) - scrollView.contentView.bounds.height
    }
}

private extension NSView {
    func firstDescendant<T: NSView>(ofType type: T.Type) -> T? {
        if let match = self as? T { return match }
        for subview in subviews {
            if let match = subview.firstDescendant(ofType: type) { return match }
        }
        return nil
    }
}

/// 设置窗口:每页内容完整可见,窗口高度跟随当前页,并且始终落在屏幕可用区域内。
@MainActor
@Suite(.serialized) struct SettingsWindowTests {
    @Test func everyPageIsShownInFullInAWindowThatFitsIt() throws {
        let fixture = try SettingsWindowFixture(area: SettingsWindowFixture.tallArea)
        var contentHeights: [SettingsPane: CGFloat] = [:]
        for pane in SettingsPane.allCases {
            fixture.select(pane)
            contentHeights[pane] = fixture.contentHeight
            #expect(fixture.hiddenContentHeight <= 0.5, "\(pane.title) 页有 \(fixture.hiddenContentHeight) 点内容被截掉")
            #expect(abs(fixture.contentHeight - fixture.tabs.selectedPageSize.height) < 1, "\(pane.title) 页的窗口高度与内容不符")
            #expect(fixture.window.title == pane.title)
        }
        #expect((contentHeights[.about] ?? 0) < (contentHeights[.general] ?? 0), "内容少的页不该和内容多的页一样高")
    }

    @Test func windowStaysInsideASmallScreenAndTallPagesScrollInstead() throws {
        let area = SettingsWindowFixture.laptopArea
        let fixture = try SettingsWindowFixture(area: area)
        let top = fixture.window.frame.maxY
        for pane in SettingsPane.allCases {
            fixture.select(pane)
            let frame = fixture.window.frame
            #expect(area.contains(frame), "\(pane.title) 页的窗口超出了可用区域: \(frame)")
            #expect(abs(frame.maxY - top) < 0.5, "\(pane.title) 页切换时窗口上沿动了")
            #expect(abs(frame.midX - area.midX) < 1, "\(pane.title) 页的窗口没有水平居中")
            #expect(frame.width == SettingsTabsController.contentWidth)
        }

        fixture.select(.exclusions)
        #expect(fixture.hiddenContentHeight > 100, "放不下的页应当在页内滚动")
        #expect(fixture.window.frame.minY - area.minY < 40, "放不下的页应当占满可用高度")
    }

    @Test func windowGrowsWhenAPageGainsContent() throws {
        let fixture = try SettingsWindowFixture(area: SettingsWindowFixture.tallArea)
        fixture.select(.general)
        let before = fixture.window.frame

        // 隐藏菜单栏图标后,通用页会多出一段"如何找回"的说明
        fixture.store.settings.showsMenuBarIcon = false
        for _ in 0..<10 where fixture.window.frame.height == before.height {
            RunLoop.current.run(until: Date().addingTimeInterval(0.05))
            fixture.window.layoutIfNeeded()
        }

        #expect(fixture.window.frame.height > before.height + 10, "新增的说明没有被窗口容纳")
        #expect(abs(fixture.window.frame.maxY - before.maxY) < 0.5, "窗口上沿不该移动")
    }

    @Test func theShortcutsPageHoldsTheCommandLineToolRowInFull() throws {
        let plain = try SettingsWindowFixture(area: SettingsWindowFixture.tallArea)
        let withTool = try SettingsWindowFixture(
            area: SettingsWindowFixture.tallArea, actions: SettingsActions(commandLineTool: try InstallerFixture.make().installer)
        )
        plain.select(.shortcuts)
        withTool.select(.shortcuts)
        #expect(withTool.hiddenContentHeight <= 0.5, "快捷键页有 \(withTool.hiddenContentHeight) 点内容被截掉")
        #expect(withTool.contentHeight > plain.contentHeight + 20, "命令行工具这一项没有给窗口增加高度")
    }

    @Test func everyPageHasAToolbarSymbol() {
        for pane in SettingsPane.allCases {
            #expect(NSImage(systemSymbolName: pane.symbolName, accessibilityDescription: nil) != nil, "\(pane.title) 页的图标不存在")
        }
    }
}
