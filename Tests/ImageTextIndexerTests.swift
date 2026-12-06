import Foundation
import Testing

/// 线程安全的调用记录:识别闭包运行在后台线程,测试在主线程读取。
private final class CallLog: @unchecked Sendable {
    private let lock = NSLock()
    private var names: [String] = []

    func record(_ url: URL) {
        lock.withLock { names.append(url.lastPathComponent) }
    }

    var recorded: [String] { lock.withLock { names } }
}

/// 一道门:`wait()` 挂起直到 `open()`,用来把识别卡在"进行中"的状态。
private actor Gate {
    private var isOpen = false
    private var waiters: [CheckedContinuation<Void, Never>] = []

    func wait() async {
        if isOpen { return }
        await withCheckedContinuation { waiters.append($0) }
    }

    func open() {
        isOpen = true
        waiters.forEach { $0.resume() }
        waiters = []
    }
}

@MainActor
@Suite struct ImageTextIndexerTests {
    private let base = Date(timeIntervalSince1970: 1_700_000_000)

    private func pendingCount(_ store: ClipStore) throws -> Int {
        try store.imagesAwaitingRecognition(limit: 100).count
    }

    @Test func everyPendingImageGetsItsTextAndBecomesSearchable() async throws {
        let store = try makeStore()
        for (offset, tag) in ["a", "b", "c"].enumerated() {
            _ = try store.save(makeImageDraft(tag, date: base + Double(offset)))
        }
        let log = CallLog()
        let indexer = ImageTextIndexer(store: store) { url in
            log.record(url)
            return "words in \(url.lastPathComponent)"
        }

        indexer.start()
        await indexer.waitUntilIdle()

        #expect(try pendingCount(store) == 0)
        #expect(log.recorded.count == 3)
        #expect(try store.count(matching: ItemQuery(search: "words in")) == 3)
    }

    @Test func imagesWithoutTextAreMarkedDoneAndNeverRecognizedAgain() async throws {
        let store = try makeStore()
        _ = try store.save(makeImageDraft("landscape"))
        let log = CallLog()
        let indexer = ImageTextIndexer(store: store) { url in
            log.record(url)
            return ""
        }

        indexer.start()
        await indexer.waitUntilIdle()
        indexer.start()
        await indexer.waitUntilIdle()

        #expect(log.recorded.count == 1)
        #expect(try pendingCount(store) == 0)
    }

    @Test func aFailingImageDoesNotBlockTheOnesBehindIt() async throws {
        let store = try makeStore()
        let broken = try store.save(makeImageDraft("broken", date: base + 10))
        _ = try store.save(makeImageDraft("fine-1", date: base + 5))
        _ = try store.save(makeImageDraft("fine-2", date: base))
        let brokenName = try #require(try store.imagesAwaitingRecognition(limit: 1).first).url.lastPathComponent
        let log = CallLog()
        let indexer = ImageTextIndexer(store: store) { url in
            log.record(url)
            return url.lastPathComponent == brokenName ? nil : "readable"
        }

        indexer.start()
        await indexer.waitUntilIdle()

        let stillPending = try store.imagesAwaitingRecognition(limit: 10).map(\.id)
        #expect(stillPending == [broken], "识别失败的留待下次启动重试,不影响其他图片")
        #expect(log.recorded.filter { $0 == brokenName }.count == 1, "同一次运行里不重复尝试失败的图片")
        #expect(log.recorded.count == 3)
    }

    @Test func recognizedImagesAreQueuedAgainOnlyOncePerRecognitionRevision() async throws {
        let store = try makeStore()
        let blank = try store.save(makeImageDraft("blank", date: base + 1))
        let page = try store.save(makeImageDraft("page", date: base))
        try store.setRecognizedText("", for: blank)
        try store.setRecognizedText("old words", for: page)
        let defaults = makeIsolatedDefaults()
        let indexer = ImageTextIndexer(store: store) { _ in "complete text with a code payload" }

        indexer.requeueOutdatedImages(defaults: defaults, environment: [:])
        #expect(try store.imagesAwaitingRecognition(limit: 10).map(\.id) == [blank, page], "升级后已识别的图片全部重新排队")

        indexer.start()
        await indexer.waitUntilIdle()
        #expect(try store.count(matching: ItemQuery(search: "payload")) == 2)

        try store.setRecognizedText("", for: blank)
        indexer.requeueOutdatedImages(defaults: defaults, environment: [:])
        #expect(try pendingCount(store) == 0, "只做一次:同一个版本下识别过的图片不再重复排队")
    }

    @Test func aFreshInstallRecordsTheRevisionSoLaterImagesAreNotRequeued() throws {
        let store = try makeStore()
        let defaults = makeIsolatedDefaults()
        let indexer = ImageTextIndexer(store: store) { _ in nil }

        indexer.requeueOutdatedImages(defaults: defaults, environment: [:])
        let image = try store.save(makeImageDraft("later"))
        try store.setRecognizedText("recognized by the current revision", for: image)
        indexer.requeueOutdatedImages(defaults: defaults, environment: [:])

        #expect(try pendingCount(store) == 0)
    }

    @Test func aRunOnAnotherDataDirectoryNeitherQueuesImagesNorRecordsTheRevision() throws {
        let store = try makeStore()
        let page = try store.save(makeImageDraft("page"))
        try store.setRecognizedText("old words", for: page)
        let defaults = makeIsolatedDefaults()
        let indexer = ImageTextIndexer(store: store) { _ in nil }

        indexer.requeueOutdatedImages(defaults: defaults, environment: [DataDirectory.environmentKey: "/tmp/lyleclip-elsewhere"])
        #expect(try pendingCount(store) == 0, "换了数据目录的运行不重新排队")

        indexer.requeueOutdatedImages(defaults: defaults, environment: [:])
        #expect(try pendingCount(store) == 1, "它没有把这一版记成做过:之后用默认目录启动,真实的老图片照样重新识别")
    }

    @Test func imagesCopiedWhileTheQueueIsRunningAreProcessedByTheSameRun() async throws {
        let store = try makeStore()
        _ = try store.save(makeImageDraft("first", date: base))
        let log = CallLog()
        let gate = Gate()
        let indexer = ImageTextIndexer(store: store) { url in
            log.record(url)
            await gate.wait()
            return "text"
        }

        indexer.start()
        for _ in 0..<400 where log.recorded.isEmpty { try await Task.sleep(for: .milliseconds(5)) }
        #expect(log.recorded.count == 1, "第一张已经进入识别")

        _ = try store.save(makeImageDraft("second", date: base + 1))
        indexer.start()
        await gate.open()
        await indexer.waitUntilIdle()

        #expect(log.recorded.count == 2)
        #expect(try pendingCount(store) == 0)
    }
}
