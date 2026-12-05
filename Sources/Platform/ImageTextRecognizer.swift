import Foundation
import ImageIO
import Vision

/// 用系统 Vision 识别图片里的文字、二维码与条码。识别在本机离线完成,图片不会离开这台 Mac。
enum ImageTextRecognizer {
    /// 识别结果的版本:识别每变得更完整一次(比如多读一类内容)就加一。
    /// 升级前已识别的图片按它重新识别一遍(见 `ImageTextIndexer.requeueOutdatedImages`)。
    static let revision = 1

    /// 语言的先后就是优先级:英文排在中文前面时,汉字会被读成乱码,所以中文必须在前。
    private static let chineseFirstLanguages = ["zh-Hans", "zh-Hant", "en-US"]

    /// 长边超过它(像素)的图,整图读完之后再切块各读一遍。
    /// Vision 会把过大的输入缩小后再识别,小字在缩小里丢光:实测 5120×2880 的图上 22 像素高的文字一个字也读不出来,
    /// 1080×16000 的长截图同样如此;切成不超过 `tileSide` 的块,文字在块里保持原来的大小。
    static let tiledReadingThreshold = 3_000
    static let tileSide = 2_048
    /// 相邻块重叠这么多:一行字被块边切开时,至少有一块读到整行。
    static let tileOverlap = 256
    /// 切块阅读最多花这么多秒。父进程对一张图等不到结果会终止子进程(见 `RecognitionWorker`),
    /// 到点就交出已经读到的:超长的图宁可只读到上半部分,也不要整张作废。
    static let tiledReadingBudget: TimeInterval = 60

    /// 识别出的文字按阅读顺序以换行连接,二维码与条码的内容接在文字之后:截图里的码和图中文字一样可以被搜到、被复制。
    /// 图里没有文字也没有码返回空串;文件读不了等识别失败返回 nil。
    /// 同步且耗时(每张几百毫秒到数秒,大图更久),而且 Vision 的模型会常驻调用它的进程,
    /// 所以运行时只在 `RecognitionWorker` 的子进程里调用。
    ///
    /// 同一张图用两种语言设置各识别一次再合并:自动检测能读各种语言,却常把中英混排行里的汉字读成拉丁乱码;
    /// 中文优先能读准中英混排,却读不了日文、韩文,也会丢掉带音标的拉丁字母。两者各取所长,搜索才不漏。
    /// 大图在整图之外还要切块再读(见 `tiledReadingThreshold`),几遍读到的相同行只留一份。
    nonisolated static func recognizeText(at url: URL) -> String? {
        guard var lines = readLines(with: VNImageRequestHandler(url: url)) else { return nil }
        var seen = Set(lines)
        for line in tiledLines(at: url) where seen.insert(line).inserted {
            lines.append(line)
        }
        return lines.joined(separator: "\n")
    }

    /// 把画布切成边长不超过 `tileSide`、相邻块重叠 `tileOverlap` 的矩形,从上到下、从左到右排列。
    /// 不需要切块的图返回空数组。
    nonisolated static func tileRects(width: Int, height: Int) -> [CGRect] {
        guard needsTiles(width: width, height: height) else { return [] }
        let columns = tileRanges(length: width)
        return tileRanges(length: height).flatMap { row in
            columns.map { CGRect(x: $0.lowerBound, y: row.lowerBound, width: $0.count, height: row.count) }
        }
    }

    /// 只做切块阅读读到的行。不需要切块、解码失败或某一块读不了时,只是少几行:整图的结果仍然有效。
    /// 超过 `budget` 秒就不再读后面的块。
    nonisolated static func tiledLines(at url: URL, budget: TimeInterval = ImageTextRecognizer.tiledReadingBudget) -> [String] {
        guard let source = CGImageSourceCreateWithURL(url as CFURL, nil),
              let size = pixelSize(of: source),
              case let tiles = tileRects(width: size.width, height: size.height), !tiles.isEmpty,
              let image = CGImageSourceCreateImageAtIndex(source, 0, nil)
        else { return [] }
        let deadline = Date.now.addingTimeInterval(budget)
        var lines: [String] = []
        for tile in tiles where Date.now < deadline {
            // 不用处理照片的方向标记:实测 Vision 读侧着的、倒着的字同样读得全。
            // 每块的位图和 Vision 的中间结果用完立刻释放,不等整张图读完:实测 20 块的大图常驻内存低约一成
            lines += autoreleasepool {
                bitmap(of: tile, in: image).flatMap { readLines(with: VNImageRequestHandler(cgImage: $0)) } ?? []
            }
        }
        return lines
    }

    // MARK: - Private

    private nonisolated static func needsTiles(width: Int, height: Int) -> Bool {
        max(width, height) > tiledReadingThreshold
    }

    /// 把 `length` 均分成若干段:每段不超过 `tileSide`,相邻段重叠 `tileOverlap`,最后一段正好到 `length`。
    /// 均分而不是按步长一路切下去:否则末尾会剩下一条几乎全是重叠区的窄块,白白多读一遍。
    private nonisolated static func tileRanges(length: Int) -> [Range<Int>] {
        guard length > tileSide else { return [0..<length] }
        let step = tileSide - tileOverlap
        let count = (length - tileOverlap + step - 1) / step
        let side = (length + (count - 1) * tileOverlap + count - 1) / count
        return (0..<count).map { index in
            let start = min(index * (side - tileOverlap), length - side)
            return start..<(start + side)
        }
    }

    /// 把 `rect` 这块像素拷成一张独立的位图。不能直接把 `CGImage.cropping(to:)` 的结果交给 Vision:
    /// CoreImage 拷贝它的像素时会读过原图缓冲区的末尾,贴着右下角的那一块在 macOS 26 上实测直接崩溃(EXC_BAD_ACCESS)。
    private nonisolated static func bitmap(of rect: CGRect, in image: CGImage) -> CGImage? {
        guard let piece = image.cropping(to: rect),
              let context = CGContext(
                  data: nil, width: piece.width, height: piece.height, bitsPerComponent: 8, bytesPerRow: 0,
                  space: CGColorSpaceCreateDeviceRGB(), bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue
              )
        else { return nil }
        context.draw(piece, in: CGRect(x: 0, y: 0, width: piece.width, height: piece.height))
        return context.makeImage()
    }

    /// 只读图片头,不解码。
    private nonisolated static func pixelSize(of source: CGImageSource) -> (width: Int, height: Int)? {
        guard let properties = CGImageSourceCopyPropertiesAtIndex(source, 0, nil) as NSDictionary?,
              let width = properties[kCGImagePropertyPixelWidth] as? Int,
              let height = properties[kCGImagePropertyPixelHeight] as? Int
        else { return nil }
        return (width, height)
    }

    /// 用两种语言设置各读一遍文字,再接上图里二维码与条码的内容,相同的行只留一份;文字读取失败返回 nil。
    private nonisolated static func readLines(with handler: VNImageRequestHandler) -> [String]? {
        let automatic = makeRequest(languages: nil)
        let chineseFirst = makeRequest(languages: chineseFirstLanguages)
        do {
            try handler.perform([automatic, chineseFirst])
        } catch {
            return nil
        }
        let primary = lines(of: automatic)
        var seen = Set(primary)
        return primary + (lines(of: chineseFirst) + codePayloads(with: handler)).filter { seen.insert($0).inserted }
    }

    /// 图里二维码与条码解出的内容,读不出文字的(纯二进制数据)忽略。
    /// 码只是锦上添花:这一步失败不影响已经读到的文字,所以单独执行、失败时当作没有码。
    private nonisolated static func codePayloads(with handler: VNImageRequestHandler) -> [String] {
        let request = VNDetectBarcodesRequest()
        guard (try? handler.perform([request])) != nil else { return [] }
        return (request.results ?? [])
            .compactMap { $0.payloadStringValue?.trimmingCharacters(in: .whitespacesAndNewlines) }
            .filter { !$0.isEmpty }
    }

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
