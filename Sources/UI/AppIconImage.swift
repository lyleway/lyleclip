import AppKit

extension NSImage {
    /// 应用图标。没有 bundle 的进程(比如测试)里是系统的通用应用图标。
    static var appIcon: NSImage {
        NSImage(named: NSImage.applicationIconName) ?? NSImage()
    }
}
