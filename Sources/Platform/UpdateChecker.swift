import Foundation

/// 向 GitHub 问最新的发布:应用里唯一的联网代码,由 `NetworkAccessTests` 守着这一点。
/// 请求只带应用名与版本号,不带 Cookie、账号、设备或剪贴板的任何信息;失败一律抛出,由调用方安静地处理。
struct UpdateChecker: Sendable {
    enum Failure: Error { case badResponse }

    /// 一页 20 条足够覆盖最近的发布:两个平台的发布混在一起,但不会有一个平台连发 20 个版本而把另一个的挤出这一页。
    static let endpoint = URL(string: "https://api.github.com/repos/lyleway/lyleclip/releases?per_page=20")!

    /// 写进 User-Agent 的版本号:GitHub 要求每个请求都带标识。
    let appVersion: String
    private let session: URLSession

    init(appVersion: String, session: URLSession = UpdateChecker.makeSession()) {
        self.appVersion = appVersion
        self.session = session
    }

    func latestRelease() async throws -> ReleaseInfo? {
        var request = URLRequest(url: Self.endpoint)
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        // 不设的话系统会把用户的语言偏好带上;接口并不需要它
        request.setValue("en", forHTTPHeaderField: "Accept-Language")
        request.setValue("LyleClip/\(appVersion)", forHTTPHeaderField: "User-Agent")
        let (data, response) = try await session.data(for: request)
        guard (response as? HTTPURLResponse)?.statusCode == 200 else { throw Failure.badResponse }
        return try ReleaseFeed.latest(in: data, tagPrefix: ReleaseFeed.macOSTagPrefix)
    }

    /// 什么都不留下:不存缓存、Cookie 与凭据。没联网时立刻失败,不排队等网络回来;超时不长,后台检查不该拖住任何事。
    static func makeSession() -> URLSession {
        let configuration = URLSessionConfiguration.ephemeral
        configuration.urlCache = nil
        configuration.urlCredentialStorage = nil
        configuration.httpCookieStorage = nil
        configuration.httpShouldSetCookies = false
        configuration.waitsForConnectivity = false
        configuration.timeoutIntervalForRequest = 10
        configuration.timeoutIntervalForResource = 20
        return URLSession(configuration: configuration)
    }
}
