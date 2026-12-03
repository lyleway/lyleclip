import SwiftUI

/// 一张剪贴板卡片:统一的外框(背景、时间、快捷键提示、选中描边)+ 按类型变化的内容。
struct ClipCardView: View {
    let item: ClipItem
    /// 1...9 显示 ⌘N 提示,更靠后的条目没有快捷键。
    let shortcut: Int?
    let style: ListStyle
    let isSelected: Bool
    /// 鼠标悬停:用淡一些的选中描边提示"点击会选中这一张",键盘选中的卡片仍保持实线。
    let isHovering: Bool
    let imageURL: URL?

    @Environment(\.colorScheme) private var scheme

    private var palette: CardPalette { CardPalette(item: item, scheme: scheme) }
    private var shape: RoundedRectangle { RoundedRectangle(cornerRadius: Theme.cardCornerRadius, style: .continuous) }
    private var outlineOpacity: Double { isSelected ? 1 : (isHovering ? Theme.hoverOutlineOpacity : 0) }

    var body: some View {
        CardContentView(item: item, style: style, palette: palette, imageURL: imageURL)
            .padding(.horizontal, 14)
            .padding(.vertical, style == .compact ? 8 : 12)
            .frame(maxWidth: .infinity, minHeight: style == .grid ? nil : minHeight, alignment: .leading)
            .frame(height: style == .grid ? Self.gridTileHeight : nil)
            .background(palette.background)
            .overlay(alignment: .topTrailing) { metaLabel(ClipDateFormatter.string(for: item.date), hidden: style != .cards) }
            .overlay(alignment: style == .compact ? .trailing : .bottomTrailing) { metaLabel(shortcut.map { "⌘ \($0)" } ?? "", hidden: shortcut == nil) }
            .clipShape(shape)
            .overlay {
                // 选中与悬停描边都即时出现(键盘操作要立刻有反馈),只有悬停结束时缓慢淡出:
                // 指针快速扫过多张卡片时描边不会闪烁
                shape.strokeBorder(Theme.selectionOutline, lineWidth: 2)
                    .opacity(outlineOpacity)
                    .animation(isHovering ? nil : Theme.hoverFade, value: isHovering)
            }
            .contentShape(shape)
            .accessibilityElement(children: .combine)
            .accessibilityAddTraits(isSelected ? [.isButton, .isSelected] : .isButton)
    }

    /// 网格里每个 cell 高度由内容决定时同一行会参差不齐,固定高度才整齐。
    private static let gridTileHeight: CGFloat = 104

    private var minHeight: CGFloat {
        style == .compact ? 38 : 72
    }

    private func metaLabel(_ text: String, hidden: Bool) -> some View {
        Text(text)
            .font(.system(size: 10, weight: .medium))
            .monospacedDigit()
            .foregroundStyle(palette.meta)
            .padding(.horizontal, 12)
            .padding(.vertical, 6)
            .opacity(hidden ? 0 : 1)
    }
}

/// 卡片配色:随内容类型变化(代码卡片深色、颜色卡片用颜色本身)。
struct CardPalette {
    var background: Color
    var primary: Color
    var secondary: Color
    var meta: Color
    var color: RGBAColor?

    init(item: ClipItem, scheme: ColorScheme) {
        switch item.kind {
        case .code:
            background = Theme.codeBackground
            primary = Color(white: 0.92)
            secondary = Color(white: 0.62)
            meta = Color(white: 0.70)
        case .color:
            let parsed = ColorParser.parse(item.preview)
            color = parsed
            background = parsed?.swiftUIColor ?? Theme.cardFill(scheme)
            let dark = parsed?.prefersDarkText ?? (scheme == .light)
            primary = dark ? Color.black.opacity(0.78) : Color.white.opacity(0.88)
            secondary = dark ? Color.black.opacity(0.55) : Color.white.opacity(0.65)
            meta = secondary
        default:
            background = Theme.cardFill(scheme)
            primary = Color.primary
            secondary = Color.secondary
            meta = Color.secondary
        }
    }
}
