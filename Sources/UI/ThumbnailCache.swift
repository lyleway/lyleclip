import AppKit

/// 缩略图的内存缓存。键是"图片文件 + 装进的框(像素)",总量按位图字节数限额,图片再多也不会无限占用内存。
@MainActor
final class ThumbnailCache {
    private let storage = NSCache<ThumbnailKey, NSImage>()

    /// `costLimit` 只是建议值,系统内存吃紧时 NSCache 还会自行清理。
    init(costLimit: Int) {
        storage.totalCostLimit = costLimit
    }

    func image(for url: URL, pixelBox: CGSize) -> NSImage? {
        storage.object(forKey: ThumbnailKey(url: url, pixelBox: pixelBox))
    }

    func insert(_ cgImage: CGImage, for url: URL, pixelBox: CGSize) -> NSImage {
        let image = NSImage(cgImage: cgImage, size: NSSize(width: cgImage.width, height: cgImage.height))
        storage.setObject(image, forKey: ThumbnailKey(url: url, pixelBox: pixelBox), cost: cgImage.bytesPerRow * cgImage.height)
        return image
    }
}

/// NSCache 的键必须是对象。
private final class ThumbnailKey: NSObject {
    let url: URL
    let pixelBox: CGSize

    init(url: URL, pixelBox: CGSize) {
        self.url = url
        self.pixelBox = pixelBox
        super.init()
    }

    override var hash: Int {
        var hasher = Hasher()
        hasher.combine(url)
        hasher.combine(pixelBox.width)
        hasher.combine(pixelBox.height)
        return hasher.finalize()
    }

    override func isEqual(_ object: Any?) -> Bool {
        guard let other = object as? ThumbnailKey else { return false }
        return url == other.url && pixelBox == other.pixelBox
    }
}
