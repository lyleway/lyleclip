import Foundation

enum ClipKind: String, CaseIterable, Codable {
    case text, link, code, color, image, file
}

/// 列表里展示用的剪贴板条目。preview 只含前 `ClipStore.previewLength` 个字符,
/// 完整内容需通过 `ClipStore.fullContent(of:)` 读取,避免大文本常驻内存。
struct ClipItem: Identifiable, Equatable, Hashable {
    let id: Int64
    var kind: ClipKind
    var preview: String
    var title: String?
    var sourceBundleID: String?
    var sourceName: String?
    var date: Date
    var imageFile: String?
    var byteSize: Int
}

/// 待写入存储的新条目(来自系统剪贴板的一次采集)。
struct ClipDraft: Equatable {
    var kind: ClipKind
    var content: String
    var hash: String
    var sourceBundleID: String?
    var sourceName: String?
    var rtf: Data?
    var html: Data?
    var imageData: Data?
    var imageExtension: String?
    var date: Date = .now
}

struct RichPasteboardData: Equatable {
    var rtf: Data?
    var html: Data?
}

/// 多条文本拼成列表时每条开头的符号。
enum ListMarker: Equatable {
    case dash, star, numbered
}

/// 粘贴方式:保留来源格式 / 仅纯文本 / 纯文本并给每条加列表符号。
enum PasteMode: Equatable {
    case original, plainText
    case list(ListMarker)
}

enum ListColor: String, CaseIterable, Codable {
    case cyan, blue, purple, pink, red, orange, green, gray
}

struct ClipList: Identifiable, Equatable, Hashable {
    let id: Int64
    var name: String
    var color: ListColor
    /// 非 nil 表示智能列表:成员由规则动态计算,而不是手动加入。
    var rules: SmartListRules?

    var isSmart: Bool { rules != nil }
}

/// 列表面板当前查看的范围。
enum ListScope: Hashable {
    case all
    case list(ClipList)
}

struct ItemQuery: Equatable {
    /// 面板一页的条目数,也是单次查询的默认上限。
    static let pageSize = 300

    var search = ""
    var scope: ListScope = .all
    /// 只要这一种类型;nil 为不限。与范围、搜索词叠加,三者同时满足才入选。
    var kind: ClipKind?
    /// 只要这个时刻(含)之后复制的;nil 为不限。同样与其余条件叠加。
    var since: Date?
    var limit = ItemQuery.pageSize
}
