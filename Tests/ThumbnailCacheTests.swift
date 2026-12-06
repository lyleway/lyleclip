import AppKit
import Foundation
import ImageIO
import Testing

/// 用独立的缓存实例测限额:往全局的 `IconCache` 里灌大图会把并行运行的其他用例刚放进去的条目挤掉。
@MainActor
@Suite struct ThumbnailCacheTests {
    private func bitmap(side: Int) throws -> CGImage {
        let source = try #require(CGImageSourceCreateWithData(makePNGData(side: side) as CFData, nil))
        return try #require(CGImageSourceCreateImageAtIndex(source, 0, nil))
    }

    @Test func theSameFileInDifferentBoxesIsCachedSeparately() throws {
        let cache = ThumbnailCache(costLimit: 1 << 20)
        let url = URL(fileURLWithPath: "/tmp/thumbnail-cache-test.png")
        let smallBox = CGSize(width: 100, height: 100)
        let largeBox = CGSize(width: 200, height: 200)
        let small = cache.insert(try bitmap(side: 4), for: url, pixelBox: smallBox)
        let large = cache.insert(try bitmap(side: 8), for: url, pixelBox: largeBox)
        #expect(cache.image(for: url, pixelBox: smallBox) === small)
        #expect(cache.image(for: url, pixelBox: largeBox) === large)
        #expect(cache.image(for: url, pixelBox: CGSize(width: 300, height: 300)) == nil)
    }

    @Test func differentFilesInTheSameBoxAreCachedSeparately() throws {
        let cache = ThumbnailCache(costLimit: 1 << 20)
        let box = CGSize(width: 100, height: 100)
        let first = cache.insert(try bitmap(side: 4), for: URL(fileURLWithPath: "/tmp/a.png"), pixelBox: box)
        #expect(cache.image(for: URL(fileURLWithPath: "/tmp/a.png"), pixelBox: box) === first)
        #expect(cache.image(for: URL(fileURLWithPath: "/tmp/b.png"), pixelBox: box) == nil)
    }

    /// 缓存按位图字节数计成本:总量超过上限后只会留下一部分,而不是无限增长。
    @Test func evictsEntriesOnceTheCostLimitIsExceeded() throws {
        // 每张 400×400 像素、每像素 4 字节,约 640 KB;1 MB 的上限装不下十张
        let image = try bitmap(side: 400)
        let cache = ThumbnailCache(costLimit: 1_000_000)
        let box = CGSize(width: 400, height: 400)
        let urls = (0..<10).map { URL(fileURLWithPath: "/tmp/thumbnail-\($0).png") }
        for url in urls { _ = cache.insert(image, for: url, pixelBox: box) }
        let remaining = urls.filter { cache.image(for: $0, pixelBox: box) != nil }.count
        #expect(remaining < urls.count)
    }
}
