import AppKit
import Foundation
import Observation
import SwiftUI
import Testing

/// 预览里要显示哪张图:测试中途改它,模拟预览开着时选中了另一张。
@MainActor @Observable
private final class ImagePreviewSource {
    var url: URL?
    let item: ClipItem

    init(url: URL?, item: ClipItem) {
        self.url = url
        self.item = item
    }
}

private struct ImagePreviewHarness: View {
    let source: ImagePreviewSource

    var body: some View {
        PreviewDetailView(payload: PreviewPayload(item: source.item, text: "", imageURL: source.url)).padding(8)
    }
}

@MainActor
@Suite struct PreviewImageTests {
    private let size = CGSize(width: PreviewDetailView.contentWidth + 52, height: PreviewDetailView.maxContentHeight + 90)

    private func imageItem() throws -> ClipItem {
        let model = try makeSampleModel()
        return try #require(model.items.first { $0.kind == .image })
    }

    /// 缓存里只有卡片缩略图时,预览先用它占位,再由后台解码换成清晰版本。
    @Test func thePreviewUpgradesFromTheCardThumbnailToASharpVersion() async throws {
        let url = try writeTestImage(makePNGData(width: 1600, height: 900))
        IconCache.thumbnail(at: url, fitting: ThumbnailView.box)
        #expect(IconCache.cachedThumbnail(at: url, fitting: PreviewDetailView.imageBox) == nil)

        let host = OffscreenHost(ImagePreviewHarness(source: ImagePreviewSource(url: url, item: try imageItem())), size: size)
        host.settle()
        #expect(await waitUntil { IconCache.cachedThumbnail(at: url, fitting: PreviewDetailView.imageBox) != nil })
    }

    /// 预览开着时切到另一张图:视图状态按图片地址重置,不会继续显示上一张。
    @Test func switchingToAnotherImageNeverKeepsShowingThePreviousOne() async throws {
        let red = try writeTestImage(makePNGData(width: 1600, height: 900, red: 1))
        let black = try writeTestImage(makePNGData(width: 1600, height: 900, red: 0))
        let source = ImagePreviewSource(url: red, item: try imageItem())
        let host = OffscreenHost(ImagePreviewHarness(source: source), size: size)
        host.settle()
        func redPixels() throws -> Int {
            try host.snapshot(name: "preview-image-switch").countPixels(red: 255, green: 0, blue: 0, tolerance: 40)
        }
        #expect(try redPixels() > 1_000)

        source.url = black
        host.settle()
        #expect(await waitUntil { IconCache.cachedThumbnail(at: black, fitting: PreviewDetailView.imageBox) != nil })
        host.settle()
        #expect(try redPixels() < 100)
    }
}
