import SwiftUI

extension ListStyle {
    /// 界面上的名称。面板顶栏与设置页共用,两处说法一致。
    var title: String {
        switch self {
        case .cards: String(localized: "Cards")
        case .compact: String(localized: "Compact")
        case .grid: String(localized: "Grid")
        }
    }

    var symbolName: String {
        switch self {
        case .cards: "rectangle.grid.1x2"
        case .compact: "list.bullet"
        case .grid: "square.grid.2x2"
        }
    }
}

/// 面板顶栏的列表样式切换器:三个图标并排,当前样式高亮,一次点击直达任一样式。
struct ListStyleSwitcher: View {
    static let segmentSize = CGSize(width: 22, height: 20)
    static let segmentSpacing: CGFloat = 2
    static let inset: CGFloat = 2

    let store: SettingsStore

    private var selection: ListStyle { store.settings.listStyle }

    var body: some View {
        HStack(spacing: Self.segmentSpacing) {
            ForEach(ListStyle.allCases, id: \.self) { style in
                segment(for: style)
            }
        }
        .padding(Self.inset)
        .background(RoundedRectangle(cornerRadius: 7, style: .continuous).fill(Color.primary.opacity(0.07)))
    }

    private func segment(for style: ListStyle) -> some View {
        let isSelected = style == selection
        return Button { store.settings.listStyle = style } label: {
            Image(systemName: style.symbolName)
                .font(.system(size: 11, weight: .medium))
                .foregroundStyle(isSelected ? Color.accentColor : Color.secondary)
                .frame(width: Self.segmentSize.width, height: Self.segmentSize.height)
                .background(RoundedRectangle(cornerRadius: 5, style: .continuous).fill(isSelected ? Color.primary.opacity(0.1) : .clear))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .help(style.title)
        .accessibilityLabel(style.title)
        .accessibilityAddTraits(isSelected ? .isSelected : [])
    }
}
