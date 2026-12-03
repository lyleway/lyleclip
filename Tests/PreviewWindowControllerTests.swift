import AppKit
import Testing

/// 预览气泡用真实的窗口和 SwiftUI 内容来测。窗口放在所有屏幕之外:测试读得到几何,用户看不到窗口。
@MainActor
private enum DetailWindows {
    static let screen = NSRect(x: -30_000, y: -30_000, width: 1_440, height: 900)
    static let visibleFrame: VisibleFrameProvider = { _ in DetailWindows.screen }

    /// 靠屏幕一侧、顶部留出一段距离的面板。
    static func panel(on placement: PanelPlacement, bottomAligned: Bool = false) -> NSRect {
        let size = NSSize(width: 300, height: 700)
        let x = placement == .right ? screen.maxX - 8 - size.width : screen.minX + 8
        return NSRect(origin: NSPoint(x: x, y: screen.minY + (bottomAligned ? 0 : 100)), size: size)
    }

    /// 屏幕上此刻可见的详情窗口。
    static func visiblePanels() -> Set<DetailPanel> {
        let app = NSApplication.shared
        app.setActivationPolicy(.accessory)
        return Set(app.windows.compactMap { $0 as? DetailPanel }.filter(\.isVisible))
    }

    /// 窗口去掉四周的阴影边距就是气泡(含箭头占的那一侧,箭头尖正好落在边上)。
    static func bubble(of window: NSWindow) -> NSRect {
        window.frame.insetBy(dx: PreviewDetailView.shadowInset, dy: PreviewDetailView.shadowInset)
    }

    /// 窗口大小来自 SwiftUI 的实际排版,可能带小数;比较位置时留出半个点的误差,远小于任何一处布局逻辑的偏差。
    static func isClose(_ a: CGFloat, _ b: CGFloat) -> Bool { abs(a - b) < 0.5 }
}

@MainActor
@Suite struct PreviewWindowControllerTests {
    /// 显示气泡并返回它的窗口。控制器不对外给出窗口,按显示前后多出来的那一个找。
    private func show(
        on placement: PanelPlacement, panel: NSRect? = nil, selectedCard: CGRect? = nil, text: String = "a"
    ) throws -> (controller: PreviewWindowController, panel: NSRect, window: DetailPanel) {
        let (model, _) = try makePanelModel(["a"])
        let payload = PreviewPayload(item: try model.item("a"), text: text, imageURL: nil)
        let controller = PreviewWindowController(visibleFrame: DetailWindows.visibleFrame)
        let panel = panel ?? DetailWindows.panel(on: placement)
        let before = DetailWindows.visiblePanels()
        controller.show(payload: payload, actions: PreviewActions(), panelFrame: panel, cardFrame: selectedCard, placement: placement)
        let opened = DetailWindows.visiblePanels().subtracting(before)
        #expect(opened.count == 1)
        return (controller, panel, try #require(opened.first))
    }

    @Test(arguments: [PanelPlacement.right, .left])
    func theBubbleSitsOnTheFreeSideOfThePanelWithItsArrowPointingAtIt(placement: PanelPlacement) throws {
        let (controller, panel, window) = try show(on: placement)
        defer { controller.hide() }

        let bubble = DetailWindows.bubble(of: window)
        let distance = placement == .right ? panel.minX - bubble.maxX : bubble.minX - panel.maxX
        #expect(DetailWindows.isClose(distance, PreviewWindowController.gapToPanel), "箭头尖与面板之间只隔着固定的间距")
    }

    @Test func theBubbleLinesUpWithTheSelectedCard() throws {
        let selected = CGRect(x: 0, y: 200, width: 280, height: 60)
        let (controller, panel, window) = try show(on: .right, selectedCard: selected)
        defer { controller.hide() }

        let cardMidY = panel.maxY - selected.midY
        #expect(DetailWindows.isClose(DetailWindows.bubble(of: window).maxY - cardMidY, PreviewWindowController.defaultArrowOffset))
    }

    @Test func theBubbleStaysOnScreenWhenTheSelectedCardIsAtTheBottom() throws {
        let panel = DetailWindows.panel(on: .right, bottomAligned: true)
        let (controller, _, window) = try show(on: .right, panel: panel, selectedCard: CGRect(x: 0, y: 640, width: 280, height: 60))
        defer { controller.hide() }

        #expect(DetailWindows.bubble(of: window).minY >= DetailWindows.screen.minY - 0.5)
    }

    /// 长文本的气泡高度封顶,滚动在气泡里进行:气泡不会长出屏幕,也不会拿走面板的键盘焦点。
    @Test func aBubbleWithLongTextIsCappedAtTheViewportAndNeverBecomesKey() throws {
        let (controller, _, window) = try show(on: .right, text: RenderCorpus.shortLines.text(characters: 200_000))
        defer { controller.hide() }
        let (shortController, _, shortWindow) = try show(on: .right, text: "a")
        defer { shortController.hide() }

        let extra = window.frame.height - shortWindow.frame.height
        #expect(extra > PreviewDetailView.maxContentHeight / 2, "长文本的气泡比一行文本的高出一大截")
        #expect(window.frame.height < DetailWindows.screen.height)
        #expect(!window.isKeyWindow)
    }

    @Test func hidingTakesTheBubbleOffScreen() throws {
        let (controller, _, window) = try show(on: .right)
        #expect(window.isVisible)

        controller.hide()

        #expect(!window.isVisible)
    }
}
