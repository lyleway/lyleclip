import AppKit
import CoreImage
import Foundation
import ImageIO
import UniformTypeIdentifiers

/// 识别相关测试共用的文字图片。
enum TextImage {
    /// 白底黑字的单行文字图(PNG),Vision 在任何机器上都能稳定识别。
    static func render(_ text: String, width: Int = 640, fontSize: CGFloat = 64) -> Data {
        draw(width: width, height: 160) { drawLine(text, at: NSPoint(x: 24, y: 48), fontSize: fontSize) }
    }

    /// 在当前绘图环境里写一行黑色文字。
    static func drawLine(_ text: String, at point: NSPoint, fontSize: CGFloat) {
        (text as NSString).draw(
            at: point,
            withAttributes: [.font: NSFont.systemFont(ofSize: fontSize, weight: .regular), .foregroundColor: NSColor.black]
        )
    }

    /// 白底黑字的整页文字(PNG):每行等宽小字,从上到下相隔 `lineHeight` 像素。
    /// 页面很大而字很小,正是 Vision 缩小输入后最先读丢的那种图。
    static func renderLines(_ lines: [String], width: Int, height: Int, fontSize: CGFloat, lineHeight: CGFloat) -> Data {
        draw(width: width, height: height) {
            for (row, line) in lines.enumerated() {
                (line as NSString).draw(
                    at: NSPoint(x: 40, y: CGFloat(height) - 50 - CGFloat(row) * lineHeight),
                    withAttributes: [.font: NSFont.monospacedSystemFont(ofSize: fontSize, weight: .regular), .foregroundColor: NSColor.black]
                )
            }
        }
    }

    /// 把图的像素逆时针转 90° 存成 JPEG,并标上"显示时顺时针转 90°"的方向标记(EXIF 方向 6):
    /// 像竖着拍的手机照片那样,文件里的像素是躺着的,看图软件按标记转正。
    static func rotatedJPEG(from png: Data) -> Data {
        let page = CIImage(data: png)!
        let lying = page.oriented(.left)
        let pixels = CIContext().createCGImage(lying, from: lying.extent)!
        let output = NSMutableData()
        let destination = CGImageDestinationCreateWithData(output, UTType.jpeg.identifier as CFString, 1, nil)!
        CGImageDestinationAddImage(destination, pixels, [kCGImagePropertyOrientation: 6] as CFDictionary)
        CGImageDestinationFinalize(destination)
        return output as Data
    }

    /// 写进临时文件并返回地址,调用方负责删除。
    static func write(_ data: Data, pathExtension: String = "png") throws -> URL {
        let url = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-ocr-\(UUID().uuidString).\(pathExtension)")
        try data.write(to: url)
        return url
    }

    /// 白底画布(PNG);`content` 在画布的绘图环境里执行,原点在左下角。
    static func draw(width: Int, height: Int, _ content: () -> Void) -> Data {
        let rep = NSBitmapImageRep(
            bitmapDataPlanes: nil, pixelsWide: width, pixelsHigh: height, bitsPerSample: 8, samplesPerPixel: 4,
            hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0
        )!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        NSColor.white.setFill()
        NSRect(x: 0, y: 0, width: width, height: height).fill()
        content()
        NSGraphicsContext.restoreGraphicsState()
        return rep.representation(using: .png, properties: [:])!
    }
}
