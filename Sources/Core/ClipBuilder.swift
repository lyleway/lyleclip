import CryptoKit
import Foundation

/// 一次剪贴板读取的纯数据快照。把 NSPasteboard 隔离在 App 层之外,采集逻辑因此可以脱离系统剪贴板测试。
struct PasteboardSnapshot: Equatable {
    var types: [String] = []
    var string: String?
    var rtf: Data?
    var html: Data?
    var imageData: Data?
    var imageExtension: String?
    var fileURLs: [URL] = []
    var sourceBundleID: String?
    var sourceName: String?
}

struct CaptureLimits: Equatable {
    var maxTextBytes = 2_000_000
    var maxImageBytes = 30_000_000
    var maxRichBytes = 1_000_000
}

enum ClipBuilder {
    /// 返回 nil 表示该次剪贴板内容应被忽略(命中忽略规则、为空或超过大小限制)。
    /// 优先级:文件 > 文本 > 图片。Excel、网页等会同时提供文本和渲染图,此时文本才是用户想要的。
    static func draft(
        from snapshot: PasteboardSnapshot,
        policy: ExclusionPolicy,
        limits: CaptureLimits = CaptureLimits(),
        now: Date = .now
    ) -> ClipDraft? {
        let text = snapshot.string
        if policy.shouldIgnore(sourceBundleID: snapshot.sourceBundleID, types: snapshot.types, text: text) {
            return nil
        }

        var draft: ClipDraft
        if !snapshot.fileURLs.isEmpty {
            let paths = snapshot.fileURLs.map(\.path).joined(separator: "\n")
            draft = makeDraft(kind: .file, content: paths, snapshot: snapshot, now: now)
        } else if let text, isCapturable(text, limits: limits) {
            draft = makeDraft(kind: ContentClassifier.classify(text), content: text, snapshot: snapshot, now: now)
            draft.rtf = snapshot.rtf.flatMap { $0.count <= limits.maxRichBytes ? $0 : nil }
            draft.html = snapshot.html.flatMap { $0.count <= limits.maxRichBytes ? $0 : nil }
        } else if let data = snapshot.imageData, !data.isEmpty, data.count <= limits.maxImageBytes {
            draft = makeDraft(kind: .image, content: "", snapshot: snapshot, now: now)
            draft.hash = digest(data)
            draft.imageData = data
            draft.imageExtension = snapshot.imageExtension ?? "png"
        } else {
            return nil
        }
        return draft
    }

    /// 用户在应用内手写的文本:不是从别处复制来的,不套用忽略规则,其余(分类、大小限制)与采集一致。
    static func draft(text: String, limits: CaptureLimits = CaptureLimits(), now: Date = .now) -> ClipDraft? {
        guard isCapturable(text, limits: limits) else { return nil }
        return makeDraft(kind: ContentClassifier.classify(text), content: text, snapshot: PasteboardSnapshot(), now: now)
    }

    /// 文本类内容的身份:类型加上去掉首尾空白与换行后的内容。
    /// 终端多带的换行、网页选区多带的空格不该让同一段文字变成两条;中间的空白属于内容本身,照样区分。
    /// 编辑文本后也用它重新计算。
    static func hash(kind: ClipKind, content: String) -> String {
        var hasher = SHA256()
        hasher.update(data: Data(kind.rawValue.utf8))
        hasher.update(data: Data([0]))
        // 先转成连续的 UTF-8(已经是就什么也不做),再把去掉首尾空白的部分直接喂给哈希:
        // 非原生存储的字符串若直接对子串取字节,要逐字符转码,大文本明显更慢
        var text = content
        text.makeContiguousUTF8()
        var body = trimmed(text)
        body.withUTF8 { hasher.update(bufferPointer: UnsafeRawBufferPointer($0)) }
        return hex(hasher.finalize())
    }

    // MARK: - Private

    private static func isCapturable(_ text: String, limits: CaptureLimits) -> Bool {
        !text.allSatisfy(\.isWhitespace) && text.utf8.count <= limits.maxTextBytes
    }

    private static func makeDraft(kind: ClipKind, content: String, snapshot: PasteboardSnapshot, now: Date) -> ClipDraft {
        ClipDraft(
            kind: kind,
            content: content,
            hash: hash(kind: kind, content: content),
            sourceBundleID: snapshot.sourceBundleID,
            sourceName: snapshot.sourceName,
            date: now
        )
    }

    private static func trimmed(_ text: String) -> Substring {
        guard let first = text.firstIndex(where: { !$0.isWhitespace }),
              let last = text.lastIndex(where: { !$0.isWhitespace }) else { return "" }
        return text[first...last]
    }

    private static func digest(_ data: Data) -> String {
        hex(SHA256.hash(data: data))
    }

    /// 取前 16 字节(128 位)已足够区分剪贴板历史里的内容。
    private static func hex(_ digest: SHA256.Digest) -> String {
        digest.prefix(16).map { String(format: "%02x", $0) }.joined()
    }
}
