import AppKit
import SwiftUI

/// 空格预览:紧贴面板另一侧的气泡窗口,箭头指向被选中的卡片。窗口不抢焦点,里面的按钮可以直接点击。
@MainActor
final class PreviewWindowController {
    /// 箭头中心到气泡卡片上沿的距离。气泡上沿因此比被选中卡片的中线高出同样多,箭头正对那张卡片。
    static let defaultArrowOffset: CGFloat = 40
    /// 气泡的箭头尖到面板的距离。
    static let gapToPanel: CGFloat = 6

    private let window = DetailPanel()
    private let visibleFrame: VisibleFrameProvider
    private var hosting: NSHostingView<PreviewBubbleView>?

    init(visibleFrame: @escaping VisibleFrameProvider = NSScreen.visibleFrame(near:)) {
        self.visibleFrame = visibleFrame
    }

    func hide() {
        window.orderOut(nil)
    }

    func show(payload: PreviewPayload, actions: PreviewActions, panelFrame: NSRect, cardFrame: CGRect?, placement: PanelPlacement) {
        let onRight = placement == .right
        // 气泡尺寸只取决于内容,先用默认箭头位置量出尺寸,再算位置与最终箭头高度
        let size = makeHosting(payload, actions: actions, onRight: onRight, arrowY: Self.defaultArrowOffset).fittingSize
        let screenFrame = visibleFrame(panelFrame) ?? panelFrame

        let cardMidY = cardFrame.map { panelFrame.maxY - $0.midY } ?? panelFrame.maxY - Self.defaultArrowOffset
        let inset = PreviewDetailView.shadowInset
        let desiredTop = cardMidY + inset + Self.defaultArrowOffset
        let top = min(max(desiredTop, screenFrame.minY + size.height - inset), screenFrame.maxY + inset)
        let arrowY = top - cardMidY - inset

        let x = onRight
            ? panelFrame.minX - size.width + inset - Self.gapToPanel
            : panelFrame.maxX - inset + Self.gapToPanel
        makeHosting(payload, actions: actions, onRight: onRight, arrowY: arrowY)
        let frame = NSRect(x: x, y: top - size.height, width: size.width, height: size.height)
        window.setFrame(frame, display: true)
        window.orderFrontRegardless()
    }

    @discardableResult
    private func makeHosting(_ payload: PreviewPayload, actions: PreviewActions, onRight: Bool, arrowY: CGFloat) -> NSHostingView<PreviewBubbleView> {
        let view = PreviewBubbleView(payload: payload, arrowOnTrailingEdge: onRight, arrowCenterY: arrowY, actions: actions)
        if let hosting {
            hosting.rootView = view
            return hosting
        }
        let created = NSHostingView(rootView: view)
        window.contentView = created
        hosting = created
        return created
    }
}
