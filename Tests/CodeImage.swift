import AppKit
import CoreImage

/// 识别相关测试共用的二维码与条码图片:用系统的生成器画,Vision 在任何机器上都能稳定读出。
enum CodeImage {
    enum Symbology: String, CaseIterable {
        case qr = "CIQRCodeGenerator"
        case code128 = "CICode128BarcodeGenerator"
    }

    private static let context = CIContext()

    /// 码的点阵,每个模块一个像素。
    private static func bitmap(_ payload: String, _ symbology: Symbology) -> CGImage {
        let filter = CIFilter(name: symbology.rawValue)!
        filter.setValue(Data(payload.utf8), forKey: "inputMessage")
        if symbology == .qr { filter.setValue("M", forKey: "inputCorrectionLevel") }
        let output = filter.outputImage!
        return context.createCGImage(output, from: output.extent)!
    }

    /// 在当前绘图环境里把码画在 `origin`,每个模块放大成 `scale`×`scale` 个像素(不插值,边缘锐利)。
    /// 返回占用的尺寸。码的四周要自己留白:没有静区就读不出来。
    @discardableResult
    static func draw(_ payload: String, _ symbology: Symbology = .qr, at origin: CGPoint, scale: Int) -> CGSize {
        let image = bitmap(payload, symbology)
        let size = CGSize(width: image.width * scale, height: image.height * scale)
        let graphics = NSGraphicsContext.current!.cgContext
        graphics.interpolationQuality = .none
        graphics.draw(image, in: CGRect(origin: origin, size: size))
        return size
    }

    /// 白底上单独一个码,四周各留 `margin` 像素。
    static func render(_ payload: String, _ symbology: Symbology = .qr, scale: Int = 8, margin: Int = 48) -> Data {
        let image = bitmap(payload, symbology)
        return TextImage.draw(width: image.width * scale + 2 * margin, height: image.height * scale + 2 * margin) {
            draw(payload, symbology, at: CGPoint(x: margin, y: margin), scale: scale)
        }
    }
}
