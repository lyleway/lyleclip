import AppKit

/// 把 NSPasteboard 读成纯数据快照。注入 pasteboard 以便用私有命名剪贴板做测试,不污染系统剪贴板。
struct PasteboardReader {
    /// 自己写入剪贴板时附带的标记,采集端据此跳过,避免把"粘贴"再记成一条新历史。
    static let internalMarker = NSPasteboard.PasteboardType("io.github.lyleway.lyleclip.internal")

    var pasteboard: NSPasteboard = .general

    var changeCount: Int { pasteboard.changeCount }

    /// 刚被 clearContents 清空、内容还没写入的剪贴板。
    var isEmpty: Bool { pasteboard.types?.isEmpty ?? true }

    /// 返回 nil 表示这次变化由本应用自己产生。
    func snapshot(sourceBundleID: String?, sourceName: String?) -> PasteboardSnapshot? {
        let types = pasteboard.types ?? []
        guard !types.contains(Self.internalMarker) else { return nil }

        let string = pasteboard.string(forType: .string)
        var snapshot = PasteboardSnapshot(
            types: types.map(\.rawValue),
            string: string,
            sourceBundleID: sourceBundleID,
            sourceName: sourceName
        )
        snapshot.fileURLs = fileURLs()
        if string != nil {
            // 富文本只在有文本时读取:纯图片复制不需要把可能很大的 RTF/HTML 也读出来
            snapshot.rtf = pasteboard.data(forType: .rtf)
            snapshot.html = pasteboard.data(forType: .html)
        } else if snapshot.fileURLs.isEmpty {
            let image = ImageFormat.firstAvailable { pasteboard.data(forType: NSPasteboard.PasteboardType($0)) }
            (snapshot.imageData, snapshot.imageExtension) = (image?.data, image?.format.fileExtension)
        }
        return snapshot
    }

    private func fileURLs() -> [URL] {
        pasteboard.readObjects(forClasses: [NSURL.self], options: [.urlReadingFileURLsOnly: true]) as? [URL] ?? []
    }
}
