import Foundation
import Testing

private final class ChangeCounter { var count = 0 }

/// 「自动检查更新」这一设置项,以及应用自己的版本号。
@MainActor
@Suite struct UpdateSettingsTests {
    @Test func updatesAreCheckedByDefault() {
        #expect(AppSettings().checksForUpdates, "不主动告知,用户永远不会知道有新版本")
    }

    @Test func settingsSavedBeforeTheOptionExistedGainTheDefaultAndKeepEverythingElse() throws {
        let settings = try JSONDecoder().decode(AppSettings.self, from: Data(#"{"maxItems": 7, "autoPaste": false}"#.utf8))
        #expect(settings.maxItems == 7)
        #expect(!settings.autoPaste)
        #expect(settings.checksForUpdates)
    }

    @Test func aBrokenValueFallsBackToTheDefaultWithoutLosingTheRest() throws {
        let settings = try JSONDecoder().decode(AppSettings.self, from: Data(#"{"maxItems": 7, "checksForUpdates": "no"}"#.utf8))
        #expect(settings.maxItems == 7)
        #expect(settings.checksForUpdates)
    }

    @Test func turningItOffPersists() {
        let defaults = makeIsolatedDefaults()
        SettingsStore(defaults: defaults).settings.checksForUpdates = false
        #expect(!SettingsStore(defaults: defaults).settings.checksForUpdates)
    }

    /// AppContext 靠观察这个开关来启停自动检查:修改嵌套字段也必须触发回调。
    @Test func togglingItIsObservedAsAChange() async {
        let store = SettingsStore(defaults: makeIsolatedDefaults())
        let changes = ChangeCounter()
        let loop = ObservationLoop(track: { _ = store.settings.checksForUpdates }, onChange: { changes.count += 1 })
        loop.start()

        store.settings.checksForUpdates = false
        try? await Task.sleep(for: .milliseconds(20))
        #expect(changes.count == 1)
        loop.stop()
    }

    // MARK: - 版本号

    private func bundle(version: String?) throws -> Bundle {
        let contents = TestArtifacts.reserveDirectory().appendingPathComponent("Fake.app/Contents", isDirectory: true)
        try FileManager.default.createDirectory(at: contents, withIntermediateDirectories: true)
        var info: [String: String] = ["CFBundleIdentifier": "test.fake"]
        if let version { info["CFBundleShortVersionString"] = version }
        try (info as NSDictionary).write(to: contents.appendingPathComponent("Info.plist"))
        return try #require(Bundle(url: contents.deletingLastPathComponent()))
    }

    @Test func theReleaseVersionComesFromTheBundle() throws {
        #expect(try AppIdentity.releaseVersion(of: bundle(version: "1.2.3")) == ReleaseVersion("1.2.3"))
    }

    @Test func aMissingOrUnreadableVersionIsNoVersion() throws {
        #expect(try AppIdentity.releaseVersion(of: bundle(version: nil)) == nil)
        #expect(try AppIdentity.releaseVersion(of: bundle(version: "1.2-beta")) == nil)
        #expect(try AppIdentity.releaseVersion(of: bundle(version: "")) == nil)
    }

    /// 发布的应用靠它与 GitHub 上的版本比较:写成读不懂的样子,所有用户就再也收不到更新提示。
    @Test func theShippedInfoPlistHoldsAReadableVersion() throws {
        let plist = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
            .appendingPathComponent("Resources/Info.plist")
        let info = try #require(NSDictionary(contentsOf: plist))
        let version = try #require(info["CFBundleShortVersionString"] as? String)
        #expect(ReleaseVersion(version) != nil, "“\(version)” 不是点分隔的数字")
    }
}
