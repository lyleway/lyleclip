import Foundation
import Testing

/// 应用里联网的代码只有 `UpdateChecker` 一处:README 对隐私的承诺("唯一的联网请求是每天一次的版本检查")靠它守着。
/// 在别处用到联网接口会让这条测试失败;确有必要时,先改隐私说明,再把文件加进白名单。
@Suite struct NetworkAccessTests {
    private static let sources = URL(fileURLWithPath: #filePath)
        .deletingLastPathComponent().deletingLastPathComponent().appendingPathComponent("Sources")

    private static let allowedFiles: Set<String> = ["Platform/UpdateChecker.swift"]

    /// 能把数据送出这台电脑(或让网页自己去取数据)的接口。
    private static let networkAPIs = [
        "URLSession", "URLRequest", "NSURLConnection", "CFNetwork", "CFSocket", "CFReadStream", "CFWriteStream",
        "NWConnection", "NWListener", "NWPathMonitor", "import Network", "NetService", "WKWebView", "import WebKit",
        "MultipeerConnectivity",
    ]

    /// 源码文件的相对路径(相对 `Sources`)与内容。
    private static func sourceFiles() throws -> [(path: String, text: String)] {
        let files = try #require(FileManager.default.enumerator(at: sources, includingPropertiesForKeys: nil))
        return try files.compactMap { $0 as? URL }
            .filter { $0.pathExtension == "swift" }
            .map { (String($0.path.dropFirst(sources.path.count + 1)), try String(contentsOf: $0, encoding: .utf8)) }
    }

    @Test func onlyTheUpdateCheckerTouchesTheNetwork() throws {
        let files = try Self.sourceFiles()
        #expect(files.count > 50, "没有扫到源码,这条守卫就失去了意义")

        let offenders = files.filter { file in
            !Self.allowedFiles.contains(file.path) && Self.networkAPIs.contains { file.text.contains($0) }
        }
        #expect(offenders.isEmpty, "这些文件使用了联网接口:\(offenders.map(\.path))")
    }

    @Test func theAllowedFileReallyIsTheOneThatUsesTheNetwork() throws {
        let files = try Self.sourceFiles()
        for allowed in Self.allowedFiles {
            let file = try #require(files.first { $0.path == allowed }, "白名单里的 \(allowed) 不存在")
            #expect(file.text.contains("URLSession"))
        }
    }
}
