import Foundation

extension ClipKind {
    /// 类型筛选的选项顺序:先「不限」(nil),再各个类型。筛选菜单与 ⌥⇥ 循环共用这一个顺序。
    static let filterChoices: [ClipKind?] = [nil] + allCases.map(Optional.some)

    /// 界面上的名称。类型筛选、页脚状态与智能列表的「内容类型」共用,各处说法一致。
    var title: String {
        switch self {
        case .text: String(localized: "Text")
        case .link: String(localized: "Link")
        case .code: String(localized: "Code")
        case .color: String(localized: "Color")
        case .image: String(localized: "Image")
        case .file: String(localized: "File")
        }
    }

    /// 与卡片上没有应用图标时的备用图标一致,在筛选菜单里一眼认得出是哪一类。
    var symbolName: String {
        switch self {
        case .text: "doc.text"
        case .link: "link"
        case .code: "chevron.left.forwardslash.chevron.right"
        case .color: "paintpalette"
        case .image: "photo"
        case .file: "doc"
        }
    }
}
