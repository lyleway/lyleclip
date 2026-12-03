import AppKit

// 渲染 AppIcon.iconset 里各尺寸的 PNG,由 scripts/make-icon.sh 调用。
// 版式遵循 macOS 图标网格:1024 画布里主体占 824,四周留给投影。

enum IconError: Error {
    case bitmapUnavailable
    case encodingFailed
}

let canvas: CGFloat = 1024
let bodyRect = NSRect(x: 100, y: 100, width: 824, height: 824)
let clipboardHeight: CGFloat = 540

/// 指数 6.5 的超椭圆:边比普通圆角矩形更平直,拐角过渡连续,接近系统图标的轮廓。
func squirclePath(in rect: NSRect, exponent: Double = 6.5) -> NSBezierPath {
    let path = NSBezierPath()
    let steps = 720
    for step in 0...steps {
        let angle = Double(step) / Double(steps) * 2 * .pi
        let cosine = cos(angle)
        let sine = sin(angle)
        let point = NSPoint(
            x: rect.midX + rect.width / 2 * CGFloat(copysign(pow(abs(cosine), 2 / exponent), cosine)),
            y: rect.midY + rect.height / 2 * CGFloat(copysign(pow(abs(sine), 2 / exponent), sine))
        )
        if step == 0 { path.move(to: point) } else { path.line(to: point) }
    }
    path.close()
    return path
}

func softShadow(offset: CGFloat, blur: CGFloat, alpha: CGFloat) -> NSShadow {
    let shadow = NSShadow()
    shadow.shadowOffset = NSSize(width: 0, height: -offset)
    shadow.shadowBlurRadius = blur
    shadow.shadowColor = NSColor.black.withAlphaComponent(alpha)
    return shadow
}

/// 剪贴板后面向右上方错开的两张半透明卡片,表示"历史记录"。
func drawHistoryStack(behind clipboard: NSRect) {
    let cardSize = NSSize(width: clipboard.width, height: clipboard.height * 0.94)
    for (step, alpha) in [(2, 0.20), (1, 0.38)] as [(CGFloat, CGFloat)] {
        let card = NSRect(
            x: clipboard.minX + step * 44, y: clipboard.minY + step * 36 + 6,
            width: cardSize.width, height: cardSize.height
        )
        NSColor.white.withAlphaComponent(alpha).setFill()
        NSBezierPath(roundedRect: card, xRadius: 58, yRadius: 58).fill()
    }
}

func drawIcon() throws {
    let body = squirclePath(in: bodyRect)
    let top = NSColor(srgbRed: 0.42, green: 0.45, blue: 1.00, alpha: 1)
    let bottom = NSColor(srgbRed: 0.22, green: 0.19, blue: 0.80, alpha: 1)

    NSGraphicsContext.saveGraphicsState()
    softShadow(offset: 14, blur: 30, alpha: 0.35).set()
    bottom.setFill()
    body.fill()
    NSGraphicsContext.restoreGraphicsState()

    NSGradient(colors: [top, bottom])?.draw(in: body, angle: -90)

    // 上半部淡淡的高光,让方块有立体感
    NSGraphicsContext.saveGraphicsState()
    body.addClip()
    let upperHalf = NSRect(x: bodyRect.minX, y: bodyRect.midY, width: bodyRect.width, height: bodyRect.height / 2)
    NSGradient(colors: [NSColor.white.withAlphaComponent(0.20), NSColor.white.withAlphaComponent(0)])?.draw(in: upperHalf, angle: -90)
    NSGraphicsContext.restoreGraphicsState()

    let configuration = NSImage.SymbolConfiguration(pointSize: clipboardHeight, weight: .medium)
        .applying(NSImage.SymbolConfiguration(paletteColors: [.white]))
    guard let glyph = NSImage(systemSymbolName: "clipboard.fill", accessibilityDescription: nil)?
        .withSymbolConfiguration(configuration) else { throw IconError.bitmapUnavailable }
    let glyphScale = clipboardHeight / glyph.size.height
    let glyphSize = NSSize(width: glyph.size.width * glyphScale, height: clipboardHeight)
    // 整体向左下略移,抵消右上方卡片带来的视觉重心偏移
    let clipboard = NSRect(
        x: bodyRect.midX - glyphSize.width / 2 - 52, y: bodyRect.midY - glyphSize.height / 2 - 28,
        width: glyphSize.width, height: glyphSize.height
    )
    drawHistoryStack(behind: clipboard)

    NSGraphicsContext.saveGraphicsState()
    softShadow(offset: 10, blur: 22, alpha: 0.30).set()
    glyph.draw(in: clipboard)
    NSGraphicsContext.restoreGraphicsState()
}

func renderPNG(pixels: Int) throws -> Data {
    guard let rep = NSBitmapImageRep(
        bitmapDataPlanes: nil, pixelsWide: pixels, pixelsHigh: pixels, bitsPerSample: 8, samplesPerPixel: 4,
        hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
    ), let context = NSGraphicsContext(bitmapImageRep: rep) else { throw IconError.bitmapUnavailable }

    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = context
    context.cgContext.scaleBy(x: CGFloat(pixels) / canvas, y: CGFloat(pixels) / canvas)
    defer { NSGraphicsContext.restoreGraphicsState() }
    try drawIcon()

    guard let png = rep.representation(using: .png, properties: [:]) else { throw IconError.encodingFailed }
    return png
}

guard CommandLine.arguments.count == 2 else {
    FileHandle.standardError.write(Data("usage: make-icon <output .iconset directory>\n".utf8))
    exit(2)
}
let outputDirectory = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
try FileManager.default.createDirectory(at: outputDirectory, withIntermediateDirectories: true)
for base in [16, 32, 128, 256, 512] {
    for scale in [1, 2] {
        let name = "icon_\(base)x\(base)\(scale == 2 ? "@2x" : "").png"
        try renderPNG(pixels: base * scale).write(to: outputDirectory.appendingPathComponent(name))
    }
}
