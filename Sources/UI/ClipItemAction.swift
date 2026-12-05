import SwiftUI

/// 卡片右键菜单里按内容才出现的单条动作。粘贴、编辑、加入列表、删除对所有类型都适用,不在此列。
enum ClipItemAction: Hashable {
    case openLink
    case showInFinder
    case saveToFile
    /// 复制图片里识别出的文字(含二维码、条码的内容)。
    case copyImageText
    /// 打开图片里识别出的网址。
    case openImageLink(URL)

    /// 一张图里最多列出几个网址:内容再多,菜单也不该变得比卡片还长。
    static let maxImageLinks = 3

    /// - Parameter imageText: 图片识别出的文字;其他类型与还没识别的图片为 nil。
    static func available(for kind: ClipKind, imageText: String? = nil) -> [ClipItemAction] {
        switch kind {
        case .link: [.openLink]
        case .file: [.showInFinder]
        case .text, .code: [.saveToFile]
        case .image: imageTextActions(for: imageText) + [.saveToFile]
        case .color: []
        }
    }

    var title: LocalizedStringKey {
        switch self {
        case .openLink: "Open Link"
        case .showInFinder: "Show in Finder"
        case .saveToFile: "Save as File…"
        case .copyImageText: "Copy Text in Image"
        case .openImageLink(let url): "Open \(RecognizedText.destination(of: url))"
        }
    }

    private static func imageTextActions(for text: String?) -> [ClipItemAction] {
        guard let text, !text.isEmpty else { return [] }
        return [.copyImageText] + RecognizedText.links(in: text).prefix(maxImageLinks).map(ClipItemAction.openImageLink)
    }
}
