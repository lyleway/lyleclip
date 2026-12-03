import AppKit
import ImageIO

/// 应用图标与图片缩略图的内存缓存。列表滚动时每张卡片都会请求,不缓存会反复读磁盘。
@MainActor
enum IconCache {
    private static var appIcons: [String: NSImage] = [:]
    private static var missingApps: Set<String> = []
    private static let thumbnails = NSCache<NSURL, NSImage>()

    static func appIcon(bundleID: String) -> NSImage? {
        if let cached = appIcons[bundleID] { return cached }
        guard !missingApps.contains(bundleID) else { return nil }
        guard let url = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleID) else {
            missingApps.insert(bundleID)
            return nil
        }
        let icon = NSWorkspace.shared.icon(forFile: url.path)
        appIcons[bundleID] = icon
        return icon
    }

    static func fileIcon(path: String) -> NSImage {
        NSWorkspace.shared.icon(forFile: path)
    }

    static func cachedThumbnail(at url: URL) -> NSImage? {
        thumbnails.object(forKey: url as NSURL)
    }

    /// 同步版本,供缓存预热与测试使用。
    @discardableResult
    static func thumbnail(at url: URL, maxPixelSize: Int) -> NSImage? {
        if let cached = cachedThumbnail(at: url) { return cached }
        guard let image = decodeThumbnail(at: url, maxPixelSize: maxPixelSize) else { return nil }
        thumbnails.setObject(image, forKey: url as NSURL)
        return image
    }

    /// 解码放到后台线程,滚动时不会因首次加载大图而卡顿。
    static func loadThumbnail(at url: URL, maxPixelSize: Int) async -> NSImage? {
        if let cached = cachedThumbnail(at: url) { return cached }
        let image = await Task.detached(priority: .userInitiated) {
            decodeThumbnail(at: url, maxPixelSize: maxPixelSize)
        }.value
        if let image { thumbnails.setObject(image, forKey: url as NSURL) }
        return image
    }

    /// 用 ImageIO 直接解码缩略图,避免把几千万像素的截图整张载入内存。
    private nonisolated static func decodeThumbnail(at url: URL, maxPixelSize: Int) -> NSImage? {
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
        let options = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceThumbnailMaxPixelSize: maxPixelSize,
        ] as CFDictionary
        guard let cgImage = CGImageSourceCreateThumbnailAtIndex(source, 0, options) else { return nil }
        return NSImage(cgImage: cgImage, size: NSSize(width: cgImage.width, height: cgImage.height))
    }
}
