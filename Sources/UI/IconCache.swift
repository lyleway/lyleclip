import AppKit
import ImageIO

/// 应用图标与图片缩略图的内存缓存。列表滚动时每张卡片都会请求,不缓存会反复读磁盘。
@MainActor
enum IconCache {
    /// 缩略图缓存的字节上限,约合 160 张卡片缩略图。
    private static let thumbnailCostLimit = 32 * 1024 * 1024
    /// Mac 屏幕最高的后备缩放倍数;1× 的屏幕只是多得一些用不上的像素。
    private static let pixelsPerPoint: CGFloat = 2

    private static var appIcons: [String: NSImage] = [:]
    private static var missingApps: Set<String> = []
    private static let thumbnails = ThumbnailCache(costLimit: thumbnailCostLimit)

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

    // 缩略图以"图片文件 + 装进的框"为键:同一张图在卡片里和在预览里要的清晰度不同,不能共用一份。
    // `box` 的单位是点,按 `pixelsPerPoint` 折成解码用的像素;图片等比缩小到刚好装进框,比框小的不放大。

    static func cachedThumbnail(at url: URL, fitting box: CGSize) -> NSImage? {
        thumbnails.image(for: url, pixelBox: pixelBox(for: box))
    }

    /// 同步版本,供预览占位与缓存预热(测试)使用。
    @discardableResult
    static func thumbnail(at url: URL, fitting box: CGSize) -> NSImage? {
        let pixels = pixelBox(for: box)
        if let cached = thumbnails.image(for: url, pixelBox: pixels) { return cached }
        guard let decoded = decodeThumbnail(at: url, fitting: pixels) else { return nil }
        return thumbnails.insert(decoded, for: url, pixelBox: pixels)
    }

    /// 解码放到后台线程,滚动时不会因首次加载大图而卡顿。
    static func loadThumbnail(at url: URL, fitting box: CGSize) async -> NSImage? {
        let pixels = pixelBox(for: box)
        if let cached = thumbnails.image(for: url, pixelBox: pixels) { return cached }
        let decoded = await Task.detached(priority: .userInitiated) {
            decodeThumbnail(at: url, fitting: pixels)
        }.value
        return decoded.map { thumbnails.insert($0, for: url, pixelBox: pixels) }
    }

    private static func pixelBox(for box: CGSize) -> CGSize {
        CGSize(width: (box.width * pixelsPerPoint).rounded(.up), height: (box.height * pixelsPerPoint).rounded(.up))
    }

    /// 用 ImageIO 直接解码缩略图,避免把几千万像素的截图整张载入内存。
    private nonisolated static func decodeThumbnail(at url: URL, fitting pixelBox: CGSize) -> CGImage? {
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil) else { return nil }
        let options = [
            kCGImageSourceCreateThumbnailFromImageAlways: true,
            kCGImageSourceCreateThumbnailWithTransform: true,
            kCGImageSourceThumbnailMaxPixelSize: longSide(of: source, fitting: pixelBox),
        ] as CFDictionary
        return CGImageSourceCreateThumbnailAtIndex(source, 0, options)
    }

    /// ImageIO 只认"长边上限"。先读出原图尺寸(只读文件头),折算成让整张图刚好装进框的长边像素数。
    private nonisolated static func longSide(of source: CGImageSource, fitting box: CGSize) -> Int {
        guard let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as? [CFString: Any],
              let width = (properties[kCGImagePropertyPixelWidth] as? NSNumber)?.doubleValue,
              let height = (properties[kCGImagePropertyPixelHeight] as? NSNumber)?.doubleValue,
              width > 0, height > 0
        else { return Int(max(box.width, box.height)) }
        // EXIF 方向 5…8 的图,文件里的像素是躺着的,缩略图会带上转正的变换,显示出来的宽高要对调。
        let orientation = (properties[kCGImagePropertyOrientation] as? NSNumber)?.intValue ?? 1
        let shown = (5...8).contains(orientation) ? CGSize(width: height, height: width) : CGSize(width: width, height: height)
        let scale = min(box.width / shown.width, box.height / shown.height, 1)
        return max(1, Int((max(shown.width, shown.height) * scale).rounded(.up)))
    }
}
