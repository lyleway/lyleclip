import Foundation
import Testing

@Suite struct ReleaseFeedTests {
    private struct Entry {
        var tag: String
        var isDraft = false
        var isPrerelease = false
        var url: String?
    }

    /// GitHub 发布列表里每一项都带着远多于我们所需的字段,夹带进来以确认多余的字段不会妨碍解析。
    private func feed(_ entries: [Entry]) -> Data {
        let items = entries.map { entry in
            """
            {"url":"https://api.github.com/repos/lyleway/lyleclip/releases/1","id":1,"tag_name":"\(entry.tag)",
            "name":"\(entry.tag)","draft":\(entry.isDraft),"prerelease":\(entry.isPrerelease),
            "html_url":"\(entry.url ?? "https://github.com/lyleway/lyleclip/releases/tag/\(entry.tag)")",
            "assets":[{"name":"LyleClip.dmg","size":1}],"body":"notes"}
            """
        }
        return Data("[\(items.joined(separator: ","))]".utf8)
    }

    private func macOSLatest(_ entries: [Entry], includesPrereleases: Bool = false) throws -> ReleaseInfo? {
        try ReleaseFeed.latest(in: feed(entries), tagPrefix: ReleaseFeed.macOSTagPrefix, includesPrereleases: includesPrereleases)
    }

    @Test func picksTheHighestVersionNoMatterTheOrder() throws {
        let release = try #require(try macOSLatest([Entry(tag: "v1.1"), Entry(tag: "v1.1.1"), Entry(tag: "v1.0.9")]))
        #expect(release.version.text == "1.1.1")
        #expect(release.url.absoluteString == "https://github.com/lyleway/lyleclip/releases/tag/v1.1.1")

        let reversed = try #require(try macOSLatest([Entry(tag: "v1.0.9"), Entry(tag: "v1.1.1"), Entry(tag: "v1.1")]))
        #expect(reversed.version.text == "1.1.1")
    }

    @Test func comparesVersionsAsNumbers() throws {
        let release = try #require(try macOSLatest([Entry(tag: "v1.9"), Entry(tag: "v1.10"), Entry(tag: "v1.2")]))
        #expect(release.version.text == "1.10", "1.10 比 1.9 新,不能按字典序比")
    }

    /// 同一个仓库里 Windows 版的发布(windows-v0.1.1)不能被当成 macOS 的新版本,反过来也一样。
    @Test func eachPlatformOnlySeesItsOwnReleases() throws {
        let entries = [Entry(tag: "windows-v0.1.1", isPrerelease: true), Entry(tag: "v1.1.1"), Entry(tag: "windows-v0.1.0", isPrerelease: true)]
        let data = feed(entries)

        let mac = try #require(try ReleaseFeed.latest(in: data, tagPrefix: "v"))
        #expect(mac.version.text == "1.1.1")
        let windows = try #require(try ReleaseFeed.latest(in: data, tagPrefix: "windows-v", includesPrereleases: true))
        #expect(windows.version.text == "0.1.1")
        #expect(windows.url.absoluteString == "https://github.com/lyleway/lyleclip/releases/tag/windows-v0.1.1")

        #expect(try macOSLatest([Entry(tag: "windows-v9.9.9")]) == nil)
        #expect(try ReleaseFeed.latest(in: feed([Entry(tag: "v9.9.9")]), tagPrefix: "windows-v", includesPrereleases: true) == nil)
    }

    @Test func draftsAreNeverOfferedAndPrereleasesOnlyOnRequest() throws {
        let entries = [Entry(tag: "v1.1.1"), Entry(tag: "v3.0", isDraft: true), Entry(tag: "v2.0", isPrerelease: true)]
        #expect(try macOSLatest(entries)?.version.text == "1.1.1")
        #expect(try macOSLatest(entries, includesPrereleases: true)?.version.text == "2.0")
        let onlyDraft = [Entry(tag: "v3.0", isDraft: true, isPrerelease: true)]
        #expect(try macOSLatest(onlyDraft, includesPrereleases: true) == nil)
    }

    @Test func tagsThatAreNotPlainVersionsAreIgnored() throws {
        let entries = [Entry(tag: "v1.1.1"), Entry(tag: "v2.0-beta"), Entry(tag: "vNext"), Entry(tag: "v"), Entry(tag: "1.5"), Entry(tag: "v1.x")]
        #expect(try macOSLatest(entries)?.version.text == "1.1.1")
    }

    /// 链接点击后交给系统打开:只信任 GitHub 的 https 页面。
    @Test func releasesWithAnyOtherLinkAreIgnored() throws {
        let entries = [
            Entry(tag: "v1.1.1"),
            Entry(tag: "v2.0", url: "http://github.com/lyleway/lyleclip/releases/tag/v2.0"),
            Entry(tag: "v2.1", url: "https://example.com/releases/v2.1"),
            Entry(tag: "v2.2", url: "https://github.com.evil.example/releases/v2.2"),
            Entry(tag: "v2.3", url: "file:///etc/passwd"),
            Entry(tag: "v2.4", url: "ms-msdt:/id"),
        ]
        #expect(try macOSLatest(entries)?.version.text == "1.1.1")
    }

    @Test func aBrokenEntryOnlyDropsItself() throws {
        let json = """
        [{"tag_name":"v1.1.1","draft":false,"prerelease":false,"html_url":"https://github.com/lyleway/lyleclip/releases/tag/v1.1.1"},
         {"tag_name":7,"draft":false,"prerelease":false,"html_url":"https://github.com/x"},
         {"draft":false},
         "nonsense",
         null,
         {"tag_name":"v1.2","draft":"no","prerelease":false,"html_url":"https://github.com/lyleway/lyleclip/releases/tag/v1.2"}]
        """
        let release = try #require(try ReleaseFeed.latest(in: Data(json.utf8), tagPrefix: "v"))
        #expect(release.version.text == "1.1.1")
    }

    @Test func anEmptyListHasNoRelease() throws {
        #expect(try ReleaseFeed.latest(in: Data("[]".utf8), tagPrefix: "v") == nil)
    }

    /// 接口出错时返回的是一个对象(如 {"message": "API rate limit exceeded"}),不是列表:要当作读取失败,不能当成"没有新版本"。
    @Test func anythingButAListIsUnreadable() {
        for body in [#"{"message":"API rate limit exceeded"}"#, "not json", "", "null", "42"] {
            #expect(throws: DecodingError.self, "“\(body)” 应当读取失败") {
                try ReleaseFeed.latest(in: Data(body.utf8), tagPrefix: "v")
            }
        }
    }
}
