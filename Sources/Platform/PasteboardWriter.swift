import AppKit

enum PasteboardWriteError: Error {
    case contentUnavailable(Int64)
}

/// 把历史条目写回剪贴板。每次写入都带 internalMarker,不会被采集端重复记录。
@MainActor
struct PasteboardWriter {
    var pasteboard: NSPasteboard = .general
    let store: ClipStore

    /// 写入一条或多条历史。单条时 `mode` 决定是否带来源格式;多条时文本合并成一段(`mode` 决定符号),
    /// 文件与图片各自作为独立的剪贴板条目一并写入,接收方能接受哪些就取哪些。
    /// 所有内容读取成功后才清空剪贴板,读取失败不会破坏用户当前的剪贴板。
    func write(_ items: [ClipItem], mode: PasteMode) throws {
        guard !items.isEmpty else { return }
        var texts: [String] = []
        var rich: RichPasteboardData?
        var others: [NSPasteboardWriting] = []

        for item in items {
            switch item.kind {
            case .text, .link, .code, .color:
                guard let text = try store.fullContent(of: item.id) else { throw PasteboardWriteError.contentUnavailable(item.id) }
                texts.append(text)
                if items.count == 1, mode == .original { rich = try store.richData(of: item.id) }
            case .image:
                others.append(try imageEntry(for: item))
            case .file:
                guard let paths = try store.fullContent(of: item.id) else { throw PasteboardWriteError.contentUnavailable(item.id) }
                others += paths.split(separator: "\n").map { URL(fileURLWithPath: String($0)) as NSURL as NSPasteboardWriting }
            }
        }

        var objects = others
        if !texts.isEmpty { objects.insert(textEntry(texts, mode: mode, rich: rich), at: 0) }
        commit(objects)
    }

    /// 写入一段不属于任何历史条目的文字,比如图片里识别出的文字。
    func write(text: String) {
        commit([textEntry([text], mode: .original, rich: nil)])
    }

    // MARK: - Private

    private func commit(_ objects: [NSPasteboardWriting]) {
        pasteboard.clearContents()
        pasteboard.writeObjects(objects)
        pasteboard.setData(Data(), forType: PasteboardReader.internalMarker)
    }

    private func textEntry(_ texts: [String], mode: PasteMode, rich: RichPasteboardData?) -> NSPasteboardItem {
        let entry = NSPasteboardItem()
        entry.setString(ClipTextJoiner.join(texts, mode: mode), forType: .string)
        if let rtf = rich?.rtf { entry.setData(rtf, forType: .rtf) }
        if let html = rich?.html { entry.setData(html, forType: .html) }
        return entry
    }

    private func imageEntry(for item: ClipItem) throws -> NSPasteboardItem {
        guard let url = store.imageURL(for: item) else { throw PasteboardWriteError.contentUnavailable(item.id) }
        let entry = NSPasteboardItem()
        let format = ImageFormat(fileExtension: url.pathExtension) ?? .png
        entry.setData(try Data(contentsOf: url), forType: NSPasteboard.PasteboardType(format.typeIdentifier))
        return entry
    }
}
