import AppKit
import Foundation
import SwiftUI
import Testing

@MainActor
@Suite struct ThumbnailViewTests {
    /// 缓存未命中时,卡片先显示占位图标,再由 `.task` 在后台解码,按各列表样式共用的框缓存并画出来。
    @Test(arguments: [ListStyle.cards, ListStyle.grid])
    func aThumbnailIsDecodedInTheBackgroundIntoTheSharedBox(style: ListStyle) async throws {
        let maxHeight = style == .grid ? ThumbnailView.gridMaxHeight : ThumbnailView.listMaxHeight
        let url = try writeTestImage(makePNGData(width: 1600, height: 900, red: 1))
        #expect(IconCache.cachedThumbnail(at: url, fitting: ThumbnailView.box) == nil)

        let host = OffscreenHost(ThumbnailView(url: url, maxHeight: maxHeight), size: CGSize(width: 300, height: 100))
        host.settle()
        #expect(await waitUntil { IconCache.cachedThumbnail(at: url, fitting: ThumbnailView.box) != nil })
        host.settle()
        let redPixels = try host.snapshot(name: "card-thumbnail-\(style.rawValue)")
            .countPixels(red: 255, green: 0, blue: 0, tolerance: 40)
        #expect(redPixels > 1_000)
    }
}
