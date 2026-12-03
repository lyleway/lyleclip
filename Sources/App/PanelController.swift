import AppKit
import SwiftUI

/// 面板的生命周期:定位、显示/隐藏(含淡入淡出)、固定、键盘路由与预览窗口联动。
@MainActor
final class PanelController {
    private static let margin: CGFloat = 8
    private static let maxHeight: CGFloat = 720
    /// 唤出面板是高频操作,过渡必须短到不让人觉得在等。
    private static let fadeDuration: TimeInterval = 0.1

    private let model: PanelViewModel
    private let settings: SettingsStore
    /// 窗口对外只读:测试要检查它的层级与键盘焦点状态。
    let panel: FloatingPanel
    /// 替换面板落点的计算。测试把窗口放到屏幕之外,面板才不会闪现在用户眼前、抢走他正在输入的焦点。
    private let frameOverride: ((_ atCursor: Bool) -> NSRect)?
    private let preview = PreviewWindowController()
    private var keyMonitor: Any?
    private var resignObserver: NSObjectProtocol?
    private var activationObserver: NSObjectProtocol?
    private lazy var previewObservation = ObservationLoop(
        track: { [model] in
            _ = model.isPreviewing
            _ = model.selectedID
            _ = model.selectedCardFrame
        },
        onChange: { [weak self] in self?.refreshPreview() }
    )
    private lazy var pinObservation = ObservationLoop(
        track: { [model] in _ = model.isPinned },
        onChange: { [weak self] in self?.applyPin() }
    )
    private var isFadingOut = false
    /// 每次显示或隐藏递增:被后来的操作取代的淡出,其完成回调据此放弃 orderOut,
    /// 否则淡出途中再次唤出的面板会在动画结束时被关掉。
    private var transitionID = 0

    /// 逻辑上的可见性:淡出期间窗口还在屏幕上,但用户已经关掉了它。
    var isVisible: Bool { panel.isVisible && !isFadingOut }
    private var animatesTransitions: Bool { !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion }

    init(model: PanelViewModel, settings: SettingsStore, frameOverride: ((_ atCursor: Bool) -> NSRect)? = nil) {
        self.model = model
        self.settings = settings
        self.frameOverride = frameOverride
        panel = FloatingPanel(rootView: PanelView(model: model))
        // 点击其他应用或打开其他窗口,面板失去 key 状态时自动收起(固定的面板除外)
        resignObserver = NotificationCenter.default.addObserver(
            forName: NSWindow.didResignKeyNotification, object: panel, queue: .main
        ) { [weak self] _ in
            MainActor.assumeIsolated { self?.dismiss() }
        }
        // 固定的面板常驻屏幕:用户去系统设置授权后回到原应用时,提示条要跟着消失,不必等下一次唤出面板
        activationObserver = NSWorkspace.shared.notificationCenter.addObserver(
            forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main
        ) { [weak self] _ in
            MainActor.assumeIsolated { self?.refreshAccessibilityHintWhileShowing() }
        }
        pinObservation.start()
    }

    /// 提示条还挂着时才重新检查权限:没有提示条的面板不用为每次应用切换多问一次系统。
    private func refreshAccessibilityHintWhileShowing() {
        guard isVisible, model.needsAccessibilityGrant else { return }
        model.refreshAccessibilityHint()
    }

    /// 快捷键与菜单栏图标:面板不在屏幕上就唤出,在就收起。固定的面板不会被收起,没有键盘焦点时再按一次把焦点带回来,有焦点时还给原应用。
    func toggle(atCursor: Bool) {
        if !isVisible || (model.isPinned && !panel.isKeyWindow) {
            show(atCursor: atCursor)
        } else {
            dismiss()
        }
    }

    func show(atCursor: Bool) {
        transitionID += 1
        isFadingOut = false
        model.prepareForShow()
        // 固定的面板留在用户放的位置,再次唤出只是把键盘焦点带回来
        if !(model.isPinned && panel.isVisible) {
            panel.setFrame(frameOverride?(atCursor) ?? frame(atCursor: atCursor), display: true)
        }
        // 全新显示从透明开始;淡出途中被重新唤出则从当前透明度继续淡入
        if !panel.isVisible, animatesTransitions { panel.alphaValue = 0 }
        panel.makeKeyAndOrderFront(nil)
        panel.invalidateShadow()
        installKeyMonitor()
        previewObservation.start()
        animateAlpha(to: 1)
    }

    /// 用户离开面板:点击别处、Esc、粘贴、拷贝、打开别的窗口。普通面板就此收起;固定的面板留在屏幕上,只把键盘焦点还给原应用。
    /// 粘贴路径必须传 `animated: false`:合成的 ⌘V 会发给当前 key 窗口,面板还在淡出或仍是 key 窗口就会把它截走。
    func dismiss(animated: Bool = true) {
        if model.isPinned { yieldKeyFocus() } else { hide(animated: animated) }
    }

    /// 窗口离开屏幕时 AppKit 把 key 状态交回原应用;随即放回原处,`becomesKeyOnlyIfNeeded` 保证它不会自己再成为 key 窗口。
    private func yieldKeyFocus() {
        guard panel.isKeyWindow else { return }
        panel.orderOut(nil)
        panel.orderFrontRegardless()
    }

    /// 固定的面板长时间留在屏幕上:放在普通浮动层,不盖住系统弹窗与别的应用的模态面板。
    /// 取消固定后面板又是"失去键盘焦点就收起",此刻若没有焦点要先拿回来,否则点别处不会有失焦通知,面板就收不掉了。
    private func applyPin() {
        panel.level = model.isPinned ? .floating : .statusBar
        if !model.isPinned, panel.isVisible, !panel.isKeyWindow { panel.makeKey() }
    }

    private func hide(animated: Bool) {
        guard panel.isVisible, !(isFadingOut && animated) else { return }
        removeKeyMonitor()
        previewObservation.stop()
        model.isPreviewing = false
        preview.hide()
        transitionID += 1
        let id = transitionID
        guard animated, animatesTransitions else {
            finishHiding()
            return
        }
        isFadingOut = true
        animateAlpha(to: 0) { [weak self] in
            guard let self, transitionID == id else { return }
            finishHiding()
        }
    }

    /// 窗口真正离开屏幕,并复位透明度,下次显示从确定的状态开始。
    private func finishHiding() {
        panel.orderOut(nil)
        panel.alphaValue = 1
        isFadingOut = false
    }

    private func animateAlpha(to alpha: CGFloat, completion: (@MainActor () -> Void)? = nil) {
        guard animatesTransitions else {
            panel.alphaValue = alpha
            completion?()
            return
        }
        NSAnimationContext.runAnimationGroup { context in
            context.duration = Self.fadeDuration
            context.timingFunction = CAMediaTimingFunction(name: alpha > 0 ? .easeOut : .easeIn)
            panel.animator().alphaValue = alpha
        } completionHandler: {
            // AppKit 在主线程调用动画完成回调,但 SDK 没有标注主 actor
            MainActor.assumeIsolated { completion?() }
        }
    }

    // MARK: - 定位

    private func frame(atCursor: Bool) -> NSRect {
        let mouse = NSEvent.mouseLocation
        let screen = NSScreen.screens.first { $0.frame.contains(mouse) } ?? NSScreen.main ?? NSScreen.screens[0]
        let visible = screen.visibleFrame
        let height = min(visible.height - 2 * Self.margin, Self.maxHeight)
        let size = NSSize(width: Theme.panelWidth, height: height)

        var origin: NSPoint
        if atCursor {
            // 光标落在面板顶部附近,方便鼠标直接移到第一张卡片
            origin = NSPoint(x: mouse.x - size.width / 2, y: mouse.y - size.height + 40)
        } else {
            let x = settings.settings.placement == .left ? visible.minX + Self.margin : visible.maxX - Self.margin - size.width
            origin = NSPoint(x: x, y: visible.maxY - Self.margin - size.height)
        }
        origin.x = min(max(origin.x, visible.minX + Self.margin), visible.maxX - size.width - Self.margin)
        origin.y = min(max(origin.y, visible.minY + Self.margin), visible.maxY - size.height - Self.margin)
        return NSRect(origin: origin, size: size)
    }

    // MARK: - 预览联动

    private func refreshPreview() {
        guard let payload = model.previewPayload() else {
            preview.hide()
            return
        }
        // 拷贝按钮按用户设置的默认粘贴方式放进剪贴板,返回是否成功
        let actions = PreviewActions(copy: { [model, item = payload.item] in model.copy([item]) })
        preview.show(
            payload: payload, actions: actions, panelFrame: panel.frame,
            cardFrame: model.selectedCardFrame, placement: settings.settings.placement
        )
    }

    // MARK: - 键盘

    private func installKeyMonitor() {
        guard keyMonitor == nil else { return }
        // 本地监视器总在主线程回调;assumeIsolated 要求返回值 Sendable,所以只返回 Bool 而不是 NSEvent
        keyMonitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            let handled = MainActor.assumeIsolated { self?.handleIfFromPanel(event) ?? false }
            return handled ? nil : event
        }
    }

    private func removeKeyMonitor() {
        if let keyMonitor { NSEvent.removeMonitor(keyMonitor) }
        keyMonitor = nil
    }

    private func handleIfFromPanel(_ event: NSEvent) -> Bool {
        guard event.window === panel, panel.firstResponder?.isComposingText != true else { return false }
        return handle(event)
    }

    /// 返回 true 表示事件已处理,不再交给搜索框。
    private func handle(_ event: NSEvent) -> Bool {
        let context = PanelKeyboard.Context(columns: model.columns, searchIsEmpty: model.searchText.isEmpty)
        guard let command = PanelKeyboard.command(
            keyCode: event.keyCode, characters: event.charactersIgnoringModifiers, modifiers: event.modifierFlags, context: context
        ) else { return false }
        model.perform(command)
        return true
    }
}
