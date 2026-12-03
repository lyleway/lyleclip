import Foundation

/// 把多条文本合并成一段:每条独占一行;列表模式给每条加行首符号,条目内部的换行缩进对齐,
/// 粘贴到 Markdown、备忘录里仍是一个完整的列表项。
enum ClipTextJoiner {
    static func join(_ texts: [String], mode: PasteMode) -> String {
        guard case .list(let marker) = mode else { return texts.joined(separator: "\n") }
        return texts.enumerated().map { index, text in
            let prefix = prefix(for: marker, at: index)
            let indent = String(repeating: " ", count: prefix.count)
            let lines = text.split(separator: "\n", omittingEmptySubsequences: false)
            let aligned = lines.enumerated().map { offset, line in
                offset == 0 || line.isEmpty ? String(line) : indent + line
            }
            return prefix + aligned.joined(separator: "\n")
        }.joined(separator: "\n")
    }

    private static func prefix(for marker: ListMarker, at index: Int) -> String {
        switch marker {
        case .dash: "- "
        case .star: "* "
        case .numbered: "\(index + 1). "
        }
    }
}
