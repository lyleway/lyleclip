import SwiftUI

/// 卡片右键菜单里按内容类型才出现的单条动作。粘贴、编辑、加入列表、删除对所有类型都适用,不在此列。
enum ClipItemAction: Hashable {
    case openLink
    case showInFinder
    case saveToFile

    static func available(for kind: ClipKind) -> [ClipItemAction] {
        switch kind {
        case .link: [.openLink]
        case .file: [.showInFinder]
        case .text, .code, .image: [.saveToFile]
        case .color: []
        }
    }

    var title: LocalizedStringKey {
        switch self {
        case .openLink: "Open Link"
        case .showInFinder: "Show in Finder"
        case .saveToFile: "Save as File…"
        }
    }
}
