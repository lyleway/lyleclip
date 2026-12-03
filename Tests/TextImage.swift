import AppKit
import Foundation

/// 识别相关测试共用的文字图片。
enum TextImage {
    /// 白底黑字的单行文字图(PNG),Vision 在任何机器上都能稳定识别。
    static func render(_ text: String, width: Int = 640, fontSize: CGFloat = 64) -> Data {
        let rep = NSBitmapImageRep(
            bitmapDataPlanes: nil, pixelsWide: width, pixelsHigh: 160, bitsPerSample: 8, samplesPerPixel: 4,
            hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
        )!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        NSColor.white.setFill()
        NSRect(x: 0, y: 0, width: width, height: 160).fill()
        (text as NSString).draw(
            at: NSPoint(x: 24, y: 48),
            withAttributes: [.font: NSFont.systemFont(ofSize: fontSize, weight: .regular), .foregroundColor: NSColor.black]
        )
        NSGraphicsContext.restoreGraphicsState()
        return rep.representation(using: .png, properties: [:])!
    }

    /// 写进临时文件并返回地址,调用方负责删除。
    static func write(_ data: Data) throws -> URL {
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-ocr-\(UUID().uuidString).png")
        try data.write(to: url)
        return url
    }
}
