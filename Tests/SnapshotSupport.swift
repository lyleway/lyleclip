import AppKit
import SwiftUI

enum SnapshotError: Error {
    case bitmapUnavailable(String)
    case encodingFailed(String)
}

/// 离屏渲染:真实的 NSHostingView 放进不显示的窗口,再用 cacheDisplay 取位图。
/// 不用 ImageRenderer:它无法绘制 AppKit 承载的控件(TextField、Menu、ScrollView 内容会变成占位符)。
@MainActor
enum Snapshot {
    static let scale = 2

    static var outputDirectory: URL {
        let path = ProcessInfo.processInfo.environment["SNAPSHOT_DIR"] ?? NSTemporaryDirectory()
        return URL(fileURLWithPath: path, isDirectory: true)
    }

    @discardableResult
    static func render<Content: View>(
        _ content: Content,
        size: CGSize,
        dark: Bool = false,
        name: String
    ) throws -> NSBitmapImageRep {
        let host = OffscreenHost(content, size: size, dark: dark)
        host.settle()
        return try host.snapshot(name: name)
    }
}

/// 不显示的窗口里的真实 SwiftUI 视图。渲染前后都能继续修改模型,用来测试"视图出现后才触发"的行为(onAppear、onChange)。
@MainActor
final class OffscreenHost {
    private let window: NSWindow
    private let hosting: NSView
    private let size: CGSize

    init<Content: View>(_ content: Content, size: CGSize, dark: Bool = false) {
        _ = NSApplication.shared
        let hosting = NSHostingView(rootView: content.frame(width: size.width, height: size.height))
        hosting.frame = CGRect(origin: .zero, size: size)
        window = NSWindow(contentRect: hosting.frame, styleMask: .borderless, backing: .buffered, defer: false)
        window.appearance = NSAppearance(named: dark ? .darkAqua : .aqua)
        window.contentView = hosting
        self.hosting = hosting
        self.size = size
    }

    /// 多轮布局并让 runloop 转几圈,等 SwiftUI 的 .task(异步缩略图)、onAppear 与焦点动画落定。
    func settle() {
        for _ in 0..<4 {
            hosting.layoutSubtreeIfNeeded()
            RunLoop.current.spin(for: 0.12)
        }
    }

    /// 内容里某一类 AppKit 视图:SwiftUI 的 TextField 等控件由它们承载,可以直接读它们的实际尺寸。
    func subviews<View: NSView>(ofType type: View.Type) -> [View] {
        func collect(_ view: NSView) -> [NSView] { view.subviews.flatMap { [$0] + collect($0) } }
        return collect(hosting).compactMap { $0 as? View }
    }

    @discardableResult
    func snapshot(name: String) throws -> NSBitmapImageRep {
        guard let rep = NSBitmapImageRep(
            bitmapDataPlanes: nil, pixelsWide: Int(size.width) * Snapshot.scale, pixelsHigh: Int(size.height) * Snapshot.scale,
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
            colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
        ) else { throw SnapshotError.bitmapUnavailable(name) }
        rep.size = size
        hosting.cacheDisplay(in: hosting.bounds, to: rep)

        try FileManager.default.createDirectory(at: Snapshot.outputDirectory, withIntermediateDirectories: true)
        guard let png = rep.representation(using: .png, properties: [:]) else { throw SnapshotError.encodingFailed(name) }
        try png.write(to: Snapshot.outputDirectory.appendingPathComponent("\(name).png"))
        return rep
    }
}

extension NSBitmapImageRep {
    /// 统计与目标色接近的像素数(每隔一个像素采样,够判断"这块颜色是否画出来了")。
    /// `rows` 限定只数哪几行像素(行号从上往下),默认整张图。
    func countPixels(red: Int, green: Int, blue: Int, tolerance: Int, rows: Range<Int>? = nil) -> Int {
        var count = 0
        let scanned = rows ?? 0..<pixelsHigh
        for y in stride(from: scanned.lowerBound, to: min(scanned.upperBound, pixelsHigh), by: 2) {
            for x in stride(from: 0, to: pixelsWide, by: 2) {
                guard let color = colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB) else { continue }
                let r = Int((color.redComponent * 255).rounded())
                let g = Int((color.greenComponent * 255).rounded())
                let b = Int((color.blueComponent * 255).rounded())
                if abs(r - red) <= tolerance, abs(g - green) <= tolerance, abs(b - blue) <= tolerance { count += 1 }
            }
        }
        return count
    }
}

extension NSBitmapImageRep {
    /// 与另一张同尺寸位图逐像素比较(每隔一个像素采样),返回颜色差异超过容差的像素数。
    func countPixelsDiffering(from other: NSBitmapImageRep, tolerance: Int) -> Int {
        var count = 0
        for y in stride(from: 0, to: min(pixelsHigh, other.pixelsHigh), by: 2) {
            for x in stride(from: 0, to: min(pixelsWide, other.pixelsWide), by: 2) {
                guard let mine = colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB),
                      let theirs = other.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB) else { continue }
                let delta = max(
                    abs(mine.redComponent - theirs.redComponent),
                    abs(mine.greenComponent - theirs.greenComponent),
                    abs(mine.blueComponent - theirs.blueComponent)
                )
                if Int((delta * 255).rounded()) > tolerance { count += 1 }
            }
        }
        return count
    }
}

/// 模拟桌面壁纸 + 面板毛玻璃,用于肉眼比对;真实窗口的毛玻璃由 NSVisualEffectView 提供。
struct PanelBackdrop<Content: View>: View {
    let dark: Bool
    @ViewBuilder let content: Content

    var body: some View {
        ZStack {
            LinearGradient(
                colors: [Color(red: 0.20, green: 0.14, blue: 0.60), Color(red: 0.78, green: 0.32, blue: 0.75), Color(red: 0.96, green: 0.58, blue: 0.62)],
                startPoint: .topLeading, endPoint: .bottomTrailing
            )
            content
                .background(
                    RoundedRectangle(cornerRadius: Theme.panelCornerRadius, style: .continuous)
                        .fill(dark ? Color.black.opacity(0.55) : Color.white.opacity(0.62))
                )
                .clipShape(RoundedRectangle(cornerRadius: Theme.panelCornerRadius, style: .continuous))
                .padding(16)
        }
        .environment(\.colorScheme, dark ? .dark : .light)
    }
}
