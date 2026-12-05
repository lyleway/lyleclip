import Foundation
import Testing

/// 临时目录里的假应用包与安装位置:安装器的测试与设置页的测试都不碰真实的用户目录。
struct InstallerFixture {
    let root: URL
    let bin: URL
    let installer: CLIInstaller

    var link: URL { bin.appendingPathComponent("lyleclip") }
    var executable: URL { installer.executableURL }
    var linkDestination: String? { try? FileManager.default.destinationOfSymbolicLink(atPath: link.path) }

    /// `appPath` 是应用包在临时根目录下的相对路径。
    static func make(appPath: String = "LyleClip.app") throws -> InstallerFixture {
        let root = TestArtifacts.reserveDirectory()
        let executable = try InstallerFixture.makeExecutable(at: root.appendingPathComponent(appPath))
        let bin = root.appendingPathComponent("home/.local/bin", isDirectory: true)
        return InstallerFixture(root: root, bin: bin, installer: CLIInstaller(directory: bin, executableURL: executable))
    }

    /// 假的应用包:返回 `<app>/Contents/MacOS/LyleClip`。
    @discardableResult
    static func makeExecutable(at app: URL) throws -> URL {
        let directory = app.appendingPathComponent("Contents/MacOS", isDirectory: true)
        try FileManager.default.createDirectory(at: directory, withIntermediateDirectories: true)
        let executable = directory.appendingPathComponent("LyleClip")
        try Data("#!/bin/sh\n".utf8).write(to: executable)
        return executable
    }

    func createBinDirectory() throws {
        try FileManager.default.createDirectory(at: bin, withIntermediateDirectories: true)
    }
}

/// 安装器只动 `~/.local/bin/lyleclip` 这一个符号链接。
@Suite struct CLIInstallerTests {
    // MARK: - 安装

    @Test func installingCreatesTheDirectoryAndALinkToTheApp() throws {
        let fixture = try InstallerFixture.make()
        #expect(fixture.installer.status() == .notInstalled)
        try fixture.installer.install()
        #expect(fixture.installer.status() == .installed)
        #expect(fixture.linkDestination == fixture.executable.path)
    }

    @Test func installingTwiceChangesNothing() throws {
        let fixture = try InstallerFixture.make()
        try fixture.installer.install()
        try fixture.installer.install()
        #expect(fixture.installer.status() == .installed)
    }

    @Test func aLinkToAnotherCopyOfTheAppIsRepointed() throws {
        let fixture = try InstallerFixture.make()
        let other = try InstallerFixture.makeExecutable(at: fixture.root.appendingPathComponent("Old/LyleClip.app"))
        try fixture.createBinDirectory()
        try FileManager.default.createSymbolicLink(at: fixture.link, withDestinationURL: other)
        #expect(fixture.installer.status() == .pointsElsewhere)

        try fixture.installer.install()
        #expect(fixture.installer.status() == .installed)
        #expect(fixture.linkDestination == fixture.executable.path)
    }

    @Test func aLinkLeftBehindByADeletedCopyCountsAsOurs() throws {
        let fixture = try InstallerFixture.make()
        try fixture.createBinDirectory()
        let gone = fixture.root.appendingPathComponent("Deleted/LyleClip.app/Contents/MacOS/LyleClip")
        try FileManager.default.createSymbolicLink(at: fixture.link, withDestinationURL: gone)
        #expect(fixture.installer.status() == .pointsElsewhere)

        try fixture.installer.install()
        #expect(fixture.installer.status() == .installed)
    }

    @Test func aRelativeLinkIsResolvedAgainstItsOwnDirectory() throws {
        let fixture = try InstallerFixture.make()
        try fixture.createBinDirectory()
        try FileManager.default.createSymbolicLink(
            atPath: fixture.link.path, withDestinationPath: "../../../LyleClip.app/Contents/MacOS/LyleClip"
        )
        #expect(fixture.installer.status() == .installed)
    }

    // MARK: - 不碰别人的文件

    @Test func aRegularFileWithTheSameNameIsLeftAlone() throws {
        let fixture = try InstallerFixture.make()
        try fixture.createBinDirectory()
        try Data("mine".utf8).write(to: fixture.link)
        #expect(fixture.installer.status() == .occupied)

        #expect(throws: CLIInstaller.Failure.occupied) { try fixture.installer.install() }
        #expect(throws: CLIInstaller.Failure.occupied) { try fixture.installer.uninstall() }
        #expect(try Data(contentsOf: fixture.link) == Data("mine".utf8))
    }

    @Test func aLinkToSomethingElseIsLeftAlone() throws {
        let fixture = try InstallerFixture.make()
        try fixture.createBinDirectory()
        try FileManager.default.createSymbolicLink(atPath: fixture.link.path, withDestinationPath: "/usr/bin/true")
        #expect(fixture.installer.status() == .occupied)

        #expect(throws: CLIInstaller.Failure.occupied) { try fixture.installer.install() }
        #expect(throws: CLIInstaller.Failure.occupied) { try fixture.installer.uninstall() }
        #expect(fixture.linkDestination == "/usr/bin/true")
    }

    // MARK: - 卸载

    @Test func uninstallingRemovesOnlyTheLink() throws {
        let fixture = try InstallerFixture.make()
        try fixture.installer.install()
        try fixture.installer.uninstall()
        #expect(fixture.installer.status() == .notInstalled)
        #expect(FileManager.default.fileExists(atPath: fixture.executable.path), "应用本身不受影响")
        #expect(FileManager.default.fileExists(atPath: fixture.bin.path), "目录里可能还有别的命令")
        try fixture.installer.uninstall()
    }

    @Test func aStaleLinkOfOursCanBeUninstalled() throws {
        let fixture = try InstallerFixture.make()
        let other = try InstallerFixture.makeExecutable(at: fixture.root.appendingPathComponent("Old/LyleClip.app"))
        try fixture.createBinDirectory()
        try FileManager.default.createSymbolicLink(at: fixture.link, withDestinationURL: other)
        try fixture.installer.uninstall()
        #expect(fixture.installer.status() == .notInstalled)
    }

    // MARK: - 装不上

    @Test func anAppStillInTheDownloadQuarantineIsRefused() throws {
        let fixture = try InstallerFixture.make(appPath: "AppTranslocation/0A1B2C/d/LyleClip.app")
        #expect(throws: CLIInstaller.Failure.runningFromQuarantine) { try fixture.installer.install() }
        #expect(!FileManager.default.fileExists(atPath: fixture.bin.path), "什么也没有创建")
    }

    @Test func aDirectoryThatCannotBeCreatedIsASystemError() throws {
        let fixture = try InstallerFixture.make()
        let blocker = fixture.root.appendingPathComponent("blocker")
        try Data().write(to: blocker)
        let installer = CLIInstaller(
            directory: blocker.appendingPathComponent(".local/bin", isDirectory: true), executableURL: fixture.executable
        )
        #expect(throws: CLIInstaller.Failure.systemError) { try installer.install() }
        #expect(installer.status() == .notInstalled)
    }

    // MARK: - 正式位置

    @Test func theStandardInstallerTargetsTheUsersLocalBin() throws {
        let installer = try #require(CLIInstaller.standard)
        #expect(installer.linkURL.path == FileManager.default.homeDirectoryForCurrentUser.path + "/.local/bin/lyleclip")
    }
}
