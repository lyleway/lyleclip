import Foundation
import Testing

/// 识别是同步调用,会占住调用它的线程直到 Vision 返回。
/// 几个测试并行地停在 Vision 里时,线程池里没有线程为它们干活,全部卡死:
/// 5 核的 CI 机器上 5 个测试同时卡在 Vision 里,整个测试进程再没有任何进展。
/// 运行时同一时刻也只有一次识别在进行(见 `RecognitionWorker`),所以这里逐个执行。
@Suite(.serialized) struct ImageTextRecognizerTests {
    private func recognizedText(in line: String, width: Int = 1400, fontSize: CGFloat = 36) throws -> String {
        let url = try TextImage.write(TextImage.render(line, width: width, fontSize: fontSize))
        defer { try? FileManager.default.removeItem(at: url) }
        return try #require(ImageTextRecognizer.recognizeText(at: url))
    }

    @Test func readsEnglishTextOutOfAnImage() throws {
        let text = try recognizedText(in: "Invoice 2024", width: 640, fontSize: 64)
        #expect(text.localizedCaseInsensitiveContains("invoice"))
        #expect(text.contains("2024"))
    }

    @Test func readsChineseAndEnglishMixedInOneLine() throws {
        let text = try recognizedText(in: "Total amount 合计 1284.50 元 due 2024-10-03")
        #expect(text.contains("Total amount") && text.contains("2024-10-03"))
        #expect(text.contains("合计") && text.contains("元"), "自动语言检测会把中英混排行里的汉字读成拉丁乱码")
    }

    @Test func stillReadsLanguagesTheChineseFirstPassCannotRead() throws {
        #expect(try recognizedText(in: "Café résumé naïve à la carte").contains("résumé"))
        #expect(try recognizedText(in: "こんにちは世界 日本語のテキスト").contains("こんにちは"))
    }

    @Test func aPictureWithoutTextYieldsAnEmptyStringNotAFailure() throws {
        let url = try TextImage.write(makePNGData(side: 128))
        defer { try? FileManager.default.removeItem(at: url) }

        #expect(ImageTextRecognizer.recognizeText(at: url) == "")
    }

    @Test func unreadableFilesAreReportedAsFailures() throws {
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-ocr-\(UUID().uuidString).png")
        try Data("not an image".utf8).write(to: url)
        defer { try? FileManager.default.removeItem(at: url) }

        #expect(ImageTextRecognizer.recognizeText(at: url) == nil)
        #expect(ImageTextRecognizer.recognizeText(at: url.appendingPathExtension("missing")) == nil)
    }
}

/// 大图切块阅读。
extension ImageTextRecognizerTests {
    /// 每行行尾一个互不相同的词:整行读对才找得到它,漏读一行就少一个。
    private static let markers = [
        "volcano", "lantern", "harvest", "compass", "umbrella", "glacier", "pigeon", "marble", "thunder", "orchard", "saddle", "anchor",
        "meadow", "feather", "bridge", "candle", "falcon", "garden", "hammer", "island", "jungle", "kettle", "ladder", "magnet",
    ]

    private static func logLines(count: Int) -> [String] {
        markers.prefix(count).enumerated().map { index, marker in
            "2026-12-05 16:\(index + 10):12 ERROR  Failed to connect to database host=10.0.0.\(index) port=5432 timeout=30s retry=3 user=app \(marker)"
        }
    }

    /// 读到九成以上的标记词才算读全:个别词被语言校正改写不算失败。
    private func expectMostMarkers(in lines: [String], of count: Int) {
        let text = lines.joined(separator: "\n")
        let found = Self.markers.prefix(count).filter { text.localizedCaseInsensitiveContains($0) }.count
        #expect(found >= count * 9 / 10, "读到 \(found)/\(count) 个标记词")
    }

    @Test(arguments: [(3_001, 100), (3_840, 2_160), (5_120, 2_880), (6_016, 3_384), (8_000, 6_000), (1_080, 16_000), (100, 40_000)])
    func tilesFormAGridThatCoversTheCanvas(width: Int, height: Int) {
        let tiles = ImageTextRecognizer.tileRects(width: width, height: height)
        let overlap = CGFloat(ImageTextRecognizer.tileOverlap)
        let firstRow = tiles.filter { $0.minY == 0 }
        let firstColumn = tiles.filter { $0.minX == 0 }

        #expect(tiles.count == firstRow.count * firstColumn.count)
        #expect(tiles.allSatisfy { $0.width <= CGFloat(ImageTextRecognizer.tileSide) && $0.height <= CGFloat(ImageTextRecognizer.tileSide) })
        #expect(tiles.allSatisfy { $0.minX >= 0 && $0.minY >= 0 && $0.maxX <= CGFloat(width) && $0.maxY <= CGFloat(height) })
        #expect(firstRow.last?.maxX == CGFloat(width) && firstColumn.last?.maxY == CGFloat(height), "最后一块贴到画布边缘")
        #expect(zip(firstRow, firstRow.dropFirst()).allSatisfy { $1.minX <= $0.maxX - overlap }, "相邻两块重叠,被块边切开的行才有一块能读到整行")
        #expect(zip(firstColumn, firstColumn.dropFirst()).allSatisfy { $1.minY <= $0.maxY - overlap })
    }

    @Test func everyCanvasLengthIsPartitionedWithoutGapsOrOversizedTiles() {
        let overlap = CGFloat(ImageTextRecognizer.tileOverlap)
        for length in (ImageTextRecognizer.tiledReadingThreshold + 1)...20_000 {
            let tiles = ImageTextRecognizer.tileRects(width: length, height: 100)
            let isPartition = tiles.first?.minX == 0
                && tiles.last?.maxX == CGFloat(length)
                && zip(tiles, tiles.dropFirst()).allSatisfy { $0.minX < $1.minX && $1.minX <= $0.maxX - overlap }
                && tiles.allSatisfy { $0.width <= CGFloat(ImageTextRecognizer.tileSide) }
            if !isPartition {
                Issue.record("长度 \(length) 切得不对: \(tiles.map(\.minX))")
                return
            }
        }
    }

    @Test func imagesWithinTheThresholdAreNotTiled() throws {
        let limit = ImageTextRecognizer.tiledReadingThreshold
        #expect(ImageTextRecognizer.tileRects(width: limit, height: limit).isEmpty)
        #expect(!ImageTextRecognizer.tileRects(width: limit + 1, height: 100).isEmpty)

        let atLimit = try TextImage.write(makePNGData(width: limit, height: 8))
        let notAnImage = try TextImage.write(Data("not an image".utf8))
        defer { [atLimit, notAnImage].forEach { try? FileManager.default.removeItem(at: $0) } }

        #expect(ImageTextRecognizer.tiledLines(at: atLimit).isEmpty)
        #expect(ImageTextRecognizer.tiledLines(at: notAnImage).isEmpty)
        #expect(ImageTextRecognizer.tiledLines(at: notAnImage.appendingPathExtension("missing")).isEmpty)
    }

    @Test func smallImagesGetNoTileReading() throws {
        let url = try TextImage.write(TextImage.render("Invoice 2024", width: 640, fontSize: 64))
        defer { try? FileManager.default.removeItem(at: url) }

        #expect(ImageTextRecognizer.tiledLines(at: url).isEmpty)
    }

    @Test func tilesReadTextAndStopWhenTheBudgetIsSpent() throws {
        let url = try TextImage.write(TextImage.render("Invoice 2024", width: ImageTextRecognizer.tiledReadingThreshold + 200, fontSize: 64))
        defer { try? FileManager.default.removeItem(at: url) }

        #expect(ImageTextRecognizer.tiledLines(at: url).joined().localizedCaseInsensitiveContains("invoice"))
        #expect(ImageTextRecognizer.tiledLines(at: url, budget: 0).isEmpty, "时间用完就不再读后面的块")
    }

    /// 手机竖拍的照片就是这样存的:文件里的像素是躺着的,靠方向标记转正。切块读到的字不能因此丢。
    @Test func tilesOfAPhotoStoredOnItsSideAreStillRead() throws {
        let page = TextImage.renderLines(Self.logLines(count: 16), width: 3_200, height: 1_300, fontSize: 22, lineHeight: 70)
        let url = try TextImage.write(TextImage.rotatedJPEG(from: page), pathExtension: "jpg")
        defer { try? FileManager.default.removeItem(at: url) }

        expectMostMarkers(in: ImageTextRecognizer.tiledLines(at: url), of: 16)
    }

    /// 5120×2880 的页面上 22 像素高的字,整图交给 Vision 会被缩小到读不出来;切块之后每块里字还是原来的大小。
    @Test func smallTextOnAHugePageIsStillRead() throws {
        let page = TextImage.renderLines(Self.logLines(count: Self.markers.count), width: 5_120, height: 2_880, fontSize: 22, lineHeight: 100)
        let url = try TextImage.write(page)
        defer { try? FileManager.default.removeItem(at: url) }

        expectMostMarkers(in: [try #require(ImageTextRecognizer.recognizeText(at: url))], of: Self.markers.count)
    }
}

/// 二维码与条码:截图里的码和图中文字一样可以被搜到、被复制。
extension ImageTextRecognizerTests {
    private func recognized(_ png: Data) throws -> String {
        let url = try TextImage.write(png)
        defer { try? FileManager.default.removeItem(at: url) }
        return try #require(ImageTextRecognizer.recognizeText(at: url))
    }

    @Test(arguments: [
        (CodeImage.Symbology.qr, "https://example.com/ticket/42?lang=zh"),
        (.qr, "WIFI:T:WPA;S:Home Network;P:correct horse;;"),
        (.qr, "https://示例.中国/支付"),
        (.code128, "LYLE-2024-0042"),
    ])
    func readsTheContentOfACode(symbology: CodeImage.Symbology, payload: String) throws {
        #expect(try recognized(CodeImage.render(payload, symbology)).contains(payload))
    }

    @Test func aMultiLineCodeKeepsItsLines() throws {
        let payload = "BEGIN:VCARD\nFN:Lyle Way\nTEL:+15551234567\nEND:VCARD"
        #expect(try recognized(CodeImage.render(payload, scale: 6)).contains(payload))
    }

    @Test func textAndACodeInTheSameImageAreBothRead() throws {
        let payload = "https://example.com/pay/9"
        let page = TextImage.draw(width: 900, height: 360) {
            TextImage.drawLine("Scan to pay", at: CGPoint(x: 40, y: 150), fontSize: 56)
            CodeImage.draw(payload, at: CGPoint(x: 560, y: 60), scale: 8)
        }
        let text = try recognized(page)
        #expect(text.localizedCaseInsensitiveContains("scan to pay"))
        #expect(text.contains(payload))
    }

    @Test func everyCodeInAnImageIsRead() throws {
        let page = TextImage.draw(width: 1_100, height: 340) {
            CodeImage.draw("https://example.com/a", at: CGPoint(x: 50, y: 60), scale: 8)
            CodeImage.draw("TICKET-7788", .code128, at: CGPoint(x: 450, y: 120), scale: 3)
        }
        let text = try recognized(page)
        #expect(text.contains("https://example.com/a"))
        #expect(text.contains("TICKET-7788"))
    }

    /// 5120×2880 的页面缩小后,七十来像素的二维码只剩十几个像素宽,整图读不出来;切块之后每块里码还是原来的大小。
    @Test func aSmallCodeOnAHugePageIsStillRead() throws {
        let payload = "https://example.com/tiny"
        let page = TextImage.draw(width: 5_120, height: 2_880) {
            CodeImage.draw(payload, at: CGPoint(x: 3_300, y: 1_400), scale: 3)
        }
        let url = try TextImage.write(page)
        defer { try? FileManager.default.removeItem(at: url) }

        #expect(ImageTextRecognizer.tiledLines(at: url).contains(payload))
        #expect(try #require(ImageTextRecognizer.recognizeText(at: url)).contains(payload))
    }

    @Test func aCodeStraddlingATileEdgeIsStillRead() throws {
        let payload = "https://example.com/edge"
        let edge = try #require(ImageTextRecognizer.tileRects(width: 3_400, height: 600).first).maxX
        let page = TextImage.draw(width: 3_400, height: 600) {
            CodeImage.draw(payload, at: CGPoint(x: edge - 40, y: 200), scale: 3)
        }
        let url = try TextImage.write(page)
        defer { try? FileManager.default.removeItem(at: url) }

        #expect(ImageTextRecognizer.tiledLines(at: url).contains(payload), "被块边切开的码在相邻块的重叠区里完整出现")
    }
}
