import AppKit
import SwiftUI

/// 把真实的鼠标事件送进应用的事件分发,用来测试 SwiftUI 手势(点击次数、修饰键都来自真实事件)。
/// 窗口放在所有屏幕之外:对窗口服务器它是"可见"的,所以能收到事件;用户看不到它,也不会被抢走焦点。
@MainActor
final class OffscreenMouseRig {
    /// 内容所在的窗口类型。
    enum Host {
        /// 能成为 key 窗口的无边框窗口。无边框窗口默认不能成为 key,收不到第一次点击,所以这里改成可以。
        case keyableWindow
        /// 预览气泡所用的窗口:永远不是 key 窗口,点击必须不靠 key 状态也能生效。
        case detailPanel
    }

    private final class KeyableWindow: NSWindow {
        override var canBecomeKey: Bool { true }
    }

    private static let farOffscreen = NSPoint(x: -30_000, y: -30_000)
    /// 按下之后、松开之前运行循环要转的时间。加上 `quietPeriod`,一次点击按住约 0.1 秒,与真人相仿。
    private static let pressDuration: TimeInterval = 0.05
    private static let gapBetweenClicks: TimeInterval = 0.15
    private static let quietPeriod: TimeInterval = 0.05

    private let window: NSWindow
    private let hosting: NSView
    private let size: CGSize
    private var eventNumber = 0

    init<Content: View>(_ content: Content, size: CGSize, host: Host = .keyableWindow) {
        NSApplication.shared.setActivationPolicy(.accessory)
        self.size = size
        // 内容贴着左上角:点击坐标的原点也在左上角,这样不必推算内容在窗口里居中后的偏移
        hosting = NSHostingView(rootView: content.frame(width: size.width, height: size.height, alignment: .topLeading))
        hosting.frame = CGRect(origin: .zero, size: size)
        switch host {
        case .keyableWindow:
            precondition(KeyWindowLock.isHeld, "窗口要成为 key,测试必须带 .keyWindow 特性,否则会和别的测试抢键盘焦点")
            window = KeyableWindow(contentRect: hosting.frame, styleMask: .borderless, backing: .buffered, defer: false)
            window.contentView = hosting
            window.setFrameOrigin(Self.farOffscreen)
            window.makeKeyAndOrderFront(nil)
        case .detailPanel:
            window = DetailPanel()
            window.contentView = hosting
            window.setFrame(NSRect(origin: Self.farOffscreen, size: size), display: true)
            window.orderFrontRegardless()
        }
        settle()
    }

    /// 把真实事件送给一个已经在屏幕上(或屏幕之外)的窗口,窗口要不要因此成为 key 由它自己决定;坐标原点是内容区左上角。
    init(attachedTo window: NSWindow) {
        NSApplication.shared.setActivationPolicy(.accessory)
        guard let content = window.contentView else { preconditionFailure("窗口没有内容视图,没有地方可点") }
        self.window = window
        hosting = content
        size = content.bounds.size
    }

    var isKeyWindow: Bool { window.isKeyWindow }

    func close() { window.orderOut(nil) }

    /// 内容此刻的样子。点击之后界面是否真的变了,看它最直接。
    func pixels() -> NSBitmapImageRep? {
        guard let rep = hosting.bitmapImageRepForCachingDisplay(in: hosting.bounds) else { return nil }
        hosting.cacheDisplay(in: hosting.bounds, to: rep)
        return rep
    }

    /// 在内容区的 `point`(原点在左上角)处点击;`count` 为 2 时依次送出第一下和第二下点击,点击次数与系统双击时一致。
    /// 按下与松开之间让运行循环转一会儿:按下和松开在同一圈里连着送达时,SwiftUI 在视图刚创建后的第一次点击里
    /// 还没登记完按下就收到了松开,这一下点击不会触发(机器忙时大半如此)。
    /// 两下之间留出真人双击的间隔,界面在第一下之后发生的变化(滚动、重新布局)赶得上第二下。
    func click(at point: CGPoint, count: Int = 1, modifiers: NSEvent.ModifierFlags = []) {
        let location = NSPoint(x: point.x, y: size.height - point.y)
        for clickCount in 1...count {
            post(.leftMouseDown, at: location, clickCount: clickCount, modifiers: modifiers)
            dispatchPendingEvents()
            RunLoop.current.spin(for: Self.pressDuration)
            post(.leftMouseUp, at: location, clickCount: clickCount, modifiers: modifiers)
            dispatchPendingEvents()
            if clickCount < count { RunLoop.current.spin(for: Self.gapBetweenClicks) }
        }
    }

    /// 点进一个文本框。文本框收到按下后进入自己的鼠标跟踪循环,等到松开事件才返回:
    /// 松开必须在按下被分发之前就排进队列,否则跟踪循环永远等不到它,整个测试进程卡死。
    func clickIntoTextField(at point: CGPoint) {
        let location = NSPoint(x: point.x, y: size.height - point.y)
        post(.leftMouseDown, at: location, clickCount: 1, modifiers: [])
        post(.leftMouseUp, at: location, clickCount: 1, modifiers: [])
        dispatchPendingEvents()
    }

    /// 让界面在几个运行循环周期里完成布局与滚动;状态变化落到界面上之后才能读到新的位置。
    func settle() {
        for _ in 0..<4 {
            hosting.layoutSubtreeIfNeeded()
            RunLoop.current.spin(for: 0.12)
        }
    }

    // MARK: - Private

    private func post(_ type: NSEvent.EventType, at location: NSPoint, clickCount: Int, modifiers: NSEvent.ModifierFlags) {
        eventNumber += 1
        guard let event = NSEvent.mouseEvent(
            with: type, location: location, modifierFlags: modifiers, timestamp: ProcessInfo.processInfo.systemUptime,
            windowNumber: window.windowNumber, context: nil, eventNumber: eventNumber, clickCount: clickCount,
            pressure: type == .leftMouseUp ? 0 : 1
        ) else { return }
        NSApp.postEvent(event, atStart: false)
    }

    /// 与应用主循环一样先出队再分发:`currentEvent` 只有这样才会指向正在处理的事件。
    /// 最后一个事件之后再留一段安静期,SwiftUI 在事件之后才执行的后续工作(按钮动作、滚动)在这期间完成。
    private func dispatchPendingEvents() {
        var lastActivity = Date()
        while Date().timeIntervalSince(lastActivity) < Self.quietPeriod {
            if let event = NSApp.nextEvent(matching: .any, until: Date(timeIntervalSinceNow: 0.01), inMode: .default, dequeue: true) {
                NSApp.sendEvent(event)
                lastActivity = Date()
            }
        }
    }
}
