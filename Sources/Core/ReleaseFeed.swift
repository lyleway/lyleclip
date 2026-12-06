import Foundation

/// 一个已经发布的版本。
struct ReleaseInfo: Equatable {
    let version: ReleaseVersion
    /// 这个版本的发布页(更新说明与下载都在上面),交给浏览器打开。
    let url: URL
}

/// GitHub 发布列表的解析。macOS 版与 Windows 版的发布放在同一个仓库里,靠标签前缀区分:
/// macOS 是 `v1.1.1`,Windows 是 `windows-v0.1.1`。
enum ReleaseFeed {
    static let macOSTagPrefix = "v"

    /// 列表里带 `tagPrefix` 前缀、版本号最大的一个发布;没有符合的发布返回 nil,列表本身读不懂时抛出。
    /// 草稿还没有公开;预发布版默认不算,不能让用户被提示去装一个测试版。
    /// 取版本号最大的而不是最新创建的:补发旧版本的修复时,创建顺序与版本顺序并不一致。
    static func latest(in data: Data, tagPrefix: String, includesPrereleases: Bool = false) throws -> ReleaseInfo? {
        try JSONDecoder().decode([Lossy<Entry>].self, from: data)
            .compactMap(\.value)
            .filter { !$0.isDraft && (includesPrereleases || !$0.isPrerelease) }
            .compactMap { $0.release(tagPrefix: tagPrefix) }
            .max { $0.version < $1.version }
    }

    private struct Entry: Decodable {
        let tagName: String
        let isDraft: Bool
        let isPrerelease: Bool
        let url: URL

        enum CodingKeys: String, CodingKey {
            case tagName = "tag_name", isDraft = "draft", isPrerelease = "prerelease", url = "html_url"
        }

        /// 链接只接受 GitHub 的 https 页面:点击后交给系统打开,不能是别的协议或别的站点。
        func release(tagPrefix: String) -> ReleaseInfo? {
            guard tagName.hasPrefix(tagPrefix), url.scheme == "https", url.host == "github.com",
                  let version = ReleaseVersion(String(tagName.dropFirst(tagPrefix.count)))
            else { return nil }
            return ReleaseInfo(version: version, url: url)
        }
    }

    /// 单个条目的字段缺失或类型不对时只丢掉它自己,不让整份列表读不出来。
    private struct Lossy<Value: Decodable>: Decodable {
        let value: Value?

        init(from decoder: Decoder) throws {
            value = try? Value(from: decoder)
        }
    }
}
