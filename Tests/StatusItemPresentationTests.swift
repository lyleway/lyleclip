import AppKit
import Testing

/// 菜单栏图标随「暂停记录」与「有新版本」两个互不相干的状态变化。
@Suite struct StatusItemPresentationTests {
    @Test func theNormalIconCarriesNothingExtra() {
        let normal = StatusItemPresentation(isPaused: false, availableVersion: nil)
        #expect(normal.symbolName == "doc.on.clipboard")
        #expect(!normal.showsUpdateBadge)
        #expect(normal.updateMenuTitle == nil)
        #expect(!normal.tooltip.contains("\n"))
    }

    @Test func pausingOnlyChangesTheSymbol() {
        let paused = StatusItemPresentation(isPaused: true, availableVersion: nil)
        #expect(paused.symbolName == "pause.circle")
        #expect(!paused.showsUpdateBadge)
        #expect(paused.updateMenuTitle == nil)
    }

    @Test func aNewVersionAddsTheBadgeTheMenuItemAndASecondTooltipLine() {
        let normal = StatusItemPresentation(isPaused: false, availableVersion: nil)
        let update = StatusItemPresentation(isPaused: false, availableVersion: "1.2")
        #expect(update.symbolName == normal.symbolName, "新版本不能改变图标的符号")
        #expect(update.showsUpdateBadge)
        #expect(update.updateMenuTitle?.contains("1.2") == true)
        let lines = update.tooltip.components(separatedBy: "\n")
        #expect(lines.count == 2)
        #expect(lines[0] == normal.tooltip, "第一行仍是原来的操作提示")
        #expect(lines[1].contains("1.2"))
    }

    @Test func pausedAndANewVersionCanShowTogether() {
        let both = StatusItemPresentation(isPaused: true, availableVersion: "1.2")
        #expect(both.symbolName == "pause.circle")
        #expect(both.showsUpdateBadge)
        #expect(both.updateMenuTitle != nil)
    }

    @Test func theVersionIsShownAsGiven() {
        #expect(StatusItemPresentation(isPaused: false, availableVersion: "10.0.1").updateMenuTitle?.contains("10.0.1") == true)
    }
}

/// 带小圆点的图标:与原图标同样大小、同样对齐,只在右上角多出一个圆点,圆点四周是一圈空白。
@MainActor
@Suite struct StatusItemImageTests {
    private static let scale = 4
    private static let badgeDiameter = Double(StatusItemImage.badgeDiameter)
    private static let badgeGap = Double(StatusItemImage.badgeGap)

    /// 把图标画成位图:每个点用 scale × scale 个像素,透明度就是它在菜单栏里的形状(模板图片只看透明度)。
    private func render(_ image: NSImage) throws -> NSBitmapImageRep {
        let rep = try #require(NSBitmapImageRep(
            bitmapDataPlanes: nil, pixelsWide: Int(image.size.width) * Self.scale, pixelsHigh: Int(image.size.height) * Self.scale,
            bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
            colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
        ))
        rep.size = image.size
        let context = try #require(NSGraphicsContext(bitmapImageRep: rep))
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = context
        image.draw(in: NSRect(origin: .zero, size: image.size))
        NSGraphicsContext.restoreGraphicsState()
        return rep
    }

    private func alpha(_ rep: NSBitmapImageRep, x: Int, y: Int) -> CGFloat {
        rep.colorAt(x: x, y: y)?.alphaComponent ?? -1
    }

    private func image(_ symbol: String, badge: Bool) throws -> NSImage {
        try #require(StatusItemImage.make(symbolName: symbol, showsBadge: badge))
    }

    @Test(arguments: ["doc.on.clipboard", "pause.circle"])
    func theBadgedIconKeepsTheSizeAndAlignmentOfTheBareOne(symbol: String) throws {
        let bare = try image(symbol, badge: false)
        let badged = try image(symbol, badge: true)
        #expect(bare.isTemplate && badged.isTemplate, "菜单栏要靠模板图片自动适配浅色与深色")
        #expect(badged.size == bare.size, "圆点出现时图标不能跳动")
        #expect(badged.alignmentRect == bare.alignmentRect)
    }

    @Test(arguments: ["doc.on.clipboard", "pause.circle"])
    func onlyTheTopRightCornerChanges(symbol: String) throws {
        let bare = try render(image(symbol, badge: false))
        let badged = try render(image(symbol, badge: true))
        let corner = (Self.badgeDiameter + Self.badgeGap) * Double(Self.scale)
        var changed = 0
        for y in 0..<bare.pixelsHigh {
            for x in 0..<bare.pixelsWide {
                let inCorner = Double(x) >= Double(bare.pixelsWide) - corner - 1 && Double(y) <= corner + 1
                if !inCorner, abs(alpha(bare, x: x, y: y) - alpha(badged, x: x, y: y)) > 0.02 { changed += 1 }
            }
        }
        #expect(changed == 0, "圆点之外有 \(changed) 个像素变了")
    }

    @Test(arguments: ["doc.on.clipboard", "pause.circle"])
    func theDotIsSolidAndSeparatedFromTheSymbolByAGap(symbol: String) throws {
        let badged = try render(image(symbol, badge: true))
        let scale = Double(Self.scale)
        let centerX = Double(badged.pixelsWide) - Self.badgeDiameter / 2 * scale
        let centerY = Self.badgeDiameter / 2 * scale
        #expect(alpha(badged, x: Int(centerX), y: Int(centerY)) > 0.95, "圆点中心应是实心的")
        // 取圆点边缘与空白外缘的正中间:那里必须是透明的
        let gapOffset = (Self.badgeDiameter / 2 + Self.badgeGap / 2) * scale
        for (dx, dy) in [(-gapOffset, 0.0), (0.0, gapOffset)] {
            #expect(alpha(badged, x: Int(centerX + dx), y: Int(centerY + dy)) < 0.05, "圆点四周应留出空白")
        }
    }

    @Test func unknownSymbolsGiveNoImage() {
        #expect(StatusItemImage.make(symbolName: "no.such.symbol.exists", showsBadge: true) == nil)
        #expect(StatusItemImage.make(symbolName: "no.such.symbol.exists", showsBadge: false) == nil)
    }
}
