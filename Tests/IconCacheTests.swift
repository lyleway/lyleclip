import AppKit
import Foundation
import Testing

@MainActor
@Suite struct IconCacheTests {
    /// 卡片缩略图的框与预览图的框(点)。缓存按 2 倍像素解码,所以像素边长是点数的两倍。
    private let card = ThumbnailView.box
    private let preview = PreviewDetailView.imageBox
    private var cardPixelWidth: Int { Int(card.width) * 2 }
    private var cardPixelHeight: Int { Int(card.height) * 2 }

    private func pixelSize(of image: NSImage?) throws -> (width: Int, height: Int) {
        let cgImage = try #require(image?.cgImage(forProposedRect: nil, context: nil, hints: nil))
        return (cgImage.width, cgImage.height)
    }

    /// ImageIO 按长边缩放,另一边四舍五入,允许 1 个像素的误差。
    private func expectClose(_ actual: Int, to expected: Int, sourceLocation: SourceLocation = #_sourceLocation) {
        #expect(abs(actual - expected) <= 1, "实际 \(actual),应为 \(expected)", sourceLocation: sourceLocation)
    }

    private func scaled(_ value: Int, by ratio: Double) -> Int { Int((Double(value) * ratio).rounded()) }

    @Test func aWideImageIsScaledDownToTheBoxHeight() throws {
        let url = try writeTestImage(makePNGData(width: 1600, height: 900))
        let size = try pixelSize(of: IconCache.thumbnail(at: url, fitting: card))
        expectClose(size.height, to: cardPixelHeight)
        expectClose(size.width, to: scaled(cardPixelHeight, by: 16.0 / 9))
    }

    @Test func aTallImageIsScaledDownToTheBoxHeight() throws {
        let url = try writeTestImage(makePNGData(width: 900, height: 1600))
        let size = try pixelSize(of: IconCache.thumbnail(at: url, fitting: card))
        expectClose(size.height, to: cardPixelHeight)
        expectClose(size.width, to: scaled(cardPixelHeight, by: 9.0 / 16))
    }

    @Test func anUltraWideImageIsLimitedByTheBoxWidth() throws {
        let url = try writeTestImage(makePNGData(width: 6000, height: 300))
        let size = try pixelSize(of: IconCache.thumbnail(at: url, fitting: card))
        expectClose(size.width, to: cardPixelWidth)
        expectClose(size.height, to: cardPixelWidth / 20)
    }

    @Test func anImageSmallerThanTheBoxIsNeverEnlarged() throws {
        let url = try writeTestImage(makePNGData(width: 100, height: 60))
        let size = try pixelSize(of: IconCache.thumbnail(at: url, fitting: card))
        #expect(size.width == 100)
        #expect(size.height == 60)
    }

    /// 竖着拍的手机照片:文件里的像素是躺着的,靠方向标记转正。按文件里的宽高算会把它当成竖图,缩得比显示需要的小。
    @Test func aRotatedPhotoIsFittedByTheShapeItIsDisplayedIn() throws {
        let url = try writeTestImage(TextImage.rotatedJPEG(from: makePNGData(width: 1600, height: 900)), pathExtension: "jpg")
        let size = try pixelSize(of: IconCache.thumbnail(at: url, fitting: card))
        #expect(size.width > size.height)
        expectClose(size.height, to: cardPixelHeight)
    }

    /// 卡片与预览对同一张图要的清晰度不同:各占一个缓存项,谁也不会顶掉谁。
    @Test func theSameImageHasOneCacheEntryPerBox() throws {
        let url = try writeTestImage(makePNGData(width: 1600, height: 900))
        let small = try #require(IconCache.thumbnail(at: url, fitting: card))
        let large = try #require(IconCache.thumbnail(at: url, fitting: preview))
        expectClose(try pixelSize(of: large).width, to: Int(preview.width) * 2)
        #expect(try pixelSize(of: large).width > pixelSize(of: small).width * 2)
        #expect(IconCache.cachedThumbnail(at: url, fitting: card) === small)
        #expect(IconCache.cachedThumbnail(at: url, fitting: preview) === large)
    }

    @Test func aCachedThumbnailIsReusedAndAMissIsNil() throws {
        let url = try writeTestImage(makePNGData(width: 640, height: 480))
        #expect(IconCache.cachedThumbnail(at: url, fitting: card) == nil)
        let first = try #require(IconCache.thumbnail(at: url, fitting: card))
        #expect(IconCache.thumbnail(at: url, fitting: card) === first)
        #expect(IconCache.cachedThumbnail(at: url, fitting: card) === first)
    }

    @Test func loadingInTheBackgroundFillsTheSameCacheEntry() async throws {
        let url = try writeTestImage(makePNGData(width: 1600, height: 900))
        let loaded = try #require(await IconCache.loadThumbnail(at: url, fitting: card))
        expectClose(try pixelSize(of: loaded).height, to: cardPixelHeight)
        #expect(IconCache.cachedThumbnail(at: url, fitting: card) === loaded)
        #expect(await IconCache.loadThumbnail(at: url, fitting: card) === loaded)
    }

    @Test func anUnreadableFileGivesNothingAndIsNotCached() async throws {
        let url = try writeTestImage(Data("not an image".utf8))
        #expect(IconCache.thumbnail(at: url, fitting: card) == nil)
        #expect(await IconCache.loadThumbnail(at: url, fitting: card) == nil)
        #expect(IconCache.cachedThumbnail(at: url, fitting: card) == nil)
    }
}
