import Foundation

/// 图片里识别出的文字(含二维码、条码的内容)的二次使用。
enum RecognizedText {
    /// 单独成行的 http / https 网址,按出现顺序,重复的只留一个。
    /// 二维码解出的网址独占一行;夹在正文里的网址靠不住(识别可能读错字符),不当作链接。
    /// 带用户名密码的网址(`https://google.com@evil.com`)最常被用来伪装去向,一律不算。
    static func links(in text: String) -> [URL] {
        var seen: Set<URL> = []
        return text.split(whereSeparator: \.isNewline).compactMap { line in
            let candidate = line.trimmingCharacters(in: .whitespaces)
            // `URL(string:)` 会自行转义空格,含空格的整行是一句话,不是网址
            guard !candidate.contains(where: \.isWhitespace),
                  let url = URL(string: candidate),
                  let scheme = url.scheme?.lowercased(), scheme == "http" || scheme == "https",
                  url.host?.isEmpty == false,
                  url.user == nil, url.password == nil,
                  seen.insert(url).inserted
            else { return nil }
            return url
        }
    }

    /// 菜单里让人确认去向的短写法:域名(含端口)始终完整,过长的路径与参数截断在末尾。
    static func destination(of url: URL, maxPathLength: Int = 24) -> String {
        let host = (url.host ?? "") + (url.port.map { ":\($0)" } ?? "")
        var path = url.path == "/" ? "" : url.path
        if let query = url.query { path += "?" + query }
        return host + (path.count > maxPathLength ? String(path.prefix(maxPathLength)) + "…" : path)
    }
}
