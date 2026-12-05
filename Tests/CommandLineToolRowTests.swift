import AppKit
import SwiftUI
import Testing

/// 设置里的命令行工具一项:状态与动作在模型里,界面按状态给出各自的说明与按钮。
@MainActor
@Suite(.serialized) struct CommandLineToolRowTests {
    private let formSize = CGSize(width: SettingsTabsController.contentWidth, height: 190)

    /// 放进与设置页一样的分组表单里,看到的就是用户看到的样子。
    private func form(_ model: CommandLineToolModel) -> some View {
        Form { Section { CommandLineToolRow(model: model) } }.formStyle(.grouped)
    }

    private func render(_ fixture: InstallerFixture, attempt: Bool = false, name: String) throws -> NSBitmapImageRep {
        let model = CommandLineToolModel(installer: fixture.installer)
        if attempt { model.toggle() }
        return try Snapshot.render(form(model), size: formSize, name: "command-line-tool-\(name)")
    }

    // MARK: - 模型

    @Test func toggleInstallsAndThenUninstalls() throws {
        let fixture = try InstallerFixture.make()
        let model = CommandLineToolModel(installer: fixture.installer)
        #expect(model.status == .notInstalled)
        #expect(model.problem == nil)

        model.toggle()
        #expect(model.status == .installed)
        #expect(fixture.linkDestination == fixture.executable.path)
        model.toggle()
        #expect(model.status == .notInstalled)
        #expect(fixture.linkDestination == nil)
    }

    @Test func toggleRepointsALinkToAnotherCopy() throws {
        let fixture = try InstallerFixture.make()
        let other = try InstallerFixture.makeExecutable(at: fixture.root.appendingPathComponent("Old/LyleClip.app"))
        try fixture.createBinDirectory()
        try FileManager.default.createSymbolicLink(at: fixture.link, withDestinationURL: other)
        let model = CommandLineToolModel(installer: fixture.installer)
        #expect(model.status == .pointsElsewhere)

        model.toggle()
        #expect(model.status == .installed)
        #expect(fixture.linkDestination == fixture.executable.path)
    }

    @Test func aFileInTheWayIsReportedBeforeAnyAttempt() throws {
        let fixture = try InstallerFixture.make()
        try fixture.createBinDirectory()
        try Data("someone else's".utf8).write(to: fixture.link)
        let model = CommandLineToolModel(installer: fixture.installer)
        #expect(model.status == .occupied)
        #expect(model.problem == .occupied)

        model.toggle()
        #expect(model.problem == .occupied)
        #expect(try Data(contentsOf: fixture.link) == Data("someone else's".utf8), "别人的文件原样保留")
    }

    @Test func aFailureIsKeptUntilTheNextAttemptSucceeds() throws {
        let fixture = try InstallerFixture.make()
        let blocker = fixture.root.appendingPathComponent("home")
        try Data().write(to: blocker)
        let model = CommandLineToolModel(installer: fixture.installer)

        model.toggle()
        #expect(model.failure == .systemError)
        #expect(model.status == .notInstalled)

        try FileManager.default.removeItem(at: blocker)
        model.toggle()
        #expect(model.failure == nil)
        #expect(model.status == .installed)
    }

    @Test func anAppInTheDownloadQuarantineCannotBeInstalledFrom() throws {
        let fixture = try InstallerFixture.make(appPath: "AppTranslocation/0A1B2C/d/LyleClip.app")
        let model = CommandLineToolModel(installer: fixture.installer)
        model.toggle()
        #expect(model.failure == .runningFromQuarantine)
        #expect(model.problem == .runningFromQuarantine)
        #expect(model.status == .notInstalled)
    }

    // MARK: - 界面

    @Test func eachStateShowsItsOwnNote() throws {
        let notInstalled = try render(try InstallerFixture.make(), name: "not-installed")

        let installedFixture = try InstallerFixture.make()
        try installedFixture.installer.install()
        let installed = try render(installedFixture, name: "installed")

        let occupiedFixture = try InstallerFixture.make()
        try occupiedFixture.createBinDirectory()
        try Data("someone else's".utf8).write(to: occupiedFixture.link)
        let occupied = try render(occupiedFixture, name: "occupied")

        let quarantined = try render(try InstallerFixture.make(appPath: "AppTranslocation/0A1B2C/d/LyleClip.app"), attempt: true, name: "quarantined")

        let states = [notInstalled, installed, occupied, quarantined]
        for (index, picture) in states.enumerated() {
            for other in states[(index + 1)...] {
                #expect(picture.countPixelsDiffering(from: other, tolerance: 8) > 800, "两种状态画得几乎一样")
            }
        }
    }

    @Test func clickingTheButtonInstallsAndUninstallsTheCommand() throws {
        let fixture = try InstallerFixture.make()
        let model = CommandLineToolModel(installer: fixture.installer)
        let size = CGSize(width: 420, height: 120)
        let rig = OffscreenMouseRig(CommandLineToolRow(model: model), size: size, host: .detailPanel)
        defer { rig.close() }
        // 按钮在第一行的最右端;「安装」与「卸载」宽度不同,点在两者都覆盖的位置
        let button = CGPoint(x: size.width - 30, y: 12)

        rig.click(at: button)
        #expect(fixture.installer.status() == .installed)
        #expect(model.status == .installed)

        rig.click(at: button)
        #expect(fixture.installer.status() == .notInstalled)
        #expect(model.status == .notInstalled)
    }
}
