import AppKit

/// 菜单栏图标的图片。有新版本时在符号的右上角叠一个小圆点;仍是模板图片,浅色与深色菜单栏下都由系统着色。
enum StatusItemImage {
    /// 圆点再大就会咬掉「暂停」符号里右边的竖条。
    static let badgeDiameter: CGFloat = 5.5
    /// 圆点四周挖掉的一圈:圆点不会和符号的线条糊在一起。
    static let badgeGap: CGFloat = 1

    static func make(symbolName: String, showsBadge: Bool) -> NSImage? {
        guard let symbol = NSImage(systemSymbolName: symbolName, accessibilityDescription: "LyleClip") else { return nil }
        symbol.isTemplate = true
        guard showsBadge else { return symbol }

        // 与不带圆点的图标同样大小、同样对齐:圆点出现时图标不能跳动
        let image = NSImage(size: symbol.size, flipped: false) { bounds in
            symbol.draw(in: bounds)
            let dot = NSRect(
                x: bounds.maxX - badgeDiameter, y: bounds.maxY - badgeDiameter, width: badgeDiameter, height: badgeDiameter
            )
            let context = NSGraphicsContext.current
            context?.compositingOperation = .clear
            NSBezierPath(ovalIn: dot.insetBy(dx: -badgeGap, dy: -badgeGap)).fill()
            context?.compositingOperation = .sourceOver
            NSColor.black.setFill()
            NSBezierPath(ovalIn: dot).fill()
            return true
        }
        image.isTemplate = true
        image.alignmentRect = symbol.alignmentRect
        image.accessibilityDescription = symbol.accessibilityDescription
        return image
    }
}
