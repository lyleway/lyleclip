import AppKit

/// 剪贴板上的一种数据表示(UTI),用于 Pasteboard Viewer 展示。
struct PasteboardEntry: Identifiable, Equatable {
    var id: String { type }
    let type: String
    let byteCount: Int
    /// 可读的文本预览;二进制类型为 nil。
    let preview: String?
    let image: NSImage?

    static func == (lhs: PasteboardEntry, rhs: PasteboardEntry) -> Bool {
        lhs.type == rhs.type && lhs.byteCount == rhs.byteCount && lhs.preview == rhs.preview
    }
}

/// 读取剪贴板上全部类型及其内容,帮助用户理解"复制"实际放了什么(以及为什么某些内容被忽略)。
struct PasteboardInspector {
    private static let previewLimit = 20_000

    var pasteboard: NSPasteboard = .general

    func entries() -> [PasteboardEntry] {
        (pasteboard.types ?? []).map { type in
            let data = pasteboard.data(forType: type)
            return PasteboardEntry(
                type: type.rawValue,
                byteCount: data?.count ?? 0,
                preview: preview(of: data, type: type),
                image: image(from: data, type: type)
            )
        }
    }

    private func preview(of data: Data?, type: NSPasteboard.PasteboardType) -> String? {
        guard let data, !data.isEmpty else { return nil }
        if type == .rtf, let text = NSAttributedString(rtf: data, documentAttributes: nil)?.string {
            return String(text.prefix(Self.previewLimit))
        }
        let isTextual = type == .string || type == .html || type == .URL || type == .fileURL
            || type.rawValue.hasPrefix("public.utf8") || type.rawValue.hasPrefix("public.utf16")
            || type.rawValue.hasSuffix("plain-text") || type.rawValue.hasPrefix("org.nspasteboard")
        guard isTextual else { return nil }
        return String(data: data.prefix(Self.previewLimit * 4), encoding: .utf8).map { String($0.prefix(Self.previewLimit)) }
    }

    private func image(from data: Data?, type: NSPasteboard.PasteboardType) -> NSImage? {
        guard let data, ImageFormat.allCases.contains(where: { $0.typeIdentifier == type.rawValue }) else { return nil }
        return NSImage(data: data)
    }
}
