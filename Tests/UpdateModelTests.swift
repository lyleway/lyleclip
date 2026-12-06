import Foundation
import Testing

/// 不碰网络、不真的等待:抓取与睡眠都由测试代为回答。
@MainActor
private final class UpdateRig {
    let defaults = makeIsolatedDefaults()
    var isAutomaticEnabled = true
    /// 依次回答每一次抓取,用完后一直重复最后一个。
    var outcomes: [Result<ReleaseInfo?, URLError>] = [.success(nil)]
    /// 为 true 时抓取一直不返回,直到被取消。
    var hangsFetches = false
    /// 为 true 时抓取挂起,直到 `finishHeldFetches()`:用来观察"检查进行中"。
    var holdsFetches = false
    /// 前几次睡眠立刻返回,之后一直睡下去(可被取消):让循环只走几圈就停在睡眠里。
    var instantSleeps = 0
    var now = Date(timeIntervalSince1970: 1_800_000_000)
    private(set) var fetchCount = 0
    private(set) var requestedSleeps: [TimeInterval] = []
    private(set) var opened: [URL] = []
    private var held: [CheckedContinuation<Void, Never>] = []

    func makeModel(currentVersion: String? = "1.1.1") -> UpdateModel {
        UpdateModel(
            currentVersion: currentVersion.flatMap(ReleaseVersion.init),
            defaults: defaults,
            isAutomaticEnabled: { [self] in isAutomaticEnabled },
            fetchLatest: { [self] in try await fetch() },
            openURL: { [self] in opened.append($0) },
            now: { [self] in now },
            sleep: { [self] seconds in try await sleep(seconds) }
        )
    }

    func finishHeldFetches() {
        held.forEach { $0.resume() }
        held = []
    }

    private func fetch() async throws -> ReleaseInfo? {
        fetchCount += 1
        let outcome = outcomes.count > 1 ? outcomes.removeFirst() : outcomes[0]
        if hangsFetches { try await Task.sleep(for: .seconds(3600)) }
        if holdsFetches { await withCheckedContinuation { held.append($0) } }
        return try outcome.get()
    }

    private func sleep(_ seconds: TimeInterval) async throws {
        requestedSleeps.append(seconds)
        try Task.checkCancellation()
        if requestedSleeps.count > instantSleeps { try await Task.sleep(for: .seconds(3600)) }
    }
}

private func release(_ version: String) -> ReleaseInfo {
    ReleaseInfo(version: ReleaseVersion(version)!, url: URL(string: "https://github.com/lyleway/lyleclip/releases/tag/v\(version)")!)
}

private let offline = URLError(.notConnectedToInternet)

@MainActor
@Suite struct UpdateModelTests {
    // MARK: - 检查结果

    @Test func aNewerReleaseIsOffered() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(release("1.2"))]
        let model = rig.makeModel()
        #expect(model.phase == .idle)
        #expect(model.availableRelease == nil)

        await model.checkNow()

        #expect(model.phase == .checked)
        #expect(model.availableRelease == release("1.2"))
    }

    @Test func releasesThatAreNotNewerAreNotOffered() async {
        for version in ["1.1.1", "1.1.1.0", "1.1", "1.0.9", "0.9"] {
            let rig = UpdateRig()
            rig.outcomes = [.success(release(version))]
            let model = rig.makeModel(currentVersion: "1.1.1")

            await model.checkNow()

            #expect(model.phase == .checked, "\(version)")
            #expect(model.availableRelease == nil, "\(version) 不比 1.1.1 新")
        }
    }

    @Test func noReleaseForThisPlatformMeansNothingToOffer() async {
        let rig = UpdateRig()
        let model = rig.makeModel()

        await model.checkNow()

        #expect(model.phase == .checked)
        #expect(model.availableRelease == nil)
    }

    @Test func anUnknownCurrentVersionNeverOffersAnything() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(release("99.0"))]
        let model = rig.makeModel(currentVersion: nil)

        await model.checkNow()

        #expect(model.phase == .checked)
        #expect(model.availableRelease == nil)
    }

    @Test func aFailedCheckIsShownButKeepsTheNewVersionAlreadyFound() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(release("1.2")), .failure(offline)]
        let model = rig.makeModel()

        await model.checkNow()
        await model.checkNow()

        #expect(model.phase == .failed)
        #expect(model.availableRelease == release("1.2"), "断网不能抹掉已经发现的新版本")
    }

    /// 后台检查没成功多半只是没联网:关于页不能凭空冒出一条用户没有要求过的警告。
    @Test func aFailedBackgroundCheckLeavesNoTraceInTheStatus() async {
        let rig = UpdateRig()
        rig.outcomes = [.failure(offline)]
        rig.instantSleeps = 1
        let model = rig.makeModel()
        model.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 2 })
        #expect(rig.fetchCount == 1)
        #expect(model.phase == .idle)
        model.stopAutomaticChecks()
    }

    @Test func aFailedBackgroundCheckKeepsWhatWasKnownBefore() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(release("1.2")), .failure(offline)]
        rig.instantSleeps = 1
        let model = rig.makeModel()
        await model.checkNow()
        model.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 2 })
        #expect(rig.fetchCount == 2)
        #expect(model.phase == .checked)
        #expect(model.availableRelease == release("1.2"))
        model.stopAutomaticChecks()
    }

    @Test func aLaterSuccessfulCheckReplacesWhatWasKnown() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(release("1.2")), .success(release("1.3")), .success(nil)]
        let model = rig.makeModel()

        await model.checkNow()
        #expect(model.availableRelease == release("1.2"))
        await model.checkNow()
        #expect(model.availableRelease == release("1.3"))
        await model.checkNow()
        #expect(model.availableRelease == nil)
        #expect(model.phase == .checked)
    }

    @Test func aCheckInProgressIsNotSentTwice() async {
        let rig = UpdateRig()
        rig.holdsFetches = true
        let model = rig.makeModel()

        let first = Task { await model.checkNow() }
        #expect(await waitUntil { model.phase == .checking })
        await model.checkNow()
        #expect(rig.fetchCount == 1)

        rig.finishHeldFetches()
        await first.value
        #expect(model.phase == .checked)
        #expect(rig.fetchCount == 1)
    }

    @Test func openingTheReleaseHandsItsPageToTheBrowser() async {
        let rig = UpdateRig()
        let model = rig.makeModel()
        model.openAvailableRelease()
        #expect(rig.opened.isEmpty, "没有新版本时没有可打开的页面")

        rig.outcomes = [.success(release("1.2"))]
        await model.checkNow()
        model.openAvailableRelease()
        #expect(rig.opened == [release("1.2").url])
    }

    // MARK: - 自动检查的节奏

    @Test func theFirstAutomaticCheckWaitsForStartupToSettle() async {
        let rig = UpdateRig()
        let model = rig.makeModel()
        model.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 1 })
        #expect(rig.requestedSleeps == [UpdateSchedule.startupDelay])
        #expect(rig.fetchCount == 0, "启动等待结束之前不联网")
        model.stopAutomaticChecks()
    }

    @Test func checksDailyAfterASuccess() async {
        let rig = UpdateRig()
        rig.instantSleeps = 2
        let model = rig.makeModel()
        model.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 3 })
        #expect(rig.requestedSleeps == [UpdateSchedule.startupDelay, UpdateSchedule.interval, UpdateSchedule.interval])
        #expect(rig.fetchCount == 2)
        model.stopAutomaticChecks()
    }

    @Test func retriesSoonAfterAFailureThenSettlesIntoTheDailyRhythm() async {
        let rig = UpdateRig()
        rig.outcomes = [.failure(offline), .success(release("1.2"))]
        rig.instantSleeps = 2
        let model = rig.makeModel()
        model.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 3 })
        #expect(rig.requestedSleeps == [UpdateSchedule.startupDelay, UpdateSchedule.retryInterval, UpdateSchedule.interval])
        #expect(rig.fetchCount == 2)
        #expect(model.availableRelease == release("1.2"))
        model.stopAutomaticChecks()
    }

    @Test func aCheckMadeEarlierTodayIsRememberedAcrossLaunches() async {
        let rig = UpdateRig()
        await rig.makeModel().checkNow()

        rig.now = rig.now.addingTimeInterval(3600)
        let relaunched = rig.makeModel()
        relaunched.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 1 })
        #expect(rig.requestedSleeps == [UpdateSchedule.interval - 3600])
        relaunched.stopAutomaticChecks()
    }

    @Test func aFailedCheckIsNotRememberedAsDone() async {
        let rig = UpdateRig()
        rig.outcomes = [.failure(offline)]
        await rig.makeModel().checkNow()

        let relaunched = rig.makeModel()
        relaunched.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 1 })
        #expect(rig.requestedSleeps == [UpdateSchedule.startupDelay])
        relaunched.stopAutomaticChecks()
    }

    @Test func startingTwiceKeepsASingleLoop() async {
        let rig = UpdateRig()
        let model = rig.makeModel()
        model.startAutomaticChecks()
        model.startAutomaticChecks()

        #expect(await waitUntil { rig.requestedSleeps.count == 1 })
        for _ in 0..<20 { await Task.yield() }
        #expect(rig.requestedSleeps.count == 1)
        model.stopAutomaticChecks()
    }

    // MARK: - 自动检查的开关

    @Test func nothingHappensWhileAutomaticChecksAreOff() async {
        let rig = UpdateRig()
        rig.isAutomaticEnabled = false
        let model = rig.makeModel()
        model.startAutomaticChecks()
        for _ in 0..<20 { await Task.yield() }
        #expect(rig.requestedSleeps.isEmpty)
        #expect(rig.fetchCount == 0)

        rig.isAutomaticEnabled = true
        model.automaticChecksSettingDidChange()
        #expect(await waitUntil { rig.requestedSleeps.count == 1 })
        model.stopAutomaticChecks()
    }

    @Test func turningThemOffStopsTheLoopAndRemovesTheNotice() async {
        let rig = UpdateRig()
        rig.outcomes = [.success(release("1.2"))]
        let model = rig.makeModel()
        await model.checkNow()
        model.startAutomaticChecks()
        #expect(await waitUntil { rig.requestedSleeps.count == 1 })
        #expect(model.availableRelease != nil)

        rig.isAutomaticEnabled = false
        model.automaticChecksSettingDidChange()

        #expect(model.availableRelease == nil, "关掉自动检查后,菜单栏不该再留着它带来的提示")
        #expect(model.phase == .idle)
        for _ in 0..<20 { await Task.yield() }
        #expect(rig.fetchCount == 1, "关闭后循环不能再联网")
    }

    @Test func aManualCheckStillWorksWhileAutomaticChecksAreOff() async {
        let rig = UpdateRig()
        rig.isAutomaticEnabled = false
        rig.outcomes = [.success(release("1.2"))]
        let model = rig.makeModel()

        await model.checkNow()

        #expect(model.availableRelease == release("1.2"))
        #expect(rig.fetchCount == 1)
    }

    @Test func cancellingAnAutomaticCheckInFlightIsNotAFailure() async {
        let rig = UpdateRig()
        rig.hangsFetches = true
        rig.instantSleeps = 1
        let model = rig.makeModel()
        model.startAutomaticChecks()
        #expect(await waitUntil { model.phase == .checking })

        rig.isAutomaticEnabled = false
        model.automaticChecksSettingDidChange()

        #expect(await waitUntil { model.phase == .idle }, "被取消的检查不能被当成一次失败")
        #expect(model.availableRelease == nil)
    }

    @Test func turningThemBackOnAfterTurningThemOffStartsAgain() async {
        let rig = UpdateRig()
        let model = rig.makeModel()
        model.startAutomaticChecks()
        #expect(await waitUntil { rig.requestedSleeps.count == 1 })

        rig.isAutomaticEnabled = false
        model.automaticChecksSettingDidChange()
        rig.isAutomaticEnabled = true
        model.automaticChecksSettingDidChange()

        #expect(await waitUntil { rig.requestedSleeps.count == 2 })
        model.stopAutomaticChecks()
    }
}
