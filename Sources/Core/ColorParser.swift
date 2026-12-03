import Foundation

struct RGBAColor: Equatable {
    var red: Double
    var green: Double
    var blue: Double
    var alpha: Double = 1
}

/// 识别文本里的颜色值:`#RGB`、`#RGBA`、`#RRGGBB`、`#RRGGBBAA`、`rgb()`、`rgba()`。
/// 十六进制必须带 `#`,否则 "123456" 这类纯数字会被误判为颜色。
enum ColorParser {
    static func parse(_ text: String) -> RGBAColor? {
        let value = text.trimmingCharacters(in: .whitespacesAndNewlines)
        if value.hasPrefix("#") { return parseHex(value.dropFirst()) }
        let lowered = value.lowercased()
        if lowered.hasPrefix("rgb") { return parseFunctional(lowered) }
        return nil
    }

    private static func parseHex(_ digits: Substring) -> RGBAColor? {
        guard digits.allSatisfy(\.isHexDigit), [3, 4, 6, 8].contains(digits.count) else { return nil }
        let expanded = digits.count <= 4 ? digits.flatMap { [$0, $0] } : Array(digits)
        var channels: [Double] = []
        for index in stride(from: 0, to: expanded.count, by: 2) {
            guard let byte = UInt8(String(expanded[index...index + 1]), radix: 16) else { return nil }
            channels.append(Double(byte) / 255)
        }
        return RGBAColor(red: channels[0], green: channels[1], blue: channels[2], alpha: channels.count == 4 ? channels[3] : 1)
    }

    private static let functionalPattern = try! NSRegularExpression(
        pattern: #"^rgba?\(\s*(\d{1,3})\s*[, ]\s*(\d{1,3})\s*[, ]\s*(\d{1,3})\s*(?:[,/]\s*(\d*\.?\d+)\s*)?\)$"#
    )

    private static func parseFunctional(_ text: String) -> RGBAColor? {
        let range = NSRange(text.startIndex..., in: text)
        guard let match = functionalPattern.firstMatch(in: text, range: range) else { return nil }
        func number(_ group: Int) -> Double? {
            guard let groupRange = Range(match.range(at: group), in: text) else { return nil }
            return Double(text[groupRange])
        }
        guard let red = number(1), let green = number(2), let blue = number(3),
              red <= 255, green <= 255, blue <= 255 else { return nil }
        let alpha = number(4) ?? 1
        guard alpha <= 1 else { return nil }
        return RGBAColor(red: red / 255, green: green / 255, blue: blue / 255, alpha: alpha)
    }
}
