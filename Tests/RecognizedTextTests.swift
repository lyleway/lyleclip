import Foundation
import Testing

@Suite struct RecognizedTextTests {
    private func links(_ text: String) -> [String] {
        RecognizedText.links(in: text).map(\.absoluteString)
    }

    @Test func aWholeLineWebAddressIsALink() {
        #expect(links("https://example.com/pay?id=42") == ["https://example.com/pay?id=42"])
        #expect(links("http://example.com") == ["http://example.com"])
        #expect(links("  https://example.com/a  ") == ["https://example.com/a"], "行首行尾的空白不算")
        #expect(links("HTTPS://EXAMPLE.COM/A") == ["HTTPS://EXAMPLE.COM/A"], "全大写是二维码为了省空间的常见写法")
    }

    @Test func linksKeepTheirOrderAndAreListedOnce() {
        let text = "Scan me\nhttps://b.example\nhttps://a.example\nhttps://b.example"
        #expect(links(text) == ["https://b.example", "https://a.example"])
    }

    @Test func addressesInsideSentencesAreNotLinks() {
        #expect(links("Visit https://example.com today").isEmpty)
        #expect(links("https://example.com is down").isEmpty, "识别可能读错字符,夹在正文里的网址不当作链接")
        #expect(links("see https://example.com").isEmpty)
    }

    @Test func onlyWebSchemesAreLinks() {
        let payloads = [
            "mailto:me@example.com", "tel:+15551234567", "file:///etc/passwd", "javascript:alert(1)",
            "ftp://example.com/file", "weixin://dl/business", "WIFI:T:WPA;S:Home;P:secret;;", "example.com/no-scheme",
        ]
        for payload in payloads { #expect(links(payload).isEmpty, "\(payload)") }
    }

    @Test func addressesWithoutAHostAreNotLinks() {
        #expect(links("https://").isEmpty)
        #expect(links("http:///path").isEmpty)
    }

    @Test func addressesThatDisguiseTheirDestinationAreNotLinks() {
        #expect(links("https://accounts.google.com@evil.example/login").isEmpty)
        #expect(links("https://user:secret@example.com").isEmpty)
    }

    @Test func multiLinePayloadsAreSplitIntoLines() {
        #expect(links("BEGIN:VCARD\nURL:https://example.com\nEND:VCARD").isEmpty)
        #expect(links("https://one.example\r\nhttps://two.example") == ["https://one.example", "https://two.example"])
    }

    @Test func noTextHasNoLinks() {
        #expect(links("").isEmpty)
        #expect(links("\n\n  \n").isEmpty)
    }

    @Test func destinationShowsTheWholeHostAndTrimsOnlyTheTail() throws {
        func destination(_ address: String, limit: Int = 24) throws -> String {
            RecognizedText.destination(of: try #require(URL(string: address)), maxPathLength: limit)
        }
        #expect(try destination("https://example.com/") == "example.com")
        #expect(try destination("https://example.com") == "example.com")
        #expect(try destination("https://example.com/pay/9") == "example.com/pay/9")
        #expect(try destination("https://example.com:8443/pay?id=42") == "example.com:8443/pay?id=42")
        #expect(try destination("https://example.com/0123456789012345678901234567890", limit: 10) == "example.com/012345678…")

        let spoof = "accounts.google.com.account-verify.evil.example"
        #expect(try destination("https://\(spoof)/\(String(repeating: "a", count: 200))").hasPrefix(spoof), "域名再长也完整显示,不被省略号吃掉")
    }

    @Test func lookalikeDomainsAreShownInTheirTrueForm() throws {
        // 全部用西里尔字母拼成的 "apple",肉眼与拉丁字母的 apple 无法分辨
        let lookalike = "https://\u{0430}\u{0440}\u{0440}\u{04CF}\u{0435}.com/login"
        let url = try #require(RecognizedText.links(in: lookalike).first)

        #expect(RecognizedText.destination(of: url) == "xn--80ak6aa92e.com/login", "冒充的域名以真实的 punycode 形式显示,不会看起来像 apple.com")
    }
}
