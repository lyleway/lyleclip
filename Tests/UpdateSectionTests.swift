import AppKit
import SwiftUI
import Testing

/// 设置「关于」页里的更新一块:各种状态下说什么、画成什么样,按钮与开关是否真的接到了模型和设置上。
@MainActor
@Suite(.serialized) struct UpdateSectionTests {
    private let size = CGSize(width: 420, height: 170)
    /// 点击用的画布与内容同宽、贴着左上角:下面各个按钮的坐标都是相对内容左上角量出来的。
    private let canvas = CGSize(width: 360, height: 140)
    /// 没有状态行时,检查按钮、自动检查开关的中心;有状态行时检查按钮下移一行,「查看新版本」在它右边。
    private enum Spot {
        static let checkWithoutStatus = CGPoint(x: 180, y: 12)
        static let toggleWithoutStatus = CGPoint(x: 180, y: 40)
        static let checkWithStatus = CGPoint(x: 120, y: 37)
        static let viewRelease = CGPoint(x: 250, y: 37)
    }

    private func host(_ model: UpdateModel, store: SettingsStore? = nil) -> OffscreenHost {
        let store = store ?? SettingsStore(defaults: makeIsolatedDefaults())
        let host = OffscreenHost(UpdateSection(model: model, store: store), size: size)
        host.settle()
        return host
    }

    private func mouse(_ model: UpdateModel, store: SettingsStore? = nil) -> OffscreenMouseRig {
        let store = store ?? SettingsStore(defaults: makeIsolatedDefaults())
        return OffscreenMouseRig(UpdateSection(model: model, store: store), size: canvas, host: .detailPanel)
    }

    // MARK: - 说什么

    @Test func theStatusLineSaysOneThingAtATime() async {
        let idle = UpdateRig().makeModel()
        #expect(UpdateSection.status(of: idle) == .hidden)

        let upToDate = UpdateRig().makeModel()
        await upToDate.checkNow()
        #expect(UpdateSection.status(of: upToDate) == .upToDate)

        let available = UpdateRig()
        available.outcomes = [.success(makeRelease("1.2"))]
        let availableModel = available.makeModel()
        await availableModel.checkNow()
        #expect(UpdateSection.status(of: availableModel) == .available(version: "1.2"))

        // 已经知道有新版本时,再检查一次:进行中说"正在检查",没检查成说"没检查成",都压过"有新版本"
        available.outcomes = [.failure(offline)]
        available.holdsFetches = true
        let pending = Task { await availableModel.checkNow() }
        #expect(await waitUntil { availableModel.phase == .checking })
        #expect(UpdateSection.status(of: availableModel) == .checking)
        available.holdsFetches = false
        available.finishHeldFetches()
        await pending.value
        #expect(UpdateSection.status(of: availableModel) == .failed)
        #expect(availableModel.availableRelease != nil, "没检查成不能丢掉已经发现的新版本")
    }

    // MARK: - 画成什么样

    /// 离屏渲染的背景是透明的:深色文字与透明背景的 RGB 一样,只比 RGB 分辨不出"有字"和"没字",所以连透明度一起比。
    private func countPixelsDiffering(_ first: NSBitmapImageRep, _ second: NSBitmapImageRep) -> Int {
        var count = 0
        for y in stride(from: 0, to: min(first.pixelsHigh, second.pixelsHigh), by: 2) {
            for x in stride(from: 0, to: min(first.pixelsWide, second.pixelsWide), by: 2) {
                guard let mine = first.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB),
                      let theirs = second.colorAt(x: x, y: y)?.usingColorSpace(.deviceRGB) else { continue }
                let delta = max(
                    abs(mine.redComponent - theirs.redComponent), abs(mine.greenComponent - theirs.greenComponent),
                    abs(mine.blueComponent - theirs.blueComponent), abs(mine.alphaComponent - theirs.alphaComponent)
                )
                if delta > 8.0 / 255 { count += 1 }
            }
        }
        return count
    }

    @Test func eachStateLooksDifferent() async throws {
        func picture(_ model: UpdateModel, _ name: String) throws -> NSBitmapImageRep {
            try host(model).snapshot(name: "update-section-\(name)")
        }
        let idle = try picture(UpdateRig().makeModel(), "idle")

        let checkingRig = UpdateRig()
        checkingRig.holdsFetches = true
        let checkingModel = checkingRig.makeModel()
        let pending = Task { await checkingModel.checkNow() }
        #expect(await waitUntil { checkingModel.phase == .checking })
        let checking = try picture(checkingModel, "checking")
        checkingRig.finishHeldFetches()
        await pending.value

        let upToDateModel = UpdateRig().makeModel()
        await upToDateModel.checkNow()
        let upToDate = try picture(upToDateModel, "up-to-date")

        let failedRig = UpdateRig()
        failedRig.outcomes = [.failure(offline)]
        let failedModel = failedRig.makeModel()
        await failedModel.checkNow()
        let failed = try picture(failedModel, "failed")

        let availableRig = UpdateRig()
        availableRig.outcomes = [.success(makeRelease("1.2"))]
        let availableModel = availableRig.makeModel()
        await availableModel.checkNow()
        let available = try picture(availableModel, "available")

        let states = [idle, checking, upToDate, failed, available]
        for (index, state) in states.enumerated() {
            for other in states[(index + 1)...] {
                #expect(countPixelsDiffering(state, other) > 100, "两种状态画得几乎一样")
            }
        }
    }

    // MARK: - 按钮与开关

    @Test func theCheckButtonAsksOnceAndShowsTheResult() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(makeRelease("1.2"))]
        let model = rig.makeModel()
        let mouse = mouse(model)
        defer { mouse.close() }

        mouse.click(at: Spot.checkWithoutStatus)

        #expect(await waitUntil { model.phase == .checked })
        #expect(rig.fetchCount == 1)
        #expect(model.availableRelease == makeRelease("1.2"))
    }

    @Test func theCheckButtonDoesNothingWhileACheckIsRunning() async {
        let rig = UpdateRig()
        rig.holdsFetches = true
        let model = rig.makeModel()
        let pending = Task { await model.checkNow() }
        #expect(await waitUntil { model.phase == .checking })
        let mouse = mouse(model)
        defer { mouse.close() }

        mouse.click(at: Spot.checkWithStatus)
        RunLoop.current.spin(for: 0.3)
        #expect(rig.fetchCount == 1, "检查期间按钮是灰的,点它不该再发一次")

        rig.finishHeldFetches()
        await pending.value
    }

    @Test func viewReleaseOpensThePageOfTheNewVersion() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(makeRelease("1.2"))]
        let model = rig.makeModel()
        await model.checkNow()
        let mouse = mouse(model)
        defer { mouse.close() }

        mouse.click(at: Spot.viewRelease)

        #expect(await waitUntil { !rig.opened.isEmpty })
        #expect(rig.opened == [makeRelease("1.2").url])
    }

    @Test func thereIsNothingToViewWithoutANewVersion() async {
        let rig = UpdateRig()
        let model = rig.makeModel()
        await model.checkNow()
        let mouse = mouse(model)
        defer { mouse.close() }

        mouse.click(at: Spot.viewRelease)
        RunLoop.current.spin(for: 0.3)

        #expect(rig.opened.isEmpty)
    }

    @Test func theToggleControlsAutomaticChecks() {
        let store = SettingsStore(defaults: makeIsolatedDefaults())
        let mouse = mouse(UpdateRig().makeModel(), store: store)
        defer { mouse.close() }
        #expect(store.settings.checksForUpdates)

        mouse.click(at: Spot.toggleWithoutStatus)
        #expect(!store.settings.checksForUpdates)
        mouse.click(at: Spot.toggleWithoutStatus)
        #expect(store.settings.checksForUpdates)
    }

    // MARK: - 放进设置窗口

    @Test func theAboutPageHoldsTheUpdateSectionInFullAndStaysShorterThanGeneral() throws {
        let plain = try SettingsWindowFixture(area: SettingsWindowFixture.tallArea)
        let withUpdates = try SettingsWindowFixture(
            area: SettingsWindowFixture.tallArea, actions: SettingsActions(updates: UpdateRig().makeModel())
        )
        plain.select(.about)
        withUpdates.select(.about)
        #expect(withUpdates.contentHeight > plain.contentHeight + 60, "更新这一块没有给窗口增加高度")

        withUpdates.select(.general)
        let general = withUpdates.contentHeight
        withUpdates.select(.about)
        #expect(withUpdates.contentHeight < general, "关于页不该比通用页还高")
        #expect(abs(withUpdates.contentHeight - withUpdates.tabs.selectedPageSize.height) < 1)
    }
}
