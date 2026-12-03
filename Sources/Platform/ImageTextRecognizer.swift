import Foundation
import Vision

/// 用系统 Vision 识别图片里的文字。识别在本机离线完成,图片不会离开这台 Mac。
enum ImageTextRecognizer {
    /// 语言的先后就是优先级:英文排在中文前面时,汉字会被读成乱码,所以中文必须在前。
    private static let chineseFirstLanguages = ["zh-Hans", "zh-Hant", "en-US"]

    /// 识别出的文字按阅读顺序以换行连接。图里没有文字返回空串;文件读不了等识别失败返回 nil。
    /// 同步且耗时(每张几百毫秒到数秒),而且 Vision 的模型会常驻调用它的进程,
    /// 所以运行时只在 `RecognitionWorker` 的子进程里调用。
    ///
    /// 同一张图用两种语言设置各识别一次再合并:自动检测能读各种语言,却常把中英混排行里的汉字读成拉丁乱码;
    /// 中文优先能读准中英混排,却读不了日文、韩文,也会丢掉带音标的拉丁字母。两者各取所长,搜索才不漏。
    nonisolated static func recognizeText(at url: URL) -> String? {
        let automatic = makeRequest(languages: nil)
        let chineseFirst = makeRequest(languages: chineseFirstLanguages)
        do {
            try VNImageRequestHandler(url: url).perform([automatic, chineseFirst])
        } catch {
            return nil
        }
        let primary = lines(of: automatic)
        var seen = Set(primary)
        let supplement = lines(of: chineseFirst).filter { seen.insert($0).inserted }
        return (primary + supplement).joined(separator: "\n")
    }

    // MARK: - Private

    /// `languages` 为 nil 时由系统按内容判断语言。
    private nonisolated static func makeRequest(languages: [String]?) -> VNRecognizeTextRequest {
        let request = VNRecognizeTextRequest()
        request.recognitionLevel = .accurate
        request.usesLanguageCorrection = true
        if let languages {
            request.recognitionLanguages = languages
            request.automaticallyDetectsLanguage = false
        } else {
            request.automaticallyDetectsLanguage = true
        }
        return request
    }

    private nonisolated static func lines(of request: VNRecognizeTextRequest) -> [String] {
        (request.results ?? []).compactMap { $0.topCandidates(1).first?.string }
    }
}
