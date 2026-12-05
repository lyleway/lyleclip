import Foundation

/// 命令行输出里的一条剪贴。字段名是对外契约:脚本与 AI 工具按名字读取。
/// 可以新增字段,不能改名或删除;没有值的字段不输出。
struct CLIClip: Encodable, Equatable {
    let id: Int64
    let kind: ClipKind
    let title: String?
    let source: String?
    let date: Date
    /// 列表里的摘要。图片没有文字内容,用图里识别出的文字。
    var preview: String?
    /// `get` 给出完整内容;图片没有。
    var content: String?
    /// 图片文件的绝对路径,只有图片有。
    var imagePath: String?
    /// 图里识别出的文字(含二维码与条码),只有 `get` 给出。
    var recognizedText: String?

    init(item: ClipItem, imagePath: String?) {
        id = item.id
        kind = item.kind
        title = item.title
        source = item.sourceName ?? item.sourceBundleID
        date = item.date
        self.imagePath = imagePath
    }
}

/// `search --json` 的外层:`total` 是符合条件的总数,可以多于 `items` 里的条数。
struct CLISearchPayload: Encodable, Equatable {
    let total: Int
    let items: [CLIClip]
}

/// 出错时写到标准错误的 JSON。
struct CLIErrorPayload: Encodable, Equatable {
    struct Detail: Encodable, Equatable {
        let code: String
        let message: String
    }

    let error: Detail

    init(_ error: CLIError) {
        self.error = Detail(code: error.code, message: error.message)
    }
}

enum CLIRender {
    /// 摘要的字符数上限:AI 工具读输出是按量计费的,完整内容用 `get` 取。
    static let previewLength = 200
    private static let lineLength = 60

    /// 紧凑的单行 JSON,键按字母序排列,输出稳定。
    static func json<Value: Encodable>(_ value: Value) -> String {
        let encoder = JSONEncoder()
        encoder.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]
        encoder.dateEncodingStrategy = .iso8601
        let text = (try? encoder.encode(value)).flatMap { String(data: $0, encoding: .utf8) } ?? "{}"
        return text + "\n"
    }

    static func preview(_ text: String) -> String {
        text.count > previewLength ? String(text.prefix(previewLength)) + "…" : text
    }

    /// 每条一行:编号、类型、时间、摘要。摘要里的换行与连续空白压成一个空格,没有文字时写类型名。
    static func lines(_ clips: [CLIClip], timeZone: TimeZone) -> String {
        let idWidth = clips.map { String($0.id).count }.max() ?? 0
        let formatter = DateFormatter()
        formatter.locale = Locale(identifier: "en_US_POSIX")
        formatter.timeZone = timeZone
        formatter.dateFormat = "yyyy-MM-dd HH:mm"
        return clips.map { clip in
            let flattened = (clip.preview ?? "").split(whereSeparator: \.isWhitespace).joined(separator: " ")
            let text = flattened.isEmpty ? "(\(clip.kind.rawValue))" : shortened(flattened)
            let id = String(repeating: " ", count: idWidth - String(clip.id).count) + String(clip.id)
            let kind = clip.kind.rawValue.padding(toLength: 5, withPad: " ", startingAt: 0)
            return "\(id)  \(kind)  \(formatter.string(from: clip.date))  \(text)\n"
        }.joined()
    }

    static func errorLine(_ error: CLIError) -> String {
        var text = "lyleclip: \(error.message)\n"
        if case .usage = error { text += CLIHelp.hint }
        return text
    }

    private static func shortened(_ text: String) -> String {
        text.count > lineLength ? String(text.prefix(lineLength)) + "…" : text
    }
}
