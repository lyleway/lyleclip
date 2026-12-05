import SwiftUI

/// 页脚右侧的类型筛选:图标本身就是状态(没有筛选 / 正在只看某一类),点开选择要看的类型。
/// 放在页脚而不是再添一行:顶栏的搜索框已经没有富余宽度,而筛选是偶尔才用的操作。
struct KindFilterMenu: View {
    var model: PanelViewModel

    private var isFiltering: Bool { model.kindFilter != nil }

    var body: some View {
        Menu {
            choice(nil)
            Divider()
            ForEach(ClipKind.allCases, id: \.self) { choice($0) }
        } label: {
            Image(systemName: isFiltering ? "line.3.horizontal.decrease.circle.fill" : "line.3.horizontal.decrease.circle")
                .font(.system(size: 12))
                .foregroundStyle(isFiltering ? Color.accentColor : Color.secondary)
        }
        .menuStyle(.button)
        .buttonStyle(.plain)
        .menuIndicator(.hidden)
        .fixedSize()
        .help("Filter by Type")
        .accessibilityLabel("Filter by Type")
        .accessibilityValue(model.kindFilter?.title ?? String(localized: "All Types"))
    }

    /// 菜单里一项:勾选的是当前类型。用开关而不是选择器,与右键菜单里「添加到列表」的勾选样式一致。
    private func choice(_ kind: ClipKind?) -> some View {
        Toggle(isOn: Binding(get: { model.kindFilter == kind }, set: { _ in model.showKind(kind) })) {
            if let kind {
                Label(kind.title, systemImage: kind.symbolName)
            } else {
                Label("All Types", systemImage: "tray.full")
            }
        }
    }
}
