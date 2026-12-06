import Foundation
import Testing

/// 命令行与应用共用的环境约定:数据目录、身份、设置的读取、启动方式与标准输入。
@Suite struct CLIEnvironmentTests {
    private static let projectRoot = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()

    // MARK: - 数据目录

    @Test func theEnvironmentCanPointTheDataDirectoryElsewhere() {
        let url = DataDirectory.url(environment: [DataDirectory.environmentKey: "/tmp/lyleclip-elsewhere"])
        #expect(url.path == "/tmp/lyleclip-elsewhere")
        #expect(url.hasDirectoryPath)
    }

    @Test func anEmptyOverrideCountsAsUnset() {
        let fallback = DataDirectory.url(environment: [:])
        #expect(DataDirectory.url(environment: [DataDirectory.environmentKey: ""]) == fallback, "空路径会落到当前目录")
    }

    @Test func theDirectoryCountsAsOverriddenOnlyWhenTheEnvironmentNamesOne() {
        #expect(DataDirectory.isOverridden(environment: [DataDirectory.environmentKey: "/tmp/lyleclip-elsewhere"]))
        #expect(!DataDirectory.isOverridden(environment: [:]))
        #expect(!DataDirectory.isOverridden(environment: [DataDirectory.environmentKey: ""]), "空值与没设置是一回事")
    }

    @Test func theDefaultDirectoryIsLyleClipInApplicationSupport() {
        #expect(DataDirectory.url(environment: [:]).path.hasSuffix("/Library/Application Support/LyleClip"))
    }

    // MARK: - 身份

    @Test func theBundleIDIsTheOneInInfoPlist() throws {
        let info = try #require(NSDictionary(contentsOf: Self.projectRoot.appendingPathComponent("Resources/Info.plist")))
        #expect(info["CFBundleIdentifier"] as? String == AppIdentity.bundleID, "命令行靠它找到应用的偏好域")
    }

    @Test func theVersionJoinsTheShortVersionAndTheBuildNumber() throws {
        let bundle = try makeBundle(info: ["CFBundleShortVersionString": "2.3", "CFBundleVersion": "45"])
        #expect(AppIdentity.versionDisplay(of: bundle) == "2.3 (45)")
    }

    @Test func aBundleWithoutVersionInformationShowsTheDefault() throws {
        #expect(AppIdentity.versionDisplay(of: try makeBundle(info: [:])) == "1.0 (1)")
    }

    // MARK: - 设置

    @Test func settingsComeBackFromTheirStoredData() throws {
        var custom = AppSettings()
        custom.maxItems = 50
        custom.retentionDays = 7
        custom.moveToTopAfterPasting = false
        #expect(AppSettings(storedData: try JSONEncoder().encode(custom)) == custom)
    }

    @Test func missingOrUnreadableSettingsAreTheDefaults() {
        #expect(AppSettings(storedData: nil) == AppSettings())
        #expect(AppSettings(storedData: Data("not json".utf8)) == AppSettings())
    }

    @Test func theCommandLineReadsWhatTheAppStoredInItsOwnDomain() throws {
        let domain = TestArtifacts.makeDefaultsDomain()
        var custom = AppSettings()
        custom.maxItems = 7
        let app = makeIsolatedDefaults(name: domain)
        app.set(try JSONEncoder().encode(custom), forKey: AppSettings.storageKey)
        app.synchronize()

        #expect(AppSettings(storedData: CLITool.storedSettings(applicationID: domain)) == custom)
        #expect(CLITool.storedSettings(applicationID: TestArtifacts.makeDefaultsDomain()) == nil, "应用没存过设置就是默认值")
    }

    // MARK: - 启动方式

    @Test func onlyTheLyleclipNameRunsTheCommandLine() {
        #expect(CLITool.isInvoked(arguments: ["lyleclip", "search"]))
        #expect(CLITool.isInvoked(arguments: ["/Users/me/.local/bin/lyleclip"]))
        #expect(CLITool.isInvoked(arguments: ["./lyleclip", "get", "1"]))
        #expect(!CLITool.isInvoked(arguments: ["/Applications/LyleClip.app/Contents/MacOS/LyleClip"]), "应用本身启动界面")
        #expect(!CLITool.isInvoked(arguments: ["/usr/local/bin/lyleclip-helper"]))
        #expect(!CLITool.isInvoked(arguments: []))
    }

    // MARK: - 标准输入

    @Test func inputIsReadUntilThePipeEnds() throws {
        let pipe = Pipe()
        pipe.fileHandleForWriting.write(Data("héllo\nwörld\n".utf8))
        try pipe.fileHandleForWriting.close()
        let input = try CLITool.readInput(from: pipe.fileHandleForReading.fileDescriptor, limit: 1_000)
        #expect(input == Data("héllo\nwörld\n".utf8))
    }

    @Test func anEmptyPipeGivesEmptyInputRatherThanATerminal() throws {
        let pipe = Pipe()
        try pipe.fileHandleForWriting.close()
        #expect(try CLITool.readInput(from: pipe.fileHandleForReading.fileDescriptor, limit: 1_000) == Data())
    }

    @Test func readingStopsOnceThereIsMoreThanTheLimit() throws {
        let pipe = Pipe()
        pipe.fileHandleForWriting.write(Data(repeating: 0x61, count: 100))
        try pipe.fileHandleForWriting.close()
        let input = try #require(try CLITool.readInput(from: pipe.fileHandleForReading.fileDescriptor, limit: 11))
        #expect(input.count > 10, "足以让调用者判断超出了上限")
    }

    @Test func aTerminalIsNeverRead() throws {
        let master = posix_openpt(O_RDWR | O_NOCTTY)
        try #require(master >= 0)
        defer { close(master) }
        try #require(grantpt(master) == 0 && unlockpt(master) == 0)
        let slave = open(try #require(ptsname(master)), O_RDWR | O_NOCTTY)
        try #require(slave >= 0)
        defer { close(slave) }
        #expect(try CLITool.readInput(from: slave, limit: 10) == nil, "终端上没有管道,读它只会卡住")
    }

    @Test func inputThatCannotBeReadIsAnErrorNotATruncatedSave() throws {
        let directory = open("/", O_RDONLY)
        try #require(directory >= 0)
        defer { close(directory) }
        #expect(throws: CLIError.invalidInput("Couldn't read the input.")) {
            try CLITool.readInput(from: directory, limit: 10)
        }
    }

    // MARK: - Private

    private func makeBundle(info: [String: String]) throws -> Bundle {
        let app = TestArtifacts.reserveDirectory().appendingPathComponent("Fake.app", isDirectory: true)
        let contents = app.appendingPathComponent("Contents", isDirectory: true)
        try FileManager.default.createDirectory(at: contents, withIntermediateDirectories: true)
        try (info as NSDictionary).write(to: contents.appendingPathComponent("Info.plist"))
        return try #require(Bundle(url: app))
    }
}
