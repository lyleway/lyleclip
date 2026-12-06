import Testing

@Suite struct ReleaseVersionTests {
    private func version(_ text: String) throws -> ReleaseVersion {
        try #require(ReleaseVersion(text), "\(text) 应当是合法的版本号")
    }

    @Test func parsesDottedNumbersAndKeepsTheOriginalText() throws {
        #expect(try version("1.1.1").text == "1.1.1")
        #expect(try version("0.1.1").text == "0.1.1")
        #expect(try version("20").text == "20")
        #expect(try version("1.2.0").text == "1.2.0", "界面照原文显示,不能被规整成 1.2")
    }

    @Test func rejectsAnythingThatIsNotPlainDottedNumbers() {
        let invalid = [
            "", ".", "1.", ".1", "1..2", "v1.2", "1.2-beta", "1.2.x", " 1.2", "1.2 ", "-1", "+1", "1,2",
            "１.２", "١.٢", "99999999999999999999.1",
        ]
        for text in invalid {
            #expect(ReleaseVersion(text) == nil, "“\(text)” 不是正式发布的版本号")
        }
    }

    @Test func comparesSegmentsAsNumbersNotAsText() throws {
        #expect(try version("1.10") > version("1.9"))
        #expect(try version("1.1.1") > version("1.1"))
        #expect(try version("2") > version("1.99.99"))
        #expect(try version("0.1.1") > version("0.1.0"))
        #expect(try version("10.0") > version("9.9"))
    }

    @Test func missingTrailingSegmentsCountAsZero() throws {
        #expect(try version("1.2") == version("1.2.0"))
        #expect(try version("1.2") == version("1.2.0.0"))
        #expect(try version("1.2.0.1") > version("1.2"))
        #expect(!(try version("1.2") < version("1.2.0")))
    }
}
