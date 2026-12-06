import Foundation
import Testing

/// 把发往网络的请求截下来,按测试设定的回答应对。处理函数是全局的,所以这个套件里的用例一个接一个地跑。
private final class StubURLProtocol: URLProtocol {
    typealias Handler = (URLRequest) throws -> (statusCode: Int, body: Data)

    static var handler: Handler?

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }
    override func stopLoading() {}

    override func startLoading() {
        do {
            let (statusCode, body) = try (Self.handler ?? { _ in throw URLError(.unknown) })(request)
            let response = HTTPURLResponse(url: request.url!, statusCode: statusCode, httpVersion: "HTTP/1.1", headerFields: nil)!
            client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
            client?.urlProtocol(self, didLoad: body)
            client?.urlProtocolDidFinishLoading(self)
        } catch {
            client?.urlProtocol(self, didFailWithError: error)
        }
    }
}

/// 请求的构造与响应的处理用真实的会话配置、假的传输层来验证;真实的 GitHub 响应由人工对照过一次,测试不碰网络。
@Suite(.serialized) struct UpdateCheckerTests {
    private func makeChecker(_ handler: @escaping StubURLProtocol.Handler) -> UpdateChecker {
        StubURLProtocol.handler = handler
        let configuration = UpdateChecker.makeSession().configuration
        configuration.protocolClasses = [StubURLProtocol.self]
        return UpdateChecker(appVersion: "1.1.1 (20)", session: URLSession(configuration: configuration))
    }

    private func feed(_ tags: [String]) -> Data {
        let items = tags.map {
            #"{"tag_name":"\#($0)","draft":false,"prerelease":false,"html_url":"https://github.com/lyleway/lyleclip/releases/tag/\#($0)"}"#
        }
        return Data("[\(items.joined(separator: ","))]".utf8)
    }

    @Test func theRequestIsAPlainGetThatOnlyIdentifiesTheApp() async throws {
        var seen: URLRequest?
        let checker = makeChecker { request in
            seen = request
            return (200, Data("[]".utf8))
        }

        _ = try await checker.latestRelease()

        let request = try #require(seen)
        #expect(request.url == UpdateChecker.endpoint)
        #expect(request.httpMethod == "GET")
        #expect(request.httpBody == nil && request.httpBodyStream == nil)
        #expect(request.value(forHTTPHeaderField: "User-Agent") == "LyleClip/1.1.1 (20)")
        #expect(request.value(forHTTPHeaderField: "Accept") == "application/vnd.github+json")
        #expect(request.value(forHTTPHeaderField: "Accept-Language") == "en", "不能把用户的系统语言带出去")
        #expect(request.value(forHTTPHeaderField: "Cookie") == nil)
        #expect(request.value(forHTTPHeaderField: "Authorization") == nil)
    }

    @Test func theEndpointIsGitHubOverHTTPS() {
        #expect(UpdateChecker.endpoint.scheme == "https")
        #expect(UpdateChecker.endpoint.host == "api.github.com")
        #expect(UpdateChecker.endpoint.path == "/repos/lyleway/lyleclip/releases")
    }

    @Test func theLatestMacOSReleaseIsReturned() async throws {
        let checker = makeChecker { _ in (200, self.feed(["windows-v0.1.1", "v1.1.1", "v1.1", "windows-v0.1.0"])) }

        let release = try #require(try await checker.latestRelease())

        #expect(release.version.text == "1.1.1")
        #expect(release.url.absoluteString == "https://github.com/lyleway/lyleclip/releases/tag/v1.1.1")
    }

    @Test func aListWithoutAMacOSReleaseHasNoRelease() async throws {
        let checker = makeChecker { _ in (200, self.feed(["windows-v0.1.1"])) }
        #expect(try await checker.latestRelease() == nil)
    }

    /// 限流(403)、仓库改名或下线(404)、服务端故障(5xx)返回的内容不是发布列表,不能当成"没有新版本"。
    @Test func anyStatusButOKIsAFailure() async {
        for status in [201, 204, 304, 403, 404, 429, 500, 503] {
            let checker = makeChecker { _ in (status, self.feed(["v9.9"])) }
            await #expect(throws: UpdateChecker.Failure.self, "状态码 \(status)") {
                try await checker.latestRelease()
            }
        }
    }

    @Test func aTransportFailureIsPassedOn() async {
        let checker = makeChecker { _ in throw URLError(.notConnectedToInternet) }
        await #expect(throws: URLError.self) { try await checker.latestRelease() }
    }

    @Test func anUnreadableBodyIsAFailure() async {
        let checker = makeChecker { _ in (200, Data(#"{"message":"Not Found"}"#.utf8)) }
        await #expect(throws: DecodingError.self) { try await checker.latestRelease() }
    }

    /// 不留下任何痕迹:没有缓存、Cookie 与凭据可存;没网时立刻失败;超时都很短。
    @Test func theSessionKeepsNothingAndNeverWaits() {
        let configuration = UpdateChecker.makeSession().configuration
        #expect(configuration.urlCache == nil)
        #expect(configuration.urlCredentialStorage == nil)
        #expect(configuration.httpCookieStorage == nil)
        #expect(!configuration.httpShouldSetCookies)
        #expect(!configuration.waitsForConnectivity)
        #expect(configuration.timeoutIntervalForRequest <= 10)
        #expect(configuration.timeoutIntervalForResource <= 20)
    }
}
