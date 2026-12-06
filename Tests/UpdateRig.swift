import Foundation
import Testing

/// 不碰网络、不真的等待:抓取与睡眠都由测试代为回答。
@MainActor
final class UpdateRig {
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

func makeRelease(_ version: String) -> ReleaseInfo {
    ReleaseInfo(version: ReleaseVersion(version)!, url: URL(string: "https://github.com/lyleway/lyleclip/releases/tag/v\(version)")!)
}

let offline = URLError(.notConnectedToInternet)
