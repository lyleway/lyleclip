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
