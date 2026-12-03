import AppKit
import SwiftUI

/// 管理应用的普通窗口(设置、剪贴板查看器、各种编辑器)。
/// 本应用是 LSUIElement 代理应用,窗口弹出前必须先激活应用,否则会被其他应用盖住。
@MainActor
final class WindowCoordinator: NSObject, NSWindowDelegate {
    private final class WindowBox {
        weak var window: NSWindow?
    }

    /// 单例窗口(设置、查看器):再次打开时直接前置,而不是重复创建。
    private var singletons: [String: NSWindow] = [:]
    /// 编辑器等一次性窗口:由此处强引用,关闭时释放。
    private var transients: Set<NSWindow> = []

    func presentSingleton(id: String, title: String, content: @autoclosure () -> some View) {
        presentSingleton(id: id) { Self.hostedWindow(title: title, content: content()) }
    }

    /// 窗口由调用方创建(样式、尺寸、位置自行决定);这里负责单例复用与关闭后的清理。
    func presentSingleton(id: String, build: () -> NSWindow) {
        if let existing = singletons[id] {
            bringToFront(existing)
            return
        }
        let window = build()
        adopt(window)
        singletons[id] = window
        bringToFront(window)
    }

    func presentTransient(title: String, @ViewBuilder content: (_ close: @escaping () -> Void) -> some View) {
        let box = WindowBox()
        let window = Self.hostedWindow(title: title, content: content { box.window?.close() })
        adopt(window)
        box.window = window
        transients.insert(window)
        bringToFront(window)
    }

    func windowWillClose(_ notification: Notification) {
        guard let window = notification.object as? NSWindow else { return }
        transients.remove(window)
        singletons = singletons.filter { $0.value !== window }
    }

    // MARK: - Private

    private static func hostedWindow(title: String, content: some View) -> NSWindow {
        let controller = NSHostingController(rootView: content)
        let window = NSWindow(contentViewController: controller)
        window.title = title
        window.styleMask = [.titled, .closable]
        // 居中必须发生在尺寸确定之后,否则按零尺寸居中,窗口会偏到屏幕中线右侧
        window.setContentSize(controller.view.fittingSize)
        window.center()
        return window
    }

    /// 由本类持有生命周期:关闭后不随系统释放,并通过代理得知关闭时机。
    private func adopt(_ window: NSWindow) {
        window.isReleasedWhenClosed = false
        window.delegate = self
    }

    private func bringToFront(_ window: NSWindow) {
        NSApp.activate()
        window.makeKeyAndOrderFront(nil)
    }
}
