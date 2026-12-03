import Foundation
import Testing

/// 发布包里的静态资源:Info.plist 引用的文件必须真实存在,否则 Finder、辅助功能授权列表和欢迎页只能显示通用图标。
@Suite struct BundleResourcesTests {
    private static let resources = URL(fileURLWithPath: #filePath)
        .deletingLastPathComponent().deletingLastPathComponent().appendingPathComponent("Resources")

    @Test func infoPlistPointsToAValidIconFile() throws {
        let info = try #require(NSDictionary(contentsOf: Self.resources.appendingPathComponent("Info.plist")))
        let name = try #require(info["CFBundleIconFile"] as? String)
        let icon = try Data(contentsOf: Self.resources.appendingPathComponent("\(name).icns"))
        #expect(icon.prefix(4) == Data("icns".utf8), "不是有效的 icns 文件")
    }
}
