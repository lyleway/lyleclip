import Foundation
import Testing

@MainActor @Suite struct CLIReadCommandTests {
    // MARK: - search

    @Test func searchListsTheNewestClipsFirstOnOneLineEach() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("search")
        #expect(result.exitCode == 0)
        #expect(result.errorOutput == "")
        // 图片没有文字内容,摘要用图里识别出的文字;多行文本压成一行
        #expect(result.output == """
            7  text   2027-01-15 07:59  deploy checklist
            6  image  2027-01-15 07:00  Invoice no. 2026-117
            5  file   2027-01-14 08:00  /Users/me/report.pdf /Users/me/other.txt
            4  color  2027-01-13 08:00  #336699
            3  code   2027-01-12 08:00  func deploy() {}
            2  link   2027-01-05 08:00  https://example.com/docs
            1  text   2026-12-16 08:00  quarterly planning notes second line

            """)
    }

    @Test func searchRightAlignsTheIdsAndNamesAnImageWithoutText() throws {
        let rig = try CLIRig()
        for index in 1...9 { try rig.store.save(makeDraft("note \(index)", kind: .text, date: rig.now.addingTimeInterval(Double(index)))) }
        try rig.store.save(makeImageDraft("blank", date: rig.now.addingTimeInterval(10)))
        let lines = rig.run("search", "-n", "2").output.split(separator: "\n")
        #expect(lines == ["10  image  2027-01-15 08:00  (image)", " 9  text   2027-01-15 08:00  note 9"])
    }

    @Test func searchFiltersByTextTypeAndAge() throws {
        let rig = try CLIRig().seed()
        func found(_ arguments: String...) -> [Int64] {
            rig.run(["search"] + arguments).output.split(separator: "\n").compactMap { Int64($0.split(separator: " ")[0]) }
        }
        #expect(found("deploy") == [rig.id("checklist"), rig.id("code")])
        #expect(found("deploy", "--type", "code") == [rig.id("code")])
        #expect(found("invoice", "--type", "image") == [rig.id("shot")], "图里的文字也能搜到")
        #expect(found("--type", "link") == [rig.id("docs")])
        #expect(found("--since", "7d") == ["checklist", "shot", "files", "color", "code"].map(rig.id), "十天前的链接和三十天前的笔记不在范围内")
        #expect(found("--since", "30m") == [rig.id("checklist")])
        #expect(found("--since", "1h") == [rig.id("checklist"), rig.id("shot")], "整一小时前的那条也在范围内")
        #expect(found("deploy", "checklist", "--since", "1d") == [rig.id("checklist")], "条件叠加,多个词都要满足")
    }

    @Test func searchSaysWhenTheResultsWereCutButOnlyOnStandardError() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("search", "-n", "2")
        #expect(result.output.split(separator: "\n").count == 2)
        #expect(result.errorOutput == "Showing 2 of 7. Use --limit to see more.\n")
        #expect(rig.run("search", "-n", "7").errorOutput == "")
    }

    @Test func searchWithNoMatchesSucceedsQuietly() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("search", "nothing-like-this")
        #expect(result == CLIResult())
        #expect(rig.run("search", "nothing-like-this", "--json").output == #"{"items":[],"total":0}"# + "\n")
    }

    @Test func searchJSONHasTheContractedFields() throws {
        let rig = try CLIRig().seed()
        let result = rig.run("search", "deploy", "--json")
        let expected = [
            #"{"items":["#,
            #"{"date":"\#(rig.iso(secondsAgo: 10))","id":7,"kind":"text","preview":"deploy checklist"},"#,
            #"{"date":"\#(rig.iso(secondsAgo: 3 * 86_400))","id":3,"kind":"code","preview":"func deploy() {}","source":"Xcode"}"#,
            #"],"total":2}"#,
        ].joined()
        #expect(result.output == expected + "\n", "键按字母序、紧凑、没有值的字段不输出")
        #expect(result.errorOutput == "")
    }

    @Test func searchJSONGivesAnImageItsPathAndRecognizedTextAsThePreview() throws {
        let rig = try CLIRig().seed()
        let shot = try #require(try rig.store.item(id: rig.id("shot")))
        let image = try #require(rig.store.imageURL(for: shot))
        let expected = #"{"items":[{"date":"\#(rig.iso(secondsAgo: 3_600))","id":6,"imagePath":"\#(image.path)","kind":"image","preview":"Invoice no. 2026-117"}],"total":1}"#
        #expect(rig.run("search", "--type", "image", "--json").output == expected + "\n")
    }

    @Test func searchJSONReportsTheTotalBeyondTheLimit() throws {
        let rig = try CLIRig().seed()
        let output = rig.run("search", "-n", "2", "--json").output
        #expect(output.hasSuffix(#"],"total":7}"# + "\n"))
        #expect(output.components(separatedBy: #""id":"#).count == 3, "只有两条结果")
        #expect(rig.run("search", "-n", "2", "--json").errorOutput == "", "JSON 模式下提示不混进任何一路输出")
    }

    @Test func longPreviewsAreCutInJSONAndInTheLines() throws {
        let rig = try CLIRig()
        let long = String(repeating: "abcdefghij", count: 50)
        try rig.store.save(makeDraft(long, kind: .text, date: rig.now))
        let json = rig.run("search", "--json").output
        #expect(json.contains(#""preview":"\#(String(long.prefix(200)))…""#))
        #expect(!json.contains(String(long.prefix(201))))
        let line = rig.run("search").output
        #expect(line.hasSuffix("  \(String(long.prefix(60)))…\n"))
    }

    // MARK: - get

    @Test func getPrintsTheContentExactlyAsStored() throws {
        let rig = try CLIRig().seed()
        let id = try rig.store.save(makeDraft("line one\nline two\n", kind: .text, date: rig.now))
        #expect(rig.run("get", "\(id)").output == "line one\nline two\n", "不增不减,可以直接接管道")
        #expect(rig.run("get", "\(rig.id("files"))").output == "/Users/me/report.pdf\n/Users/me/other.txt")
        #expect(rig.run("get", "\(rig.id("color"))").output == "#336699")
        #expect(rig.run("get", "\(id)").errorOutput == "")
    }

    @Test func getLatestIsTheNewestClip() throws {
        let rig = try CLIRig().seed()
        #expect(rig.run("get", "--latest").output == "deploy checklist")
        try rig.store.save(makeDraft("newer than all", kind: .text, date: rig.now))
        #expect(rig.run("get", "--latest").output == "newer than all")
    }

    @Test func getReturnsTheWholeContentNotThePreview() throws {
        let rig = try CLIRig()
        let long = String(repeating: "0123456789", count: 400)
        let id = try rig.store.save(makeDraft(long, kind: .text, date: rig.now))
        #expect(rig.run("get", "\(id)").output == long)
        #expect(rig.run("get", "\(id)", "--json").output.contains(#""content":"\#(long)""#))
    }

    @Test func getPrintsAnImagesFilePathAndItsJSONAddsTheRecognizedText() throws {
        let rig = try CLIRig().seed()
        let shot = try #require(try rig.store.item(id: rig.id("shot")))
        let image = try #require(rig.store.imageURL(for: shot))
        #expect(rig.run("get", "\(rig.id("shot"))").output == image.path + "\n")
        let expected = #"{"date":"\#(rig.iso(secondsAgo: 3_600))","id":6,"imagePath":"\#(image.path)","kind":"image","recognizedText":"Invoice no. 2026-117"}"#
        #expect(rig.run("get", "6", "--json").output == expected + "\n", "图片没有 content,有路径与识别出的文字")
    }

    @Test func getJSONForTextHasTheContentTitleAndSource() throws {
        let rig = try CLIRig().seed()
        try rig.store.setTitle("Deploy steps", for: rig.id("code"))
        let expected = #"{"content":"func deploy() {}","date":"\#(rig.iso(secondsAgo: 3 * 86_400))","id":3,"kind":"code","source":"Xcode","title":"Deploy steps"}"#
        #expect(rig.run("get", "3", "--json").output == expected + "\n")
    }

    @Test func getReportsAMissingClipWithExitCodeThree() throws {
        let rig = try CLIRig().seed()
        let plain = rig.run("get", "99")
        #expect(plain == CLIResult(errorOutput: "lyleclip: No clip with id 99.\n", exitCode: 3))
        let json = rig.run("get", "99", "--json")
        #expect(json == CLIResult(errorOutput: #"{"error":{"code":"not_found","message":"No clip with id 99."}}"# + "\n", exitCode: 3))
    }

    @Test func getLatestOnAnEmptyHistoryIsNotFound() throws {
        let rig = try CLIRig()
        #expect(rig.run("get", "--latest") == CLIResult(errorOutput: "lyleclip: The history is empty.\n", exitCode: 3))
    }

    @Test func clipsInTheTrashAreNotFound() throws {
        let rig = try CLIRig().seed()
        try rig.store.moveToTrash(ids: [rig.id("code")])
        #expect(rig.run("get", "\(rig.id("code"))").exitCode == 3)
        #expect(!rig.run("search", "deploy").output.contains("func deploy"))
    }
}
