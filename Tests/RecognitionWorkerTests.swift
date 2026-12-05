import Foundation
import Testing

/// 经由真正的子进程走完整条识别链路:测试可执行文件自身兼任子进程(见 Runner.swift)。
@Suite struct RecognitionWorkerTests {
    private func imageFile(_ text: String) throws -> URL {
        try TextImage.write(TextImage.render(text, width: 1400, fontSize: 36))
    }

    /// 机器繁忙时子进程加载模型可能很慢,成功路径的测试给足时间,免得被超时误伤。
    private func makeWorker(idleTimeout: TimeInterval = 30) -> RecognitionWorker {
        RecognitionWorker(requestTimeout: 600, idleTimeout: idleTimeout)
    }

    /// 等进程真正消失:退出后还要由系统回收,回收之前它仍以僵尸进程的形式存在。
    private func waitUntilGone(_ pid: Int32) async throws {
        for _ in 0..<2000 where kill(pid, 0) == 0 { try await Task.sleep(for: .milliseconds(5)) }
        #expect(kill(pid, 0) == -1 && errno == ESRCH, "进程应当已经退出并被回收")
    }

    @Test func readsTextThroughTheChildProcess() async throws {
        let url = try imageFile("Invoice 2024")
        defer { try? FileManager.default.removeItem(at: url) }
        let worker = makeWorker()

        let text = try #require(await worker.recognize(url))

        #expect(text.localizedCaseInsensitiveContains("invoice"))
        #expect(text.contains("2024"))
        await worker.shutdown()
    }

    @Test func codePayloadsSurviveTheChildProcessProtocolIntact() async throws {
        let payload = "BEGIN:VCARD\nFN:Lyle \"Way\"\nNOTE:C:\\temp 你好\nEND:VCARD"
        let url = try TextImage.write(CodeImage.render(payload, scale: 6))
        defer { try? FileManager.default.removeItem(at: url) }
        let worker = makeWorker()

        let text = try #require(await worker.recognize(url))

        #expect(text.contains(payload), "换行、引号、反斜杠与汉字穿过父子进程的 JSON 传输后原样不变")
        await worker.shutdown()
    }

    @Test func oneChildServesConsecutiveRequestsAndIsGoneAfterShutdown() async throws {
        let url = try imageFile("Invoice 2024")
        defer { try? FileManager.default.removeItem(at: url) }
        let worker = makeWorker()
        #expect(worker.runningProcessID == nil, "没有请求时不启动子进程")

        _ = await worker.recognize(url)
        let child = try #require(worker.runningProcessID)
        _ = await worker.recognize(url)
        #expect(worker.runningProcessID == child, "连续的请求共用同一个子进程,模型只加载一次")

        await worker.shutdown()
        #expect(worker.runningProcessID == nil)
        try await waitUntilGone(child)

        let again = await worker.recognize(url)
        #expect(again?.contains("2024") == true, "关闭之后再有请求会重新启动子进程")
        #expect(worker.runningProcessID != child)
        await worker.shutdown()
    }

    @Test func anIdleChildExitsByItself() async throws {
        let url = try imageFile("Invoice 2024")
        defer { try? FileManager.default.removeItem(at: url) }
        let worker = makeWorker(idleTimeout: 0.3)

        _ = await worker.recognize(url)
        let child = try #require(worker.runningProcessID)
        for _ in 0..<2000 where worker.runningProcessID != nil { try await Task.sleep(for: .milliseconds(5)) }

        #expect(worker.runningProcessID == nil, "空闲一阵后释放子进程,它占用的模型内存随之归还")
        try await waitUntilGone(child)
    }

    @Test func unreadableImagesFailWithoutStoppingTheChild() async throws {
        let text = try imageFile("Invoice 2024")
        let blank = try TextImage.write(makePNGData(side: 128))
        let broken = FileManager.default.temporaryDirectory.appendingPathComponent("lyleclip-ocr-\(UUID().uuidString).png")
        try Data("not an image".utf8).write(to: broken)
        defer { [text, blank, broken].forEach { try? FileManager.default.removeItem(at: $0) } }
        let worker = makeWorker()

        #expect(await worker.recognize(blank) == "", "没有文字的图是空串,不是失败")
        let child = try #require(worker.runningProcessID)
        #expect(await worker.recognize(broken) == nil)
        #expect(await worker.recognize(text)?.contains("2024") == true)
        #expect(worker.runningProcessID == child, "单张图识别失败不该连累子进程")
        await worker.shutdown()
    }

    @Test func aChildKilledWhileIdleIsReplacedWithoutLosingTheRequest() async throws {
        let url = try imageFile("Invoice 2024")
        defer { try? FileManager.default.removeItem(at: url) }
        let worker = makeWorker()
        _ = await worker.recognize(url)
        let child = try #require(worker.runningProcessID)

        kill(child, SIGKILL)
        try await waitUntilGone(child)
        let text = await worker.recognize(url)

        #expect(text?.contains("2024") == true)
        #expect(worker.runningProcessID != child)
        await worker.shutdown()
    }

    @Test func aChildThatDoesNotAnswerInTimeIsTerminated() async throws {
        let url = try imageFile("Invoice 2024")
        defer { try? FileManager.default.removeItem(at: url) }
        // 新启动的子进程光加载模型就远超 1 毫秒
        let worker = RecognitionWorker(requestTimeout: 0.001)

        #expect(await worker.recognize(url) == nil)
        #expect(worker.runningProcessID == nil, "超时的子进程被终止并丢弃")
    }

    @Test func aMissingExecutableMeansFailureNotACrash() async {
        let worker = RecognitionWorker(executable: URL(fileURLWithPath: "/nonexistent/lyleclip-worker"))

        #expect(await worker.recognize(URL(fileURLWithPath: "/tmp/whatever.png")) == nil)
        #expect(worker.runningProcessID == nil)
    }
}
