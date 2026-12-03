import Foundation
import Testing

@Suite struct ClassifierTests {
    static let codeSamples = [
        "def hello_world():\n    print(\"Hello, World!\")",
        "import UIKit\n\nclass A: UIViewController {\n    override func viewDidLoad() {\n        super.viewDidLoad()\n    }\n}",
        "const x = 1;\nfunction f(a, b) {\n  return a + b;\n}",
        "{\"a\": 1, \"b\": [1, 2, 3]}",
        "<div class=\"a\">\n  <span>hi</span>\n</div>",
        "SELECT id, name FROM users WHERE id = 1;",
        "#include <stdio.h>\nint main() {\n  return 0;\n}",
    ]

    static let proseSamples = [
        "Hello, this is a simple text message....",
        "Your feedback is crucial to us, so please feel free to contact us at any time.",
        "return to sender",
        "class of 2019 reunion",
        "今天下午三点开会,请带上电脑。",
        "Dear [Recipient's Name],\n\nI hope this email finds you well.",
        "Meeting notes:\n- buy milk\n- call Bob",
        "see you at 5pm (or later)",
        "foo(bar) is a function name",
    ]

    @Test(arguments: codeSamples)
    func detectsCode(sample: String) {
        #expect(ContentClassifier.classify(sample) == .code)
    }

    @Test(arguments: proseSamples)
    func keepsProseAsText(sample: String) {
        #expect(ContentClassifier.classify(sample) == .text)
    }

    /// 采集在主线程上执行,分类耗时若随单词长度平方增长,复制一串长哈希或 DNA 序列就会冻结整个应用。
    @Test(arguments: [
        String(repeating: "x", count: 8_000),
        String(repeating: "deadbeef", count: 1_000),
        String(repeating: "0123456789", count: 800),
    ])
    func classifiesLongUnbrokenTextQuickly(sample: String) {
        var kind = ClipKind.code
        let cost = cpuSeconds { kind = ContentClassifier.classify(sample) }
        #expect(kind == .text)
        #expect(cost < 1)
    }

    @Test func boundsWorkAcrossSeveralLongLines() {
        let sample = Array(repeating: String(repeating: "x", count: 5_000), count: 3).joined(separator: "\n")
        let cost = cpuSeconds { _ = ContentClassifier.classify(sample) }
        #expect(cost < 1)
    }

    @Test func classifiesOverlongCodeLineByItsHead() {
        let minified = "function f(a,b){return a+b;}" + String(repeating: "var x=1;", count: 2_000)
        #expect(ContentClassifier.classify(minified) == .code)
    }

    @Test(arguments: ["https://example.com", "http://localhost:3000/path?q=1", "mailto:a@b.com", "  https://a.com/x  "])
    func detectsLinks(sample: String) {
        #expect(ContentClassifier.classify(sample) == .link)
    }

    @Test(arguments: ["https://", "hello world", "see https://a.com", "ftp:/broken"])
    func rejectsNonLinks(sample: String) {
        #expect(ContentClassifier.classify(sample) != .link)
    }

    @Test func parsesHexColorChannels() throws {
        let color = try #require(ColorParser.parse("#5F2EEA"))
        #expect(abs(color.red - 95.0 / 255) < 1e-9)
        #expect(abs(color.green - 46.0 / 255) < 1e-9)
        #expect(abs(color.blue - 234.0 / 255) < 1e-9)
        #expect(color.alpha == 1)
    }

    @Test func expandsShortHexAndReadsAlpha() throws {
        #expect(ColorParser.parse("#fff") == RGBAColor(red: 1, green: 1, blue: 1, alpha: 1))
        let translucent = try #require(ColorParser.parse("#00000080"))
        #expect(abs(translucent.alpha - 128.0 / 255) < 1e-9)
        #expect(ColorParser.parse("#f008") != nil)
    }

    @Test func parsesFunctionalNotation() throws {
        let color = try #require(ColorParser.parse("rgba(95, 46, 234, 0.5)"))
        #expect(abs(color.red - 95.0 / 255) < 1e-9)
        #expect(color.alpha == 0.5)
        #expect(ColorParser.parse("RGB(1 2 3)") != nil)
    }

    @Test(arguments: ["#GGG", "123456", "#12345", "rgb(300, 0, 0)", "color: #fff", "#", "rgba(1,2,3,2)"])
    func rejectsInvalidColors(sample: String) {
        #expect(ColorParser.parse(sample) == nil)
    }

    @Test func colorTakesPrecedenceOverOtherKinds() {
        #expect(ContentClassifier.classify("#5F2EEA") == .color)
    }
}
